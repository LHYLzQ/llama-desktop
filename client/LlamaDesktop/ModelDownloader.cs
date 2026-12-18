using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace LlamaDesktop
{
    /// <summary>下载任务的运行状态。</summary>
    public class DownloadItem
    {
        public string Id;
        public string Source;       // modelscope | hf-mirror
        public string Repo;         // owner/name
        public string FilePath;     // 仓库内相对路径
        public string FileName;     // 保存文件名
        public string SavePath;
        public string PartPath;
        public long Total;
        public long Done;
        public string State;        // downloading | completed | error
        public string Error;
        public double Speed;        // bytes/s

        internal volatile bool CancelRequested;
        internal CancellationTokenSource Cts;
        internal HttpResponseMessage ActiveResponse;
    }

    /// <summary>GGUF 模型下载器：支持 ModelScope（国内直连）与 hf-mirror（Hugging Face 镜像）。</summary>
    public class ModelDownloader
    {
        public const string SourceModelScope = "modelscope";
        public const string SourceHfMirror = "hf-mirror";

        private static readonly Regex RepoRegex = new Regex(@"^[A-Za-z0-9][A-Za-z0-9_.\-]*/[A-Za-z0-9][A-Za-z0-9_.\-]*$", RegexOptions.Compiled);

        private readonly object _lock = new object();
        private readonly List<DownloadItem> _items = new List<DownloadItem>();
        private readonly HttpClient _http;
        private int _seq;
        private DateTime _lastNotify = DateTime.MinValue;

        /// <summary>任务列表或进度变化时触发（进度刷新会做节流）。</summary>
        public event Action Changed;
        /// <summary>某个文件下载完成（已在启动任务的后台线程触发，调用方需自行切回 UI 线程）。</summary>
        public event Action<DownloadItem> Completed;

        static ModelDownloader()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                ServicePointManager.DefaultConnectionLimit = Math.Max(ServicePointManager.DefaultConnectionLimit, 16);
            }
            catch { }
        }

        public ModelDownloader()
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 10,
                AutomaticDecompression = DecompressionMethods.None,
                UseCookies = false
            };
            _http = new HttpClient(handler);
            // 只约束到响应头返回；大文件读取由 http 流完成
            _http.Timeout = TimeSpan.FromSeconds(60);
            _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                "LlamaDesktop/2.2 (+https://github.com/LHYLzQ/llama-desktop)");
            _http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");
        }

        // ------------------------------------------------------------------
        // 源 / 仓库 / URL 解析（纯静态，便于单元测试）
        // ------------------------------------------------------------------

        public static string NormalizeSource(string s)
        {
            return string.Equals((s ?? "").Trim(), SourceHfMirror, StringComparison.OrdinalIgnoreCase)
                ? SourceHfMirror : SourceModelScope;
        }

        /// <summary>把用户填写的 “owner/name” 或模型页面链接归一化为 owner/name。</summary>
        public static string NormalizeRepo(string source, string input)
        {
            string raw = (input ?? "").Trim();
            if (raw.Length == 0) throw new CommandException(L.IsEn ? "Enter a model ID or link first" : "请先输入模型 ID 或链接");
            if (raw.IndexOf("://", StringComparison.Ordinal) >= 0)
            {
                Uri uri;
                if (!Uri.TryCreate(raw, UriKind.Absolute, out uri)) throw new CommandException(L.IsEn ? "Invalid model link" : "模型链接格式无效");
                string[] segs = uri.AbsolutePath.Trim('/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                var clean = new List<string>();
                foreach (string seg in segs)
                {
                    if (seg.Equals("models", StringComparison.OrdinalIgnoreCase) && clean.Count == 0) continue;
                    clean.Add(seg);
                }
                if (clean.Count < 2) throw new CommandException(L.IsEn ? "Cannot find a model ID in the link" : "链接中找不到模型 ID");
                raw = clean[0] + "/" + clean[1];
            }
            else
            {
                raw = raw.Trim('/');
                int sp = raw.IndexOfAny(new[] { ' ', '\t', '?', '#' });
                if (sp > 0) raw = raw.Substring(0, sp);
            }
            if (!RepoRegex.IsMatch(raw))
                throw new CommandException(L.IsEn
                    ? "Invalid model ID. Use the form owner/name, e.g. Qwen/Qwen3-8B-GGUF"
                    : "模型 ID 格式不正确，应为 组织/模型名，例如 Qwen/Qwen3-8B-GGUF");
            return raw;
        }

        public static string BuildListUrl(string source, string repo)
        {
            if (NormalizeSource(source) == SourceHfMirror)
                return "https://hf-mirror.com/api/models/" + repo + "?blobs=true";
            return "https://www.modelscope.cn/api/v1/models/" + repo + "/repo/files?Revision=master&Recursive=True";
        }

        public static string BuildSearchUrl(string query)
        {
            string q = (query ?? "").Trim();
            if (q.Length == 0) throw new CommandException(L.IsEn ? "Enter a keyword to search" : "请输入要搜索的关键词");
            return "https://hf-mirror.com/api/models?search=" + Uri.EscapeDataString(q)
                + "&filter=gguf&sort=downloads&direction=-1&limit=20";
        }

        public static string BuildResolveUrl(string source, string repo, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new CommandException("Empty file path");
            string[] segs = path.Replace('\\', '/').Trim('/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string seg in segs)
            {
                if (seg == "." || seg == "..") throw new CommandException("Invalid file path");
            }
            string escaped = string.Join("/", segs.Select(Uri.EscapeDataString));
            if (NormalizeSource(source) == SourceHfMirror)
                return "https://hf-mirror.com/" + repo + "/resolve/main/" + escaped;
            return "https://www.modelscope.cn/models/" + repo + "/resolve/master/" + escaped;
        }

        // ------------------------------------------------------------------
        // 列表 / 搜索
        // ------------------------------------------------------------------

        public Task<List<Dictionary<string, object>>> ListFilesAsync(string source, string repoInput)
        {
            return Task.Run(() => ListFiles(source, repoInput));
        }

        private List<Dictionary<string, object>> ListFiles(string source, string repoInput)
        {
            string src = NormalizeSource(source);
            string repo = NormalizeRepo(src, repoInput);
            string url = BuildListUrl(src, repo);
            string json = GetString(url, src);
            var root = JsonUtil.ParseObject(json);

            var files = new List<Dictionary<string, object>>();
            if (src == SourceModelScope)
            {
                int code = JsonUtil.Int(root, "Code", 0);
                var data = JsonUtil.Obj(root, "Data");
                if (code != 200 || data == null)
                    throw new CommandException(L.IsEn ? ("Model repository not found on ModelScope: " + repo) : ("在 ModelScope 上找不到该模型仓库：" + repo));
                object listObj;
                if (data.TryGetValue("Files", out listObj) && AsArray(listObj) != null)
                {
                    foreach (object o in AsArray(listObj))
                    {
                        var f = o as Dictionary<string, object>;
                        if (f == null) continue;
                        string path = JsonUtil.Str(f, "Path");
                        if (!path.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase)) continue;
                        long size = 0;
                        object sv;
                        if (f.TryGetValue("Size", out sv) && sv != null) long.TryParse(Convert.ToString(sv), out size);
                        files.Add(MakeFile(path, size));
                    }
                }
            }
            else
            {
                object listObj;
                var siblings = root.TryGetValue("siblings", out listObj) ? AsArray(listObj) : null;
                if (siblings == null)
                    throw new CommandException(L.IsEn ? ("Model repository not found on hf-mirror: " + repo) : ("在 hf-mirror 上找不到该模型仓库：" + repo));
                foreach (object o in siblings)
                {
                    var f = o as Dictionary<string, object>;
                    if (f == null) continue;
                    string path = JsonUtil.Str(f, "rfilename");
                    if (!path.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase)) continue;
                    long size = 0;
                    object sv;
                    if (f.TryGetValue("size", out sv) && sv != null) long.TryParse(Convert.ToString(sv), out size);
                    files.Add(MakeFile(path, size));
                }
            }

            if (files.Count == 0)
                throw new CommandException(L.IsEn ? ("No .gguf files found in this repository: " + repo) : ("该仓库中没有找到 .gguf 文件：" + repo));

            // 主模型按体积升序，mmproj（视觉投影）放最后
            files = files.OrderBy(f => ((string)f["path"]).StartsWith("mmproj", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ThenBy(f => (long)f["size"]).ThenBy(f => (string)f["path"], StringComparer.OrdinalIgnoreCase).ToList();
            return files;
        }

        private static System.Collections.IEnumerable AsArray(object o)
        {
            if (o == null || o is string) return null;
            if (o is object[]) return (object[])o;
            return o as System.Collections.IEnumerable;
        }

        private static Dictionary<string, object> MakeFile(string path, long size)
        {
            var d = new Dictionary<string, object>();
            d["path"] = path;
            d["name"] = Path.GetFileName(path);
            d["size"] = size;
            d["sizeText"] = FormatBytes(size);
            d["mmproj"] = Path.GetFileName(path).StartsWith("mmproj", StringComparison.OrdinalIgnoreCase);
            return d;
        }

        public Task<List<Dictionary<string, object>>> SearchAsync(string query)
        {
            return Task.Run(() =>
            {
                string url = BuildSearchUrl(query);
                string json = GetString(url, SourceHfMirror);
                var list = new List<Dictionary<string, object>>();
                // 返回的是 JSON 数组
                var arr = AsArray(new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }
                    .DeserializeObject(json));
                if (arr == null) return list;
                foreach (object o in arr)
                {
                    var m = o as Dictionary<string, object>;
                    if (m == null) continue;
                    var d = new Dictionary<string, object>();
                    d["id"] = JsonUtil.Str(m, "id");
                    d["downloads"] = JsonUtil.Int(m, "downloads", 0);
                    d["likes"] = JsonUtil.Int(m, "likes", 0);
                    if (((string)d["id"]).Length > 0) list.Add(d);
                }
                return list;
            });
        }

        private string GetString(string url, string source)
        {
            try
            {
                using (var req = new HttpRequestMessage(HttpMethod.Get, url))
                using (var resp = _http.SendAsync(req, HttpCompletionOption.ResponseContentRead).GetAwaiter().GetResult())
                {
                    if (resp.StatusCode == HttpStatusCode.NotFound)
                        throw new CommandException(L.IsEn ? "Not found (HTTP 404). Check the model ID." : "未找到（HTTP 404），请检查模型 ID 是否正确");
                    if (!resp.IsSuccessStatusCode)
                        throw new CommandException(L.IsEn
                            ? ("Server returned HTTP " + (int)resp.StatusCode + ". Try again later or use the other source.")
                            : ("服务器返回 HTTP " + (int)resp.StatusCode + "，请稍后重试或切换另一个下载源"));
                    return resp.Content.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
                }
            }
            catch (CommandException) { throw; }
            catch (Exception ex)
            {
                throw new CommandException(NetworkMessage(source, ex));
            }
        }

        private static string NetworkMessage(string source, Exception ex)
        {
            string host = NormalizeSource(source) == SourceHfMirror ? "hf-mirror.com" : "www.modelscope.cn";
            string detail = ex.GetBaseException() != null ? ex.GetBaseException().Message : ex.Message;
            return L.IsEn
                ? ("Cannot reach " + host + ". Check your network connection. (" + detail + ")")
                : ("无法连接 " + host + "，请检查网络后重试。（" + detail + "）");
        }

        // ------------------------------------------------------------------
        // 下载任务管理
        // ------------------------------------------------------------------

        public List<DownloadItem> SnapshotItems()
        {
            lock (_lock) return _items.ToList();
        }

        public List<Dictionary<string, object>> Snapshot()
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var it in SnapshotItems())
            {
                var d = new Dictionary<string, object>();
                d["id"] = it.Id;
                d["source"] = it.Source;
                d["repo"] = it.Repo;
                d["path"] = it.FilePath;
                d["name"] = it.FileName;
                d["savePath"] = it.SavePath;
                d["dir"] = SafeDir(it.SavePath);
                d["total"] = it.Total;
                d["done"] = it.Done;
                d["state"] = it.State;
                d["error"] = it.Error ?? "";
                d["speed"] = Math.Round(it.Speed, 0);
                list.Add(d);
            }
            return list;
        }

        private static string SafeDir(string file)
        {
            try { return Path.GetDirectoryName(file) ?? ""; } catch { return ""; }
        }

        private void Notify(bool force)
        {
            DateTime now = DateTime.UtcNow;
            if (!force && (now - _lastNotify).TotalMilliseconds < 350) return;
            _lastNotify = now;
            var h = Changed;
            if (h != null) { try { h(); } catch { } }
        }

        public Dictionary<string, object> Start(string source, string repoInput, string filePath, long expectedSize, string destDir)
        {
            string src = NormalizeSource(source);
            string repo = NormalizeRepo(src, repoInput);
            if (string.IsNullOrWhiteSpace(filePath)) throw new CommandException(L.IsEn ? "No file selected" : "请选择要下载的文件");
            string fileName = Path.GetFileName(filePath.Replace('\\', '/'));
            if (fileName.Length == 0 || !fileName.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase))
                throw new CommandException(L.IsEn ? "Only .gguf model files can be downloaded" : "只能下载 .gguf 模型文件");
            if (InvalidNameChars(fileName)) throw new CommandException("Invalid file name");

            string dir = (destDir ?? "").Trim();
            if (dir.Length == 0) dir = AppPaths.ModelsDir;
            try { Directory.CreateDirectory(dir); }
            catch (Exception ex) { throw new CommandException(L.IsEn ? ("Cannot create folder: " + ex.Message) : ("无法创建保存目录：" + ex.Message)); }

            string savePath = Path.Combine(dir, fileName);
            if (File.Exists(savePath))
            {
                long existing = new FileInfo(savePath).Length;
                if (expectedSize > 0 && existing == expectedSize)
                {
                    var done = new DownloadItem
                    {
                        Id = "d" + (++_seq), Source = src, Repo = repo, FilePath = filePath, FileName = fileName,
                        SavePath = savePath, Total = expectedSize, Done = existing, State = "completed"
                    };
                    lock (_lock) _items.Add(done);
                    Notify(true);
                    return ItemDict(done);
                }
                // 同名但大小不同：改用带序号的名称，避免覆盖已有模型
                string baseName = Path.GetFileNameWithoutExtension(fileName);
                for (int i = 1; i < 100; i++)
                {
                    string cand = Path.Combine(dir, baseName + "-" + i + ".gguf");
                    if (!File.Exists(cand)) { savePath = cand; fileName = Path.GetFileName(cand); break; }
                }
            }

            // 磁盘空间检查
            if (expectedSize > 0)
            {
                try
                {
                    string root = Path.GetPathRoot(Path.GetFullPath(savePath));
                    var di = new DriveInfo(root);
                    long need = expectedSize + 64L * 1024 * 1024;
                    if (di.AvailableFreeSpace < need)
                        throw new CommandException(L.IsEn
                            ? ("Not enough disk space: need about " + FormatBytes(need) + ", available " + FormatBytes(di.AvailableFreeSpace))
                            : ("磁盘空间不足：需要约 " + FormatBytes(need) + "，当前可用 " + FormatBytes(di.AvailableFreeSpace)));
                }
                catch (CommandException) { throw; }
                catch { }
            }

            var item = new DownloadItem
            {
                Id = "d" + (++_seq), Source = src, Repo = repo, FilePath = filePath, FileName = fileName,
                SavePath = savePath, PartPath = savePath + ".part", Total = expectedSize, Done = 0, State = "downloading"
            };
            lock (_lock) _items.Add(item);
            Notify(true);

            Task.Run(() => RunDownload(item));
            return ItemDict(item);
        }

        private static bool InvalidNameChars(string name)
        {
            return name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0;
        }

        private static Dictionary<string, object> ItemDict(DownloadItem it)
        {
            var d = new Dictionary<string, object>();
            d["id"] = it.Id;
            d["name"] = it.FileName;
            d["state"] = it.State;
            d["total"] = it.Total;
            d["done"] = it.Done;
            d["savePath"] = it.SavePath;
            return d;
        }

        public void Cancel(string id)
        {
            DownloadItem it = null;
            lock (_lock) it = _items.FirstOrDefault(x => x.Id == id);
            if (it == null) return;
            it.CancelRequested = true;
            try { if (it.Cts != null) it.Cts.Cancel(); } catch { }
            try { if (it.ActiveResponse != null) it.ActiveResponse.Dispose(); } catch { }
        }

        public void Retry(string id)
        {
            DownloadItem it = null;
            lock (_lock) it = _items.FirstOrDefault(x => x.Id == id);
            if (it == null || it.State != "error") return;
            it.State = "downloading";
            it.Error = "";
            it.CancelRequested = false;
            it.Speed = 0;
            Notify(true);
            Task.Run(() => RunDownload(it));
        }

        public void Remove(string id)
        {
            DownloadItem it = null;
            lock (_lock)
            {
                it = _items.FirstOrDefault(x => x.Id == id);
                if (it != null)
                {
                    if (it.State == "downloading") { it.CancelRequested = true; try { if (it.Cts != null) it.Cts.Cancel(); } catch { } try { if (it.ActiveResponse != null) it.ActiveResponse.Dispose(); } catch { } }
                    _items.Remove(it);
                }
            }
            if (it != null && it.State != "completed")
            {
                try { if (File.Exists(it.PartPath)) File.Delete(it.PartPath); } catch { }
            }
            Notify(true);
        }

        private void RemoveItem(DownloadItem it)
        {
            lock (_lock) _items.Remove(it);
            Notify(true);
        }

        private void RunDownload(DownloadItem it)
        {
            var cts = new CancellationTokenSource();
            it.Cts = cts;
            CancellationToken ct = cts.Token;
            int attempt = 0;
            try
            {
                string url = BuildResolveUrl(it.Source, it.Repo, it.FilePath);
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        DownloadAttempt(it, url, ct);
                        // 完成后收尾：校验大小、重命名
                        long partLen = File.Exists(it.PartPath) ? new FileInfo(it.PartPath).Length : 0;
                        if (it.Total > 0 && partLen < it.Total)
                            throw new IOException(L.IsEn ? "Download finished early (incomplete file)" : "连接提前结束，文件不完整");
                        if (it.Total <= 0 && partLen > 0) it.Total = partLen;
                        it.Done = partLen;
                        if (File.Exists(it.SavePath)) File.Delete(it.SavePath);
                        File.Move(it.PartPath, it.SavePath);
                        it.State = "completed";
                        it.Speed = 0;
                        Notify(true);
                        var h = Completed;
                        if (h != null) { try { h(it); } catch { } }
                        return;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (ObjectDisposedException)
                    {
                        if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                        throw;
                    }
                    catch (Exception ex)
                    {
                        if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                        attempt++;
                        if (attempt >= 3)
                        {
                            it.State = "error";
                            it.Speed = 0;
                            it.Error = DescribeError(ex);
                            Notify(true);
                            return;
                        }
                        try { Thread.Sleep(1200 * attempt); } catch { }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                try { if (File.Exists(it.PartPath)) File.Delete(it.PartPath); } catch { }
                RemoveItem(it);
            }
            catch (Exception ex)
            {
                it.State = "error";
                it.Speed = 0;
                it.Error = DescribeError(ex);
                Notify(true);
            }
        }

        private void DownloadAttempt(DownloadItem it, string url, CancellationToken ct)
        {
            long existing = 0;
            try { if (File.Exists(it.PartPath)) existing = new FileInfo(it.PartPath).Length; } catch { existing = 0; }
            it.Done = existing;

            using (var req = new HttpRequestMessage(HttpMethod.Get, url))
            {
                if (existing > 0) req.Headers.Range = new RangeHeaderValue(existing, null);
                var resp = _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).GetAwaiter().GetResult();
                it.ActiveResponse = resp;
                try
                {
                    using (resp)
                    {
                        int code = (int)resp.StatusCode;
                        if (resp.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && existing > 0)
                        {
                            // 本地 .part 可能已完整或已损坏：交给上层校验；不完整则删掉重下
                            long total0 = it.Total;
                            if (total0 > 0 && existing >= total0) return;
                            try { File.Delete(it.PartPath); } catch { }
                            throw new IOException(L.IsEn ? "Local partial file was invalid; restarting" : "本地缓存文件失效，重新下载");
                        }
                        if (resp.StatusCode == HttpStatusCode.Forbidden || resp.StatusCode == HttpStatusCode.Unauthorized)
                            throw new IOException(L.IsEn ? "Access denied (HTTP " + code + ")" : "服务器拒绝访问（HTTP " + code + "）");
                        if (resp.StatusCode == HttpStatusCode.NotFound)
                            throw new IOException(L.IsEn ? "File not found on the server (HTTP 404)" : "服务器上找不到该文件（HTTP 404）");
                        if (!resp.IsSuccessStatusCode)
                            throw new IOException((L.IsEn ? "Server error (HTTP " : "服务器返回错误（HTTP ") + code + "）");

                        bool resume = existing > 0 && resp.StatusCode == HttpStatusCode.PartialContent;
                        var cr = resp.Content.Headers.ContentRange;
                        long? total = null;
                        if (cr != null && cr.Length.HasValue) total = cr.Length.Value;
                        else if (resp.Content.Headers.ContentLength.HasValue)
                            total = (resume ? existing : 0) + resp.Content.Headers.ContentLength.Value;
                        if (total.HasValue && total.Value > 0) it.Total = total.Value;

                        using (var stream = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                        using (var fs = new FileStream(it.PartPath, resume ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 65536))
                        {
                            if (!resume) it.Done = 0;
                            byte[] buf = new byte[65536];
                            long lastBytes = it.Done;
                            DateTime lastT = DateTime.UtcNow;
                            int n;
                            while ((n = stream.Read(buf, 0, buf.Length)) > 0)
                            {
                                ct.ThrowIfCancellationRequested();
                                fs.Write(buf, 0, n);
                                it.Done += n;
                                DateTime now = DateTime.UtcNow;
                                double dt = (now - lastT).TotalSeconds;
                                if (dt >= 0.4)
                                {
                                    it.Speed = (it.Done - lastBytes) / dt;
                                    lastBytes = it.Done;
                                    lastT = now;
                                    Notify(false);
                                }
                            }
                            fs.Flush();
                        }
                    }
                }
                finally
                {
                    it.ActiveResponse = null;
                }
            }
        }

        private static string DescribeError(Exception ex)
        {
            Exception b = ex.GetBaseException() ?? ex;
            if (ex is IOException) return ex.Message;
            if (b is HttpRequestException)
                return L.IsEn ? ("Network error: " + b.Message) : ("网络错误：" + b.Message);
            if (b is TaskCanceledException || b is TimeoutException || b is AggregateException)
                return L.IsEn ? "Connection timed out; check your network and retry" : "连接超时，请检查网络后重试";
            if (b is UnauthorizedAccessException)
                return L.IsEn ? ("Permission denied writing the file: " + b.Message) : ("没有写入权限：" + b.Message);
            return (L.IsEn ? "Download failed: " : "下载失败：") + b.Message;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            double b = bytes;
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (b >= 1024 && i < units.Length - 1) { b /= 1024; i++; }
            return i >= 2 ? b.ToString("0.##", CultureInfo.InvariantCulture) + " " + units[i]
                          : b.ToString("0.#", CultureInfo.InvariantCulture) + " " + units[i];
        }
    }
}
