using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LlamaDesktop
{
    public class CommandException : Exception
    {
        public CommandException(string message) : base(message) { }
    }

    public class AppController : ApplicationContext
    {
        private readonly Mutex _mutex;
        private readonly EventWaitHandle _showEvent;
        private readonly ServerManager _server;
        private readonly ModelDownloader _downloader = new ModelDownloader();
        private MainForm _main;
        private NotifyIcon _tray;
        private bool _balloonShown;
        private CancellationTokenSource _cts;
        private bool _starting;
        private bool _exiting;

        private List<ModelInfo> _models = new List<ModelInfo>();
        private Dictionary<string, object> _env;
        private bool _envProbing;

        private string _state = "stopped";
        private ModelInfo _activeModel;
        private ModelInfo _lastAttemptModel;
        private bool _gpu;
        private int _actualPort;
        private string _stage = "";
        private ErrorReport _lastError;
        private bool _restartNeeded;
        private AppConfig _startCfg;
        private string _lastPushTicks;
        private bool _lastMissingNote;

        public AppConfig Config { get; private set; }
        public bool IsExiting { get { return _exiting; } }
        public bool GpuAvailable { get { return AppPaths.HasNvidiaDriver(); } }
        public bool ServerRunning { get { return _state == "running"; } }
        public string IdleNote
        {
            get
            {
                if (!File.Exists(AppPaths.ServerExe)) return L.T("idle.missingRuntime");
                return _lastMissingNote ? L.T("idle.missingLast") : "";
            }
        }
        public Dictionary<string, object> Env { get { return _env; } }

        public AppController(Mutex mutex, EventWaitHandle showEvent)
        {
            _mutex = mutex;
            _showEvent = showEvent;
            Application.ThreadException += (s, e) => ShowFatal(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { };

            AppPaths.EnsureDirs();
            Config = AppConfig.Load(AppPaths.ConfigPath);
            Config.Normalize();
            AppPaths.ApplyRuntimeConfig(Config.RuntimeDir);
            ApplyLaunchAtLogin(Config.LaunchAtLogin, false);

            L.Set(Config.Language);
            Theme.Init(Theme.SystemPrefersDark());
            Theme.FontScale = Config.UiFontSize / 14f;

            _server = new ServerManager();
            _downloader.Changed += () => { try { if (_main != null) _main.PostDownloads(_downloader.Snapshot()); } catch { } };
            _downloader.Completed += OnDownloadCompleted;
            RescanModels();

            _main = new MainForm(this);
            _main.FormClosed += (s, e) => { if (!_exiting) FinishQuit(); };
            _main.ApplyState(_state, null, false, 0, Config, false, "");

            ThreadPool.RegisterWaitForSingleObject(_showEvent, (state, timedOut) =>
            {
                try
                {
                    if (_main != null && _main.IsHandleCreated)
                        _main.BeginInvoke((Action)ActivateFromSecondInstance);
                }
                catch { }
            }, null, Timeout.Infinite, false);

            Application.ApplicationExit += (s, e) => Cleanup();
        }

        public void RunFirst()
        {
            _main.Show();
            StartEnvProbe();
            string last = Config.LastModel;
            if (Config.AutoStart && !string.IsNullOrEmpty(last))
            {
                if (File.Exists(last))
                {
                    var m = ModelScanner.FromPath(last);
                    if (m != null)
                    {
                        _lastMissingNote = false;
                        _main.ShowIdle("");
                        RequestStart(m, Config, true);
                        return;
                    }
                }
                _lastMissingNote = true;
            }
            _main.SwitchPage("models");
            _main.ShowIdle(IdleNote);
            Publish();
        }

        private void ActivateFromSecondInstance()
        {
            try
            {
                _main.Show();
                if (_main.WindowState == FormWindowState.Minimized) _main.WindowState = FormWindowState.Normal;
                _main.Activate();
            }
            catch { }
        }

        #region 模型扫描与环境探测

        private void RescanModels()
        {
            _models = ModelScanner.Scan(Config.ModelDirs);
        }

        private void StartEnvProbe()
        {
            if (_envProbing) return;
            _envProbing = true;
            var cfg = Config.Clone();
            Task.Run(async () =>
            {
                Dictionary<string, object> env = null;
                try { env = await EnvProbe.ProbeAsync(cfg).ConfigureAwait(false); }
                catch { }
                InvokeUi(() =>
                {
                    _env = env;
                    _envProbing = false;
                    Publish();
                });
            });
        }

        #endregion

        #region 启动 / 停止模型服务

        public void RequestStart(ModelInfo model, AppConfig cfg, bool switchToChat)
        {
            if (_starting) return;
            try { cfg.Validate(); }
            catch (ConfigException cex)
            {
                _main.PostToast("error", cex.Message);
                return;
            }

            _starting = true;
            _state = "loading";
            _lastError = null;
            _lastAttemptModel = model;
            _stage = "stage.start";
            _startCfg = cfg.Clone();

            var startCfg = cfg.Clone();
            if (!AppPaths.HasNvidiaDriver() && startCfg.GpuLayers > 0) startCfg.GpuLayers = 0;

            _cts = new CancellationTokenSource();
            var cts = _cts;

            if (switchToChat) _main.SwitchPage("chat");
            _main.ShowLoading(model, startCfg);
            Publish();

            Task.Run(async () =>
            {
                try
                {
                    if (_server.IsRunning) _server.Stop();
                    int port = await _server.StartAsync(model, startCfg, msg => OnProgress(msg), cts.Token).ConfigureAwait(false);
                    InvokeUi(() => OnStartSuccess(model, startCfg, port));
                }
                catch (OperationCanceledException)
                {
                    InvokeUi(OnStartCancelled);
                }
                catch (ServerStartException ex)
                {
                    InvokeUi(() => OnStartFailed(ex.Report, model));
                }
                catch (Exception ex)
                {
                    var rep = new ErrorReport
                    {
                        Title = "启动时发生异常",
                        Summary = ex.Message,
                        TitleEn = "Unexpected error while starting",
                        SummaryEn = ex.Message,
                        LogTail = _server.LogTail()
                    };
                    rep.Suggestions.Add("点击重试；如仍失败请到「环境」页复制诊断信息");
                    rep.SuggestionsEn.Add("Retry; if it still fails, copy diagnostics from the Environment page");
                    InvokeUi(() => OnStartFailed(rep, model));
                }
            });
        }

        private void OnProgress(string msg)
        {
            _stage = msg ?? "";
            InvokeUi(() =>
            {
                if (_state != "loading") return;
                _main.UpdateLoading(_stage);
                _main.ApplyState(_state, _activeModel, _gpu, _actualPort, Config, _restartNeeded, _stage);
                long now = DateTime.UtcNow.Ticks;
                long last;
                if (_lastPushTicks == null || !long.TryParse(_lastPushTicks, out last) || (now - last) / TimeSpan.TicksPerMillisecond > 450)
                {
                    _lastPushTicks = now.ToString();
                    PublishStateOnly();
                }
            });
        }

        private void OnStartSuccess(ModelInfo model, AppConfig startCfg, int port)
        {
            _starting = false;
            _state = "running";
            _activeModel = model;
            _actualPort = port;
            _gpu = startCfg.GpuLayers > 0 && AppPaths.HasNvidiaDriver();
            _lastError = null;
            _stage = "";

            if (!SamePath(Config.LastModel, model.Path))
            {
                Config.LastModel = model.Path;
                Config.Save(AppPaths.ConfigPath);
            }
            _restartNeeded = AppConfig.LaunchSettingsDiffer(_startCfg, Config);

            _main.ShowChat(_server.Url + "/", model, _gpu, port);
            Publish();
            EnsureTray();
        }

        private void OnStartCancelled()
        {
            _starting = false;
            _state = "stopped";
            _activeModel = null;
            _gpu = false;
            _actualPort = 0;
            _stage = "";
            _startCfg = null;
            _main.ShowIdle(null);
            Publish();
        }

        private void OnStartFailed(ErrorReport report, ModelInfo model)
        {
            _starting = false;
            _state = "error";
            _activeModel = null;
            _gpu = false;
            _actualPort = 0;
            _stage = "";
            _lastError = report ?? new ErrorReport();
            _lastAttemptModel = model;
            _startCfg = null;
            _main.SwitchPage("chat");
            _main.ShowError(_lastError, model, Config);
            Publish();
        }

        public void CancelStart()
        {
            try { if (_cts != null) _cts.Cancel(); } catch { }
        }

        public void StopServer()
        {
            if (_starting)
            {
                CancelStart();
                return;
            }
            if (_server.IsRunning) _server.Stop();
            _state = "stopped";
            _activeModel = null;
            _gpu = false;
            _actualPort = 0;
            _stage = "";
            _lastError = null;
            _restartNeeded = false;
            _startCfg = null;
            _main.ShowIdle(null);
            Publish();
        }

        public void RestartServer()
        {
            if (_starting) return;
            if (_state == "loading") return;
            ModelInfo model = _activeModel ?? ModelScanner.FromPath(Config.LastModel);
            if (model == null || !File.Exists(model.Path))
            {
                _main.PostToast("warn", L.T("toast.noModelRestart"));
                _main.SwitchPage("models");
                return;
            }
            RequestStart(model, Config.Clone(), false);
        }

        public void StartLastModel()
        {
            if (_starting) return;
            string last = Config.LastModel;
            if (string.IsNullOrEmpty(last) || !File.Exists(last))
            {
                _main.PostToast("warn", L.T("toast.lastMissing"));
                _main.SwitchPage("models");
                return;
            }
            var m = ModelScanner.FromPath(last);
            if (m == null)
            {
                _main.SwitchPage("models");
                return;
            }
            RequestStart(m, Config.Clone(), true);
        }

        public void RetryLastStart()
        {
            if (_starting) return;
            ModelInfo model = _lastAttemptModel ?? ModelScanner.FromPath(Config.LastModel);
            if (model == null || !File.Exists(model.Path))
            {
                _main.SwitchPage("models");
                return;
            }
            RequestStart(model, Config.Clone(), true);
        }

        public void RetryWithCpu()
        {
            if (_starting) return;
            Config.GpuLayers = 0;
            try { Config.Validate(); } catch { }
            Config.Save(AppPaths.ConfigPath);
            ModelInfo model = _lastAttemptModel ?? ModelScanner.FromPath(Config.LastModel);
            if (model == null) { _main.SwitchPage("models"); return; }
            RequestStart(model, Config.Clone(), true);
        }

        public void OpenInBrowserSafe()
        {
            if (_state == "running")
            {
                try { Process.Start(_server.Url + "/"); } catch { }
            }
            else
            {
                _main.PostToast("warn", L.T("toast.noRunning"));
            }
        }

        public void CopyDiagnosticsSafe()
        {
            try
            {
                if (_env == null) StartEnvProbe();
                string text = EnvProbe.BuildDiagnosticReport(Config, _env, _server.LogTail(200));
                Clipboard.SetText(text);
                _main.PostToast("ok", L.F("toast.diagCopied", text.Length));
            }
            catch (Exception ex)
            {
                _main.PostToast("error", L.F("toast.copyFail", ex.Message));
            }
        }

        #endregion

        #region 状态构建与推送

        private static bool SamePath(string a, string b)
        {
            try
            {
                if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
                return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            }
            catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        }

        public Dictionary<string, object> BuildState()
        {
            var st = new Dictionary<string, object>();
            st["config"] = JsonUtil.ParseObject(AppConfigJson.Serialize(Config));

            var models = new List<Dictionary<string, object>>();
            foreach (var m in _models)
            {
                var d = new Dictionary<string, object>();
                d["name"] = m.Name;
                d["path"] = m.Path;
                d["sizeBytes"] = m.SizeBytes;
                d["sizeText"] = m.SizeText;
                d["dir"] = m.Directory;
                d["quant"] = m.Quant;
                d["hasMmproj"] = m.HasMmproj;
                d["mmprojPath"] = m.MmprojPath ?? "";
                d["modifiedUtc"] = m.ModifiedUtc ?? "";
                models.Add(d);
            }
            st["models"] = models;

            var status = new Dictionary<string, object>();
            status["state"] = _state;
            status["modelPath"] = _activeModel != null ? _activeModel.Path : (_lastAttemptModel != null && _state == "error" ? _lastAttemptModel.Path : null);
            status["modelName"] = _activeModel != null ? _activeModel.Name : (_lastAttemptModel != null && _state == "error" ? _lastAttemptModel.Name : "");
            status["port"] = _state == "running" ? _actualPort : 0;
            status["url"] = _state == "running" ? _server.Url : "";
            status["gpu"] = _gpu;
            status["stage"] = _stage;
            status["restartNeeded"] = _restartNeeded;
            status["error"] = _lastError != null && _state == "error" ? ErrorDict(_lastError) : null;
            st["status"] = status;

            st["env"] = _env;
            st["envProbing"] = _envProbing;
            st["downloads"] = _downloader.Snapshot();

            var app = new Dictionary<string, object>();
            app["version"] = EnvProbe.ClientVersion;
            app["appDir"] = AppPaths.AppDir;
            app["runtimeDir"] = AppPaths.RuntimeDir;
            app["runtimeBin"] = AppPaths.RuntimeBin;
            app["runtimeUi"] = AppPaths.RuntimeUi;
            app["runtimeSource"] = AppPaths.UsingCustomRuntime ? "custom" : "bundled";
            app["runtimeConfigured"] = AppPaths.RuntimeConfiguredPath;
            app["bundledRuntimeAvailable"] = File.Exists(AppPaths.BundledServerExe);
            app["panelDir"] = AppPaths.PanelDir;
            app["modelsDir"] = AppPaths.ModelsDir;
            app["dataDir"] = AppPaths.DataDir;
            app["logsDir"] = AppPaths.LogsDir;
            app["configPath"] = AppPaths.ConfigPath;
            app["gpuAvailable"] = GpuAvailable;
            app["idleNote"] = IdleNote ?? "";
            app["theme"] = Theme.IsDark ? "dark" : "light";
            st["app"] = app;
            return st;
        }

        private static Dictionary<string, object> ErrorDict(ErrorReport r)
        {
            var d = new Dictionary<string, object>();
            d["title"] = r.LTitle;
            d["summary"] = r.LSummary;
            d["suggestions"] = r.LSuggestions;
            d["logTail"] = r.LogTail;
            d["exitCode"] = r.ExitCode;
            d["canRetryCpu"] = r.CanRetryCpu;
            d["kind"] = r.Kind;
            return d;
        }

        private void OnDownloadCompleted(DownloadItem it)
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(it.SavePath); } catch { }
            InvokeUi(() =>
            {
                try
                {
                    if (!string.IsNullOrEmpty(dir))
                    {
                        string resolvedDir = null;
                        try { resolvedDir = Path.GetFullPath(dir).TrimEnd('\\', '/'); } catch { }
                        bool known = false;
                        if (resolvedDir != null)
                        {
                            foreach (string d in Config.ModelDirs)
                            {
                                try
                                {
                                    string rp = AppPaths.Resolve(d);
                                    if (rp != null && string.Equals(Path.GetFullPath(rp).TrimEnd('\\', '/'), resolvedDir, StringComparison.OrdinalIgnoreCase)) { known = true; break; }
                                }
                                catch { }
                            }
                        }
                        if (!known && resolvedDir != null)
                        {
                            Config.ModelDirs.Add(resolvedDir);
                            Config.Save(AppPaths.ConfigPath);
                        }
                    }
                    RescanModels();
                    _env = null;
                    Publish();
                    _main.PostToast("ok", L.IsEn ? ("Download complete: " + it.FileName) : ("下载完成：" + it.FileName));
                }
                catch { }
            });
        }

        private void Publish()
        {
            _main.ApplyState(_state, _activeModel, _gpu, _actualPort, Config, _restartNeeded, _stage);
            _main.PostState(BuildState());
        }

        private void PublishStateOnly()
        {
            _main.PostState(BuildState());
        }

        private void InvokeUi(Action action)
        {
            try
            {
                if (_main != null && !_main.IsDisposed && _main.IsHandleCreated)
                    _main.BeginInvoke(action);
            }
            catch { }
        }

        #endregion

        #region 面板命令处理

        public async Task<Dictionary<string, object>> HandleCommandAsync(Dictionary<string, object> args)
        {
            string cmd = JsonUtil.Str(args, "cmd");
            switch (cmd)
            {
                case "getState":
                    return BuildState();

                case "saveConfig":
                    {
                        var cfgObj = JsonUtil.Obj(args, "config");
                        if (cfgObj == null) throw new CommandException("缺少配置数据");
                        AppConfig newCfg;
                        try { newCfg = AppConfigJson.FromJson(JsonUtil.ToJson(cfgObj)); }
                        catch (ConfigException) { throw; }
                        catch { throw new CommandException(L.IsEn ? "Invalid configuration data" : "配置数据格式无效"); }
                        newCfg.Validate();
                        string oldRuntime = Config.RuntimeDir ?? "";
                        ApplyLaunchAtLogin(newCfg.LaunchAtLogin, true);
                        Config = newCfg;
                        AppPaths.ApplyRuntimeConfig(Config.RuntimeDir);
                        Config.Save(AppPaths.ConfigPath);
                        if (_state == "running" && _startCfg != null)
                            _restartNeeded = AppConfig.LaunchSettingsDiffer(_startCfg, Config);
                        else
                            _restartNeeded = false;
                        if (!string.Equals(oldRuntime.Trim(), (Config.RuntimeDir ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            _env = null;
                            StartEnvProbe();
                        }
                        if (!string.IsNullOrEmpty(AppPaths.RuntimeConfiguredPath) && !AppPaths.UsingCustomRuntime)
                            _main.PostToast("warn", L.IsEn
                                ? "No llama-server.exe found in that folder; " + (File.Exists(AppPaths.BundledServerExe) ? "using bundled runtime" : "runtime is missing")
                                : "该目录未找到 llama-server.exe，" + (File.Exists(AppPaths.BundledServerExe) ? "已回退到内置运行时" : "运行时仍缺失"));
                        ApplyUiPrefs();
                        Publish();
                        return BuildState();
                    }

                case "resetDefaults":
                    {
                        var d = new AppConfig();
                        d.ModelDirs = new List<string>(Config.ModelDirs);
                        d.LastModel = Config.LastModel;
                        d.Language = Config.Language;
                        d.UiFontSize = Config.UiFontSize;
                        d.Normalize();
                        d.Validate();
                        ApplyLaunchAtLogin(d.LaunchAtLogin, true);
                        Config = d;
                        AppPaths.ApplyRuntimeConfig(Config.RuntimeDir);
                        Config.Save(AppPaths.ConfigPath);
                        _env = null;
                        StartEnvProbe();
                        if (_state == "running" && _startCfg != null)
                            _restartNeeded = AppConfig.LaunchSettingsDiffer(_startCfg, Config);
                        else
                            _restartNeeded = false;
                        ApplyUiPrefs();
                        Publish();
                        _main.PostToast("ok", L.IsEn ? "Defaults restored" : "已恢复默认设置");
                        return BuildState();
                    }

                case "startModel":
                    {
                        string path = JsonUtil.Str(args, "path");
                        ModelInfo model = _models.FirstOrDefault(m => SamePath(m.Path, path)) ?? ModelScanner.FromPath(path);
                        if (model == null || !File.Exists(model.Path)) throw new CommandException((L.IsEn ? "Model file not found: " : "找不到模型文件：") + path);
                        if (_starting) throw new CommandException(L.IsEn ? "A model is already starting, please wait" : "模型正在启动中，请稍候");
                        RequestStart(model, Config.Clone(), true);
                        return BuildState();
                    }

                case "stopServer":
                    StopServer();
                    return BuildState();

                case "restartServer":
                    RestartServer();
                    return BuildState();

                case "retryCpu":
                    RetryWithCpu();
                    return BuildState();

                case "refreshModels":
                    RescanModels();
                    Publish();
                    return BuildState();

                case "addModelDir":
                    {
                        using (var dlg = new FolderBrowserDialog())
                        {
                            dlg.Description = L.IsEn ? "Choose a folder containing .gguf models" : "选择包含 .gguf 模型的文件夹";
                            dlg.ShowNewFolderButton = false;
                            if (dlg.ShowDialog(_main) != DialogResult.OK) return BuildState();
                            string dir = dlg.SelectedPath;
                            if (string.IsNullOrEmpty(dir)) return BuildState();
                            if (Config.ModelDirs.Any(d => SamePath(AppPaths.Resolve(d), dir)))
                            {
                                _main.PostToast("info", L.IsEn ? "That folder is already in the model list" : "该文件夹已在模型目录列表中");
                                return BuildState();
                            }
                            Config.ModelDirs.Add(dir);
                            Config.Save(AppPaths.ConfigPath);
                            RescanModels();
                            Publish();
                            _main.PostToast("ok", L.IsEn ? ("Folder added, " + _models.Count + " models found") : ("已添加模型文件夹，共找到 " + _models.Count + " 个模型"));
                            return BuildState();
                        }
                    }

                case "removeModelDir":
                    {
                        string raw = JsonUtil.Str(args, "dir");
                        int removed = Config.ModelDirs.RemoveAll(d => d == raw || SamePath(AppPaths.Resolve(d), AppPaths.Resolve(raw)));
                        if (removed > 0)
                        {
                            Config.Save(AppPaths.ConfigPath);
                            RescanModels();
                            Publish();
                            _main.PostToast("ok", L.IsEn ? "Model folder removed" : "已移除模型目录");
                        }
                        return BuildState();
                    }

                case "pickRuntimeDir":
                    {
                        using (var dlg = new FolderBrowserDialog())
                        {
                            dlg.Description = L.IsEn
                                ? "Choose the llama.cpp folder that contains llama-server.exe (its bin folder or the extracted root)"
                                : "选择包含 llama-server.exe 的 llama.cpp 文件夹（bin 目录或解压后的根目录）";
                            dlg.ShowNewFolderButton = false;
                            try { dlg.SelectedPath = AppPaths.UsingCustomRuntime ? AppPaths.RuntimeBin : ""; } catch { }
                            if (dlg.ShowDialog(_main) != DialogResult.OK) return new Dictionary<string, object>();
                            string dir = dlg.SelectedPath;
                            if (string.IsNullOrEmpty(dir)) return new Dictionary<string, object>();
                            string bin = AppPaths.FindRuntimeBin(dir);
                            var pr = new Dictionary<string, object>();
                            pr["path"] = dir;
                            pr["bin"] = bin ?? "";
                            pr["valid"] = bin != null;
                            return pr;
                        }
                    }

                case "getDownloads":
                    {
                        var r = new Dictionary<string, object>();
                        r["items"] = _downloader.Snapshot();
                        return r;
                    }

                case "downloadSearch":
                    {
                        var items = await _downloader.SearchAsync(JsonUtil.Str(args, "query"));
                        var r = new Dictionary<string, object>();
                        r["items"] = items;
                        return r;
                    }

                case "downloadList":
                    {
                        string source = JsonUtil.Str(args, "source", ModelDownloader.SourceModelScope);
                        string repo = JsonUtil.Str(args, "repo");
                        var files = await _downloader.ListFilesAsync(source, repo);
                        var r = new Dictionary<string, object>();
                        r["source"] = ModelDownloader.NormalizeSource(source);
                        r["repo"] = ModelDownloader.NormalizeRepo(ModelDownloader.NormalizeSource(source), repo);
                        r["files"] = files;
                        return r;
                    }

                case "downloadStart":
                    {
                        string source = JsonUtil.Str(args, "source", ModelDownloader.SourceModelScope);
                        string repo = JsonUtil.Str(args, "repo");
                        string path = JsonUtil.Str(args, "path");
                        string dir = JsonUtil.Str(args, "dir");
                        long total = 0;
                        object tv;
                        if (args.TryGetValue("total", out tv) && tv != null) long.TryParse(Convert.ToString(tv), out total);
                        var item = _downloader.Start(source, repo, path, total, dir);
                        var r = new Dictionary<string, object>();
                        r["item"] = item;
                        return r;
                    }

                case "downloadCancel":
                    _downloader.Cancel(JsonUtil.Str(args, "id"));
                    return new Dictionary<string, object>();

                case "downloadRetry":
                    _downloader.Retry(JsonUtil.Str(args, "id"));
                    return new Dictionary<string, object>();

                case "downloadRemove":
                    _downloader.Remove(JsonUtil.Str(args, "id"));
                    return new Dictionary<string, object>();

                case "openPath":
                    {
                        string kind = JsonUtil.Str(args, "kind");
                        string path = JsonUtil.Str(args, "path");
                        if (string.IsNullOrEmpty(path))
                        {
                            switch (kind)
                            {
                                case "logs": path = AppPaths.LogsDir; break;
                                case "models": path = AppPaths.ModelsDir; break;
                                case "data": path = AppPaths.DataDir; break;
                                case "runtime": path = AppPaths.RuntimeBin; break;
                                case "ui": path = AppPaths.RuntimeUi; break;
                                case "app": path = AppPaths.AppDir; break;
                                default: path = AppPaths.AppDir; break;
                            }
                        }
                        OpenWithExplorer(path);
                        return new Dictionary<string, object>();
                    }

                case "openInBrowser":
                    if (_state != "running") throw new CommandException(L.IsEn ? "No model server is running" : "当前没有运行中的模型服务");
                    try { Process.Start(_server.Url + "/"); } catch { }
                    return new Dictionary<string, object>();

                case "getLogs":
                    return BuildLogsPayload();

                case "getLog":
                    {
                        string name = Path.GetFileName(JsonUtil.Str(args, "name"));
                        if (string.IsNullOrEmpty(name)) throw new CommandException(L.IsEn ? "Invalid log file name" : "日志文件名无效");
                        string path = Path.Combine(AppPaths.LogsDir, name);
                        if (!File.Exists(path)) throw new CommandException((L.IsEn ? "Log file not found: " : "日志文件不存在：") + name);
                        string content = ReadShared(path);
                        bool current = _server != null && _server.IsRunning && _server.LogFilePath != null &&
                            string.Equals(Path.GetFileName(_server.LogFilePath), name, StringComparison.OrdinalIgnoreCase);
                        if (current)
                        {
                            string tail = _server.LogTail(40);
                            string normContent = content.Replace("\r\n", "\n").TrimEnd();
                            string normTail = (tail ?? "").Replace("\r\n", "\n").TrimEnd();
                            if (normTail.Length > 0 && !normContent.EndsWith(normTail))
                                content = normContent + "\n" + normTail + "\n";
                        }
                        var r = new Dictionary<string, object>();
                        r["name"] = name;
                        r["content"] = content;
                        r["current"] = current;
                        return r;
                    }

                case "copyDiagnostics":
                    {
                        if (_env == null) _env = await EnvProbe.ProbeAsync(Config.Clone());
                        string text = EnvProbe.BuildDiagnosticReport(Config, _env, _server.LogTail(200));
                        Clipboard.SetText(text);
                        Publish();
                        var r = new Dictionary<string, object>();
                        r["chars"] = text.Length;
                        return r;
                    }

                case "recheckEnv":
                    _env = await EnvProbe.ProbeAsync(Config.Clone());
                    Publish();
                    return BuildState();

                case "previewArgs":
                    {
                        var cfgObj = JsonUtil.Obj(args, "config");
                        AppConfig cfg;
                        try { cfg = AppConfigJson.FromJson(JsonUtil.ToJson(cfgObj ?? new Dictionary<string, object>())); }
                        catch { throw new CommandException(L.IsEn ? "Invalid configuration data" : "配置数据格式无效"); }
                        cfg.Validate();
                        ModelInfo model = _activeModel ?? ModelScanner.FromPath(Config.LastModel);
                        var placeholder = model ?? new ModelInfo { Path = "<no model selected>", Name = "" };
                        int port = _state == "running" ? _actualPort : cfg.Port;
                        string cmdline = ServerManager.BuildArguments(placeholder, cfg, port);
                        if (!string.IsNullOrEmpty(cfg.ApiKey))
                            cmdline += L.IsEn ? "   # API Key passed via LLAMA_API_KEY environment variable" : "   # API Key 通过环境变量 LLAMA_API_KEY 传入（不显示在命令行）";
                        var r = new Dictionary<string, object>();
                        r["command"] = "llama-server.exe " + cmdline;
                        r["modelSelected"] = model != null;
                        return r;
                    }

                case "showPage":
                    try { _main.SwitchPage(JsonUtil.Str(args, "key", "chat")); } catch { }
                    return new Dictionary<string, object>();

                case "copyText":
                    {
                        string text = JsonUtil.Str(args, "text");
                        Clipboard.SetText(text ?? "");
                        return new Dictionary<string, object>();
                    }

                case "quitApp":
                    try { if (_main != null && _main.IsHandleCreated) _main.BeginInvoke((Action)Shutdown); } catch { }
                    return new Dictionary<string, object>();

                default:
                    throw new CommandException((L.IsEn ? "Unknown command: " : "未知命令：") + cmd);
            }
        }

        private Dictionary<string, object> BuildLogsPayload()
        {
            var list = new List<Dictionary<string, object>>();
            try
            {
                var files = Directory.GetFiles(AppPaths.LogsDir, "*.log").ToList();
                files.Sort((a, b) =>
                {
                    string na = Path.GetFileName(a), nb = Path.GetFileName(b);
                    bool ca = na.Equals("client.log", StringComparison.OrdinalIgnoreCase);
                    bool cb = nb.Equals("client.log", StringComparison.OrdinalIgnoreCase);
                    if (ca != cb) return ca ? -1 : 1;
                    return File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a));
                });
                string curName = (_server != null && _server.IsRunning && _server.LogFilePath != null) ? Path.GetFileName(_server.LogFilePath) : null;
                foreach (string f in files)
                {
                    var fi = new FileInfo(f);
                    var d = new Dictionary<string, object>();
                    string name = fi.Name;
                    d["name"] = name;
                    d["sizeText"] = fi.Length >= 1024 ? (fi.Length / 1024.0).ToString("0.0") + " KB" : fi.Length + " B";
                    d["timeText"] = fi.LastWriteTime.ToString("MM-dd HH:mm:ss");
                    d["kind"] = name.Equals("client.log", StringComparison.OrdinalIgnoreCase) ? "client" : "server";
                    d["current"] = curName != null && name.Equals(curName, StringComparison.OrdinalIgnoreCase);
                    list.Add(d);
                }
            }
            catch { }
            var r = new Dictionary<string, object>();
            r["files"] = list;
            return r;
        }

        private static string ReadShared(string path)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                {
                    string all = sr.ReadToEnd();
                    if (all.Length > 400000) all = "…(only last 400000 chars shown)…\n" + all.Substring(all.Length - 400000);
                    return all;
                }
            }
            catch (Exception ex) { return "(read failed: " + ex.Message + ")"; }
        }

        private static void OpenWithExplorer(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                if (File.Exists(path))
                    Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (Directory.Exists(path))
                    Process.Start("explorer.exe", "\"" + path + "\"");
                else
                {
                    string parent = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                        Process.Start("explorer.exe", "\"" + parent + "\"");
                }
            }
            catch { }
        }

        private static void ApplyLaunchAtLogin(bool enabled, bool writeRegistry)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    object existing = key.GetValue("LlamaDesktop");
                    if (enabled)
                    {
                        string want = "\"" + Application.ExecutablePath + "\"";
                        if (writeRegistry || existing == null) key.SetValue("LlamaDesktop", want);
                    }
                    else
                    {
                        if (writeRegistry && existing != null) key.DeleteValue("LlamaDesktop", false);
                    }
                }
            }
            catch { }
        }

        #endregion

        #region 托盘与退出

        private void EnsureTray()
        {
            if (_tray != null) return;
            _tray = new NotifyIcon();
            try { _tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            _tray.Text = L.T("app.name");
            _tray.Visible = true;
            _tray.DoubleClick += (s, e) => ShowMain();
            RebuildTrayMenu();
        }

        private void RebuildTrayMenu()
        {
            if (_tray == null) return;
            var old = _tray.ContextMenuStrip;
            var menu = new ContextMenuStrip();
            var miShow = new ToolStripMenuItem(L.T("tray.show"));
            miShow.Font = new Font(miShow.Font, FontStyle.Bold);
            miShow.Click += (s, e) => ShowMain();
            var miModels = new ToolStripMenuItem(L.T("tray.models"));
            miModels.Click += (s, e) => { ShowMain(); _main.SwitchPage("models"); };
            var miSettings = new ToolStripMenuItem(L.T("tray.settings"));
            miSettings.Click += (s, e) => { ShowMain(); _main.SwitchPage("settings"); };
            var miRestart = new ToolStripMenuItem(L.T("tray.restart"));
            miRestart.Click += (s, e) => RestartServer();
            var miStop = new ToolStripMenuItem(L.T("tray.stop"));
            miStop.Click += (s, e) => StopServer();
            var miBrowser = new ToolStripMenuItem(L.T("tray.browser"));
            miBrowser.Click += (s, e) => OpenInBrowserSafe();
            var miLogs = new ToolStripMenuItem(L.T("tray.logs"));
            miLogs.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + AppPaths.LogsDir + "\""); } catch { } };
            var miExit = new ToolStripMenuItem(L.T("tray.exit"));
            miExit.Click += (s, e) => Shutdown();
            menu.Items.Add(miShow);
            menu.Items.Add(miModels);
            menu.Items.Add(miSettings);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miRestart);
            menu.Items.Add(miStop);
            menu.Items.Add(miBrowser);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miLogs);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);
            _tray.ContextMenuStrip = menu;
            if (old != null) { try { old.Dispose(); } catch { } }
        }

        private void ApplyUiPrefs()
        {
            L.Set(Config.Language);
            Theme.FontScale = Config.UiFontSize / 14f;
            if (_main != null) _main.ApplyUiPreferences();
            if (_tray != null) { try { _tray.Text = L.T("app.name"); } catch { } RebuildTrayMenu(); }
        }

        public void ShowMain()
        {
            try
            {
                _main.Show();
                if (_main.WindowState == FormWindowState.Minimized) _main.WindowState = FormWindowState.Normal;
                _main.Activate();
            }
            catch { }
        }

        public void OnMainHidden()
        {
            if (_tray == null) EnsureTray();
            if (_tray != null && !_balloonShown)
            {
                _balloonShown = true;
                try { _tray.ShowBalloonTip(2500, L.T("tray.tipTitle"), L.T("tray.tipText"), ToolTipIcon.Info); } catch { }
            }
        }

        public void Shutdown()
        {
            if (_exiting) return;
            FinishQuit();
        }

        private void FinishQuit()
        {
            _exiting = true;
            try { if (_cts != null) _cts.Cancel(); } catch { }
            try { _server.Stop(); } catch { }
            try
            {
                if (_tray != null)
                {
                    _tray.Visible = false;
                    _tray.Dispose();
                    _tray = null;
                }
            }
            catch { }
            try { if (_main != null && !_main.IsDisposed) _main.Close(); } catch { }
            ExitThread();
        }

        private void Cleanup()
        {
            try { _server.Dispose(); } catch { }
            try { _mutex.ReleaseMutex(); } catch { }
        }

        private void ShowFatal(Exception ex)
        {
            try
            {
                MessageBox.Show(L.F("fatal.title", ex.Message, AppPaths.LogsDir), L.T("app.name"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }

        #endregion
    }
}
