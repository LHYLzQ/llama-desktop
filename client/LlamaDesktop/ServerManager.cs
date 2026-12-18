using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LlamaDesktop
{
    public class ServerStartException : Exception
    {
        public ErrorReport Report { get; private set; }
        public ServerStartException(ErrorReport report) : base(report != null ? report.Title + "：" + report.Summary : "启动失败")
        {
            Report = report ?? new ErrorReport();
        }
    }

    public class ServerManager : IDisposable
    {
        private Process _proc;
        private IntPtr _job = IntPtr.Zero;
        private readonly object _logLock = new object();
        private readonly Queue<string> _recent = new Queue<string>();
        private string _logFile;
        private StreamWriter _logWriter;

        public int Port { get; private set; }
        public ModelInfo CurrentModel { get; private set; }
        public string Url { get { return "http://127.0.0.1:" + Port; } }
        public bool IsRunning
        {
            get
            {
                try { return _proc != null && !_proc.HasExited; }
                catch { return false; }
            }
        }
        public string LogFilePath { get { return _logFile; } }

        /// <summary>每收到一行 llama-server 输出时触发（在后台线程）。</summary>
        public event Action<string> LineReceived;

        public ServerManager()
        {
        }

        public static int FindFreePort(int preferred)
        {
            for (int i = 0; i < 40; i++)
            {
                int p = preferred + i;
                if (p > 65000) break;
                if (IsPortFree(p)) return p;
            }
            // 首选区间都不可用时，让系统分配一个空闲端口（保证返回真正可用的端口）
            try
            {
                var probe = new TcpListener(IPAddress.Loopback, 0);
                probe.Start();
                int p = ((IPEndPoint)probe.LocalEndpoint).Port;
                probe.Stop();
                return p;
            }
            catch
            {
                return preferred + 41;
            }
        }

        private static bool IsPortFree(int port)
        {
            try
            {
                var listener = new TcpListener(IPAddress.Loopback, port);
                listener.ExclusiveAddressUse = true;
                listener.Start();
                listener.Stop();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>根据配置组装 llama-server 启动参数。</summary>
        public static string BuildArguments(ModelInfo model, AppConfig cfg, int port)
        {
            var sb = new StringBuilder();
            sb.Append("-m \"").Append(model != null ? model.Path : "").Append("\" ");
            if (cfg.AutoMmproj && model != null && model.HasMmproj && !string.IsNullOrEmpty(model.MmprojPath) && File.Exists(model.MmprojPath))
                sb.Append("--mmproj \"").Append(model.MmprojPath).Append("\" ");
            sb.Append("--host ").Append(cfg.AllowLan ? "0.0.0.0" : "127.0.0.1").Append(" ");
            sb.Append("--port ").Append(port).Append(" ");
            // 只有内置定制 UI 存在时才传 --path；否则使用 llama-server 自带界面
            if (File.Exists(Path.Combine(AppPaths.RuntimeUi, "index.html")))
                sb.Append("--path \"").Append(AppPaths.RuntimeUi).Append("\" ");
            sb.Append("-ngl ").Append(cfg.GpuLayers).Append(" ");
            sb.Append("-c ").Append(cfg.CtxSize).Append(" ");
            sb.Append("--parallel ").Append(cfg.Parallel).Append(" ");
            sb.Append("-fa ").Append(cfg.FlashAttn).Append(" ");
            if (cfg.Threads > 0) sb.Append("-t ").Append(cfg.Threads).Append(" ");
            if (cfg.ThreadsBatch > 0) sb.Append("-tb ").Append(cfg.ThreadsBatch).Append(" ");
            sb.Append("-b ").Append(cfg.BatchSize).Append(" ");
            sb.Append("-ub ").Append(cfg.UBatchSize).Append(" ");
            if (!string.IsNullOrEmpty(cfg.KvCacheTypeK)) sb.Append("-ctk ").Append(cfg.KvCacheTypeK).Append(" ");
            if (!string.IsNullOrEmpty(cfg.KvCacheTypeV)) sb.Append("-ctv ").Append(cfg.KvCacheTypeV).Append(" ");
            if (!cfg.KvOffload) sb.Append("--no-kv-offload ");
            if (!string.IsNullOrEmpty(cfg.LoadMode) && cfg.LoadMode != "auto") sb.Append("-lm ").Append(cfg.LoadMode).Append(" ");
            if (!cfg.Fit) sb.Append("--fit off ");
            if (!cfg.Jinja) sb.Append("--no-jinja ");
            if (cfg.Reasoning != "auto" && !string.IsNullOrEmpty(cfg.Reasoning)) sb.Append("-rea ").Append(cfg.Reasoning).Append(" ");
            if (cfg.ReasoningBudget >= 0) sb.Append("--reasoning-budget ").Append(cfg.ReasoningBudget).Append(" ");
            if (!cfg.PromptCache) sb.Append("--no-cache-prompt ");
            if (cfg.Verbosity != 3) sb.Append("-lv ").Append(cfg.Verbosity).Append(" ");

            AppendSampling(sb, "--temp", cfg.Temp);
            AppendSampling(sb, "--top-p", cfg.TopP);
            AppendSampling(sb, "--top-k", cfg.TopK);
            AppendSampling(sb, "--min-p", cfg.MinP);
            AppendSampling(sb, "--repeat-penalty", cfg.RepeatPenalty);
            AppendSampling(sb, "--repeat-last-n", cfg.RepeatLastN);
            AppendSampling(sb, "--presence-penalty", cfg.PresencePenalty);
            AppendSampling(sb, "--frequency-penalty", cfg.FrequencyPenalty);
            AppendSampling(sb, "-s", cfg.Seed);
            AppendSampling(sb, "--n-predict", cfg.NPredict);

            if (!string.IsNullOrWhiteSpace(cfg.ExtraArgs))
            {
                sb.Append(cfg.ExtraArgs.Trim());
            }
            return sb.ToString().Trim();
        }

        private static void AppendSampling(StringBuilder sb, string flag, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            sb.Append(flag).Append(" ").Append(value.Trim()).Append(" ");
        }

        public async Task<int> StartAsync(ModelInfo model, AppConfig cfg, Action<string> onProgress, CancellationToken ct)
        {
            if (!File.Exists(AppPaths.ServerExe))
                throw new ServerStartException(ErrorAnalyzer.RuntimeMissing(AppPaths.ServerExe));
            if (model == null || !File.Exists(model.Path))
                throw new ServerStartException(ErrorAnalyzer.ModelMissing(model != null ? model.Path : "(未选择模型)"));

            StopInternal();

            lock (_logLock) { _recent.Clear(); }
            CurrentModel = model;
            Port = FindFreePort(cfg.Port);

            string logBase = Path.Combine(AppPaths.LogsDir, "server-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            string logFile = logBase + ".log";
            for (int n = 1; File.Exists(logFile) && n < 1000; n++) logFile = logBase + "-" + n + ".log";
            try
            {
                Directory.CreateDirectory(AppPaths.LogsDir);
                _logWriter = new StreamWriter(new FileStream(logFile, FileMode.Create, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false));
                _logWriter.AutoFlush = true;
                _logFile = logFile;
            }
            catch { _logWriter = null; }

            var psi = new ProcessStartInfo();
            psi.FileName = AppPaths.ServerExe;
            psi.Arguments = BuildArguments(model, cfg, Port);
            psi.WorkingDirectory = AppPaths.RuntimeBin;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            try { psi.EnvironmentVariables.Remove("LLAMA_ARG_STATIC_PATH"); } catch { }
            // API Key 通过环境变量传递，不出现在命令行与进程列表里（llama-server 支持 LLAMA_API_KEY）
            try
            {
                if (!string.IsNullOrEmpty(cfg.ApiKey)) psi.EnvironmentVariables["LLAMA_API_KEY"] = cfg.ApiKey.Trim();
                else psi.EnvironmentVariables.Remove("LLAMA_API_KEY");
            }
            catch { }

            onProgress("stage.start");

            var proc = new Process();
            proc.StartInfo = psi;
            proc.OutputDataReceived += (s, e) => OnServerOutput(e.Data);
            proc.ErrorDataReceived += (s, e) => OnServerOutput(e.Data);
            proc.EnableRaisingEvents = true;

            if (!proc.Start())
            {
                var rep = new ErrorReport { Title = "无法启动模型服务", Summary = "创建 llama-server 进程失败，请检查运行时目录与权限。" };
                rep.Suggestions.Add("确认 runtime\\bin\\llama-server.exe 存在且未被杀毒软件隔离");
                throw new ServerStartException(rep);
            }

            _proc = proc;
            AttachToJob(proc);
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            var sw = Stopwatch.StartNew();
            int lastReported = -1;
            while (true)
            {
                if (ct.IsCancellationRequested)
                {
                    StopInternal();
                    ct.ThrowIfCancellationRequested();
                }
                if (proc.HasExited)
                {
                    string tail = LogTail();
                    int code = 0;
                    try { code = proc.ExitCode; } catch { }
                    StopInternal();
                    throw new ServerStartException(ErrorAnalyzer.Analyze(code, tail, model.Path, cfg));
                }

                int code2 = QueryHealth(Port);
                if (code2 == 200 || code2 == 401)
                {
                    onProgress("stage.ready");
                    return Port;
                }

                int sec = (int)sw.Elapsed.TotalSeconds;
                if (sec != lastReported && sec > 0 && (sec < 10 || sec % 3 == 0 || code2 == 503))
                {
                    lastReported = sec;
                    if (code2 == 503) onProgress("stage.gpu:" + sec);
                    else onProgress("stage.loading:" + sec);
                }
                if (sw.Elapsed.TotalSeconds > 300)
                {
                    string tail = LogTail();
                    StopInternal();
                    throw new ServerStartException(ErrorAnalyzer.Timeout(tail, cfg));
                }
                try { await Task.Delay(400, ct).ConfigureAwait(true); }
                catch (OperationCanceledException)
                {
                    StopInternal();
                    throw;
                }
            }
        }

        /// <summary>探测服务端口是否就绪。返回 HTTP 状态码，0 表示未连上。</summary>
        public static int QueryHealth(int port)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/health");
                req.Proxy = null;
                req.Timeout = 1500;
                req.ReadWriteTimeout = 1500;
                req.KeepAlive = false;
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    return (int)resp.StatusCode;
                }
            }
            catch (WebException wex)
            {
                var resp = wex.Response as HttpWebResponse;
                if (resp != null) return (int)resp.StatusCode;
                return 0;
            }
            catch
            {
                return 0;
            }
        }

        private void OnServerOutput(string line)
        {
            if (line == null) return;
            lock (_logLock)
            {
                _recent.Enqueue(line);
                while (_recent.Count > 120) _recent.Dequeue();
                try
                {
                    if (_logWriter != null) _logWriter.WriteLine(line);
                }
                catch { }
            }
            try
            {
                var h = LineReceived;
                if (h != null) h(line);
            }
            catch { }
        }

        public string LogTail()
        {
            lock (_logLock)
            {
                return string.Join(Environment.NewLine, _recent.ToArray());
            }
        }

        public string LogTail(int maxLines)
        {
            lock (_logLock)
            {
                var arr = _recent.ToArray();
                int start = Math.Max(0, arr.Length - maxLines);
                return string.Join(Environment.NewLine, arr, start, arr.Length - start);
            }
        }

        public void Stop()
        {
            StopInternal();
        }

        private void StopInternal()
        {
            var proc = _proc;
            _proc = null;
            if (proc != null)
            {
                try
                {
                    if (!proc.HasExited)
                    {
                        proc.Kill();
                        proc.WaitForExit(4000);
                    }
                }
                catch { }
                try { proc.Dispose(); } catch { }
            }
            if (_job != IntPtr.Zero)
            {
                try { TerminateJobObject(_job, 0); } catch { }
                try { CloseHandle(_job); } catch { }
                _job = IntPtr.Zero;
            }
            lock (_logLock)
            {
                try { if (_logWriter != null) { _logWriter.Flush(); _logWriter.Dispose(); } } catch { }
                _logWriter = null;
            }
            CurrentModel = null;
        }

        public void Dispose()
        {
            StopInternal();
        }

        #region Job Object（防止客户端崩溃后服务残留）

        private void AttachToJob(Process proc)
        {
            try
            {
                IntPtr job = CreateJobObject(IntPtr.Zero, null);
                if (job == IntPtr.Zero) return;
                var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                info.BasicLimitInformation.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                int len = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
                IntPtr ptr = Marshal.AllocHGlobal(len);
                try
                {
                    Marshal.StructureToPtr(info, ptr, false);
                    if (!SetInformationJobObject(job, 9, ptr, (uint)len))
                    {
                        CloseHandle(job);
                        return;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
                if (!AssignProcessToJobObject(job, proc.Handle))
                {
                    CloseHandle(job);
                    return;
                }
                _job = job;
            }
            catch { }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr hJob, int infoType, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateJobObject(IntPtr hJob, uint uExitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        #endregion
    }
}
