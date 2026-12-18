using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace LlamaDesktop
{
    public class MainForm : Form
    {
        private readonly AppController _app;

        // 布局
        private NavRail _rail;
        private Panel _content, _chatHost, _panelHost;

        // 对话页
        private WebView2 _webChat;
        private Panel _chatFallback;
        private Panel _idleView;
        private Panel _loadingBox;
        private Label _lblLoadTitle, _lblLoadModel, _lblLoadStage;
        private WaitingBar _loadBar;
        private FlatButton _btnIdlePick, _btnIdleStartLast, _btnLoadCancel;
        private string _idleNote = "";
        private bool _idleHasLast;
        private Panel _errorView, _errorBox;
        private Label _lblErrTitle, _lblErrSummary, _lblErrSuggestTitle, _lblErrSuggest, _lblErrLogTitle;
        private TextBox _txtErrLog;
        private FlatButton _btnErrRetry, _btnErrCpu, _btnErrModels, _btnErrCopy;

        // 管理面板
        private WebView2 _webPanel;
        private Panel _panelFallback;

        // WebView2 初始化
        private Task _wvInitTask;
        private CoreWebView2Environment _env;
        private bool _wvInitDone, _wvMissing, _wvInitFailed;
        private string _pendingChatUrl;
        private bool _chatReady;
        private bool _panelReady, _panelIniting, _panelFailed, _panelPending;
        private string _pendingTab;
        private bool _chatFallbackShown;

        // 状态（由 AppController 同步）
        private string _stateKey = "stopped";
        private ModelInfo _activeModel;
        private bool _gpu;
        private int _port;
        private AppConfig _config;
        private bool _restartNeeded;
        private string _currentPage = "chat";
        private string _stageRaw = "";
        private ErrorReport _lastError;
        private ModelInfo _lastErrModel;
        private Panel _fbChatTitleLbl, _fbChatBodyLbl;
        private Panel _fbPanelTitleLbl, _fbPanelBodyLbl;

        public string CurrentPageKey { get { return _currentPage; } }

        private static void Log(string msg)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LogsDir);
                File.AppendAllText(Path.Combine(AppPaths.LogsDir, "client.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + Environment.NewLine);
            }
            catch { }
        }

        public MainForm(AppController app)
        {
            _app = app;
            AutoScaleMode = AutoScaleMode.None;
            Text = L.T("app.name");
            BackColor = Theme.ContentBg;
            ForeColor = Theme.Text;
            Font = Theme.Font(9f);
            ClientSize = new Size(1360, 860);
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Theme.ApplyDarkTitleBar(this);
            BuildUi();
            FormClosing += MainForm_FormClosing;
            Shown += (s, e) => { EnsureWebViewInit(); LayoutAll(); };
        }

        #region 界面构建

        private void BuildUi()
        {
            _rail = new NavRail();
            _rail.Dock = DockStyle.Left;
            _rail.Version = "v" + EnvProbe.ClientVersion;
            _rail.NavClicked += key => SwitchPage(key);
            Controls.Add(_rail);

            _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.ContentBg };
            Controls.Add(_content);
            _content.BringToFront();

            BuildChatViews();
            BuildPanel();
            Load += (s, e) => LayoutAll();
            Resize += (s, e) => LayoutAll();
        }

        private void BuildChatViews()
        {
            _chatHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.ContentBg };
            _content.Controls.Add(_chatHost);

            // 空闲态
            _idleView = new Panel { Dock = DockStyle.Fill, BackColor = Theme.ContentBg };
            _idleView.Paint += IdleView_Paint;
            _btnIdlePick = new FlatButton { Text = L.T("idle.pick"), Primary = true, Size = new Size(132, 40), Font = Theme.Font(10f, FontStyle.Bold), BackColor = Theme.ContentBg };
            _btnIdleStartLast = new FlatButton { Text = L.T("idle.startLast"), Size = new Size(140, 40), BackColor = Theme.ContentBg, Visible = false };
            _btnIdlePick.Click += (s, e) => SwitchPage("models");
            _btnIdleStartLast.Click += (s, e) => _app.StartLastModel();
            _idleView.Controls.Add(_btnIdlePick);
            _idleView.Controls.Add(_btnIdleStartLast);
            _idleView.Resize += (s, e) => LayoutIdle();
            _chatHost.Controls.Add(_idleView);

            // 加载态
            _loadingBox = new Panel { BackColor = Theme.ContentBg, Size = new Size(560, 210), Visible = false };
            _lblLoadTitle = new Label { Text = L.T("load.title"), Font = Theme.Font(16f, FontStyle.Bold), ForeColor = Theme.Text, BackColor = Theme.ContentBg, AutoSize = true, Location = new Point(0, 0) };
            _lblLoadModel = new Label { Text = "", Font = Theme.Font(9.5f), ForeColor = Theme.SubText, BackColor = Theme.ContentBg, AutoSize = true, Location = new Point(2, 40) };
            _loadBar = new WaitingBar { Location = new Point(0, 82), Size = new Size(560, 4) };
            _lblLoadStage = new Label { Text = L.T("load.prep"), Font = Theme.Font(9f), ForeColor = Theme.SubText, BackColor = Theme.ContentBg, AutoSize = true, Location = new Point(2, 100) };
            _btnLoadCancel = new FlatButton { Text = L.T("load.cancel"), Size = new Size(120, 38), Location = new Point(0, 156), BackColor = Theme.ContentBg };
            _btnLoadCancel.Click += (s, e) => _app.CancelStart();
            _loadingBox.Controls.Add(_lblLoadTitle);
            _loadingBox.Controls.Add(_lblLoadModel);
            _loadingBox.Controls.Add(_loadBar);
            _loadingBox.Controls.Add(_lblLoadStage);
            _loadingBox.Controls.Add(_btnLoadCancel);
            _chatHost.Controls.Add(_loadingBox);

            // 错误态
            _errorView = new Panel { Dock = DockStyle.Fill, BackColor = Theme.ContentBg, Visible = false };
            _errorBox = new Panel { BackColor = Theme.ContentBg, Size = new Size(760, 520) };
            _lblErrTitle = new Label { Font = Theme.Font(15f, FontStyle.Bold), ForeColor = Theme.Danger, BackColor = Theme.ContentBg, AutoSize = true, Location = new Point(0, 0) };
            _lblErrSummary = new Label { Font = Theme.Font(9.5f), ForeColor = Theme.Text, BackColor = Theme.ContentBg, AutoSize = false };
            _lblErrSuggestTitle = new Label { Text = L.T("err.suggest"), Font = Theme.Font(9f, FontStyle.Bold), ForeColor = Theme.SubText, BackColor = Theme.ContentBg, AutoSize = true };
            _lblErrSuggest = new Label { Font = Theme.Font(9.5f), ForeColor = Theme.SubText, BackColor = Theme.ContentBg, AutoSize = false };
            _lblErrLogTitle = new Label { Text = L.T("err.log"), Font = Theme.Font(8.5f), ForeColor = Theme.SubText, BackColor = Theme.ContentBg, AutoSize = true };
            _txtErrLog = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Panel, ForeColor = Theme.SubText,
                Font = new Font("Consolas", 8.5f), WordWrap = false
            };
            _btnErrRetry = new FlatButton { Text = L.T("err.retry"), Primary = true, Size = new Size(96, 38), BackColor = Theme.ContentBg };
            _btnErrCpu = new FlatButton { Text = L.T("err.cpu"), Size = new Size(148, 38), BackColor = Theme.ContentBg };
            _btnErrModels = new FlatButton { Text = L.T("err.models"), Size = new Size(110, 38), BackColor = Theme.ContentBg };
            _btnErrCopy = new FlatButton { Text = L.T("err.copy"), Size = new Size(122, 38), BackColor = Theme.ContentBg };
            _btnErrRetry.Click += (s, e) => _app.RetryLastStart();
            _btnErrCpu.Click += (s, e) => _app.RetryWithCpu();
            _btnErrModels.Click += (s, e) => SwitchPage("models");
            _btnErrCopy.Click += (s, e) => _app.CopyDiagnosticsSafe();
            _errorBox.Controls.Add(_lblErrTitle);
            _errorBox.Controls.Add(_lblErrSummary);
            _errorBox.Controls.Add(_lblErrSuggestTitle);
            _errorBox.Controls.Add(_lblErrSuggest);
            _errorBox.Controls.Add(_lblErrLogTitle);
            _errorBox.Controls.Add(_txtErrLog);
            _errorBox.Controls.Add(_btnErrRetry);
            _errorBox.Controls.Add(_btnErrCpu);
            _errorBox.Controls.Add(_btnErrModels);
            _errorBox.Controls.Add(_btnErrCopy);
            _errorView.Controls.Add(_errorBox);
            _errorView.Resize += (s, e) => CenterIn(_errorBox, _errorView);
            _chatHost.Controls.Add(_errorView);
            _errorView.BringToFront();

            // WebView2 运行时缺失时的对话回退
            _chatFallback = MakeFallback(L.T("fb.webview.title"), L.T("fb.webview.chat"), L.T("fb.browser"), () => _app.OpenInBrowserSafe());
            _chatFallback.Dock = DockStyle.Fill;
            _chatFallback.Visible = false;
            _chatHost.Controls.Add(_chatFallback);
        }

        private void BuildPanel()
        {
            _panelHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.ContentBg, Visible = false };
            _content.Controls.Add(_panelHost);
            _panelFallback = MakeFallback(L.T("fb.webview.title"), L.T("fb.webview.panel"), L.T("fb.download"),
                () => { try { Process.Start(new ProcessStartInfo("https://developer.microsoft.com/microsoft-edge/webview2/") { UseShellExecute = true }); } catch { } });
            _panelFallback.Dock = DockStyle.Fill;
            _panelFallback.Visible = false;
            _panelHost.Controls.Add(_panelFallback);
        }

        private Panel MakeFallback(string title, string body, string btn, Action onClick)
        {
            var p = new Panel { BackColor = Theme.ContentBg };
            var l1 = new Label { Text = title, Font = Theme.Font(14f, FontStyle.Bold), ForeColor = Theme.Text, BackColor = Theme.ContentBg, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };
            var l2 = new Label { Text = body, Font = Theme.Font(9.5f), ForeColor = Theme.SubText, BackColor = Theme.ContentBg, AutoSize = false, TextAlign = ContentAlignment.TopCenter };
            var b = new FlatButton { Text = btn, Primary = true, Size = new Size(190, 40), BackColor = Theme.ContentBg };
            b.Click += (s, e) => onClick();
            p.Controls.Add(l1);
            p.Controls.Add(l2);
            p.Controls.Add(b);
            p.Resize += (s, e) =>
            {
                int cx = p.ClientSize.Width / 2, cy = p.ClientSize.Height / 2;
                l1.SetBounds(0, cy - 100, p.ClientSize.Width, 34);
                l2.SetBounds(0, cy - 58, p.ClientSize.Width, 56);
                b.Location = new Point(cx - 95, cy + 16);
            };
            return p;
        }

        #endregion

        #region 布局与绘制

        private void LayoutAll()
        {
            LayoutIdle();
            CenterIn(_loadingBox, _chatHost);
            CenterIn(_errorBox, _errorView);
            LayoutIdleButtons();
        }

        private static void CenterIn(Control box, Control host)
        {
            if (box == null || host == null || box.Parent != host) return;
            int x = Math.Max(0, (host.ClientSize.Width - box.Width) / 2);
            int y = Math.Max(0, (host.ClientSize.Height - box.Height) / 2);
            box.Location = new Point(x, y);
        }

        private void LayoutIdle()
        {
            if (_idleView == null) return;
            _btnIdleStartLast.Visible = _idleHasLast;
            LayoutIdleButtons();
            _idleView.Invalidate();
        }

        private void LayoutIdleButtons()
        {
            if (_idleView == null) return;
            int W = _idleView.ClientSize.Width, H = _idleView.ClientSize.Height;
            int cy = H / 2;
            int bw = _btnIdlePick.Width + (_idleHasLast ? 12 + _btnIdleStartLast.Width : 0);
            int bx = W / 2 - bw / 2;
            _btnIdlePick.Location = new Point(bx, cy + 66);
            _btnIdleStartLast.Location = new Point(bx + _btnIdlePick.Width + 12, cy + 66);
        }

        private void IdleView_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ContentBg);
            int W = _idleView.ClientSize.Width, H = _idleView.ClientSize.Height;
            int cy = H / 2;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            // llama 闪电 logo
            IconPainter.DrawLlamaLogo(g, new RectangleF(W / 2f - 26, cy - 150, 52, 52), Theme.Text);
            // 标题
            TextRenderer.DrawText(g, L.T("idle.title"), Theme.Font(15f, FontStyle.Bold),
                new Rectangle(0, cy - 74, W, 32), Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            string sub = L.T("idle.sub");
            TextRenderer.DrawText(g, sub, Theme.Font(9.5f), new Rectangle(W / 2 - 320, cy - 38, 640, 44), Theme.SubText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            if (!string.IsNullOrEmpty(_idleNote))
            {
                TextRenderer.DrawText(g, _idleNote, Theme.Font(9f), new Rectangle(0, cy + 4, W, 22), Theme.Amber,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private string FormatStage(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return L.T("load.prep");
            if (raw == "stage.start") return L.T("stage.start");
            if (raw == "stage.ready") return L.T("stage.ready");
            if (raw.StartsWith("stage.loading:"))
            {
                int s; int.TryParse(raw.Substring("stage.loading:".Length), out s);
                return L.F("stage.loading", s);
            }
            if (raw.StartsWith("stage.gpu:"))
            {
                int s; int.TryParse(raw.Substring("stage.gpu:".Length), out s);
                return L.F("stage.gpu", s);
            }
            return raw;
        }

        #endregion

        #region 页面切换与状态

        public void SwitchPage(string key)
        {
            if (key == null) key = "chat";
            _currentPage = key;
            _rail.ActiveKey = key;
            bool chat = key == "chat";
            _chatHost.Visible = chat;
            _panelHost.Visible = !chat;
            if (!chat)
            {
                _pendingTab = key;
                EnsureWebViewInit();
                if (_panelReady) SendShowTab(key);
                else EnsurePanelAsync();
            }
        }

        /// <summary>由 AppController 在状态变化时调用，刷新导航栏、标题与窗口标题。</summary>
        public void ApplyState(string stateKey, ModelInfo model, bool gpu, int port, AppConfig cfg, bool restartNeeded, string stageRaw)
        {
            _stateKey = stateKey ?? "stopped";
            _activeModel = model;
            _gpu = gpu;
            _port = port;
            _config = cfg;
            _restartNeeded = restartNeeded;
            _stageRaw = stageRaw ?? "";

            string level = "off", label = L.T("rail.stopped");
            if (_stateKey == "loading") { level = "busy"; label = L.T("rail.loading"); }
            else if (_stateKey == "running") { level = "ok"; label = L.T("rail.running"); }
            else if (_stateKey == "error") { level = "error"; label = L.T("rail.error"); }
            _rail.SetStatus(level, label);

            Text = L.T("app.name") + (_stateKey == "running" && _activeModel != null ? " — " + _activeModel.Name : "");
            if (_loadingBox != null && _loadingBox.Visible) _lblLoadStage.Text = FormatStage(_stageRaw);
            if (_idleView != null) _idleView.Invalidate();
        }

        /// <summary>语言 / 字号设置变化后刷新原生外壳。</summary>
        public void ApplyUiPreferences()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((Action)ApplyUiPreferences); } catch { } return; }
            _config = _app.Config;
            _rail.ReloadStrings();
            // 根据当前状态重刷导航底部标签
            ApplyState(_stateKey, _activeModel, _gpu, _port, _config, _restartNeeded, _stageRaw);
            // 空闲页按钮与文字
            _btnIdlePick.Text = L.T("idle.pick");
            _btnIdlePick.Font = Theme.Font(10f, FontStyle.Bold);
            _btnIdleStartLast.Text = L.T("idle.startLast");
            _btnIdleStartLast.Font = Theme.Font(9.5f);
            LayoutIdle();
            // 加载页
            _lblLoadTitle.Text = L.T("load.title");
            _lblLoadTitle.Font = Theme.Font(16f, FontStyle.Bold);
            _lblLoadModel.Font = Theme.Font(9.5f);
            _lblLoadStage.Font = Theme.Font(9f);
            _lblLoadStage.Text = FormatStage(_stageRaw);
            _btnLoadCancel.Text = L.T("load.cancel");
            _btnLoadCancel.Font = Theme.Font(9.5f);
            // 错误页（若正在显示）
            if (_errorView != null && _errorView.Visible && _lastError != null)
                ShowError(_lastError, _lastErrModel, _config);
            BackColor = Theme.ContentBg;
        }

        private ModelInfo LastModelInfo()
        {
            if (_config == null || string.IsNullOrEmpty(_config.LastModel)) return null;
            return ModelScanner.FromPath(_config.LastModel);
        }

        public void ShowIdle(string note)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => ShowIdle(note))); return; }
            _idleNote = note ?? "";
            var last = LastModelInfo();
            _idleHasLast = last != null;
            _idleView.Visible = true;
            _loadingBox.Visible = false;
            _errorView.Visible = false;
            _chatFallback.Visible = false;
            if (_webChat != null) _webChat.Visible = false;
            LayoutIdle();
        }

        public void ShowLoading(ModelInfo model, AppConfig cfg)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => ShowLoading(model, cfg))); return; }
            _idleView.Visible = false;
            _errorView.Visible = false;
            _chatFallback.Visible = false;
            if (_webChat != null) _webChat.Visible = false;
            _loadingBox.Visible = true;
            _lblLoadTitle.Text = L.T("load.title");
            _lblLoadTitle.ForeColor = Theme.Text;
            string gpuTxt = (cfg != null && cfg.GpuLayers > 0 && _app.GpuAvailable) ? "GPU" : "CPU";
            _lblLoadModel.Text = (model != null ? model.Name : "") + (model != null ? "   ·   " + model.SizeText : "") +
                (cfg != null ? "   ·   " + (L.IsEn ? "ctx " : "上下文 ") + cfg.CtxSize : "") +
                "   ·   " + gpuTxt;
            _stageRaw = "";
            _lblLoadStage.Text = FormatStage("");
            _loadBar.Visible = true;
            _btnLoadCancel.Visible = true;
            _loadingBox.Visible = true;
            _loadingBox.BringToFront();
            CenterIn(_loadingBox, _chatHost);
        }

        public void UpdateLoading(string stageRaw)
        {
            if (InvokeRequired) { try { BeginInvoke((Action)(() => UpdateLoading(stageRaw))); } catch { } return; }
            _stageRaw = stageRaw ?? "";
            if (_loadingBox.Visible) _lblLoadStage.Text = FormatStage(_stageRaw);
        }

        public void ShowChat(string url, ModelInfo model, bool gpu, int port)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => ShowChat(url, model, gpu, port))); return; }
            _idleView.Visible = false;
            _loadingBox.Visible = false;
            _errorView.Visible = false;
            _chatFallback.Visible = false;
            if (_wvMissing || _wvInitFailed)
            {
                _chatFallbackVisible(true);
                _pendingChatUrl = url;
                return;
            }
            if (_webChat != null) _webChat.Visible = true;
            NavigateChat(url);
        }

        private void _chatFallbackVisible(bool v)
        {
            _chatFallbackShown = v;
            _chatFallback.Visible = v;
            if (v) _chatFallback.BringToFront();
            if (!v && _webChat != null) _webChat.Visible = true;
        }

        private void NavigateChat(string url)
        {
            _pendingChatUrl = url;
            if (_chatReady && _webChat != null)
            {
                try
                {
                    Log("chat nav " + url);
                    _webChat.CoreWebView2.Navigate(url);
                    _pendingChatUrl = null;
                }
                catch (Exception ex) { Log("chat nav failed " + ex.Message); }
            }
        }

        #endregion

        #region 错误视图

        public void ShowError(ErrorReport report, ModelInfo model, AppConfig cfg)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => ShowError(report, model, cfg))); return; }
            if (report == null) report = new ErrorReport();
            _lastError = report;
            _lastErrModel = model;
            _idleView.Visible = false;
            _loadingBox.Visible = false;
            _chatFallback.Visible = false;
            if (_webChat != null) _webChat.Visible = false;
            _errorView.Visible = true;
            _errorView.BringToFront();

            // 字体（跟随语言/字号设置刷新）
            _lblErrTitle.Font = Theme.Font(15f, FontStyle.Bold);
            _lblErrSummary.Font = Theme.Font(9.5f);
            _lblErrSuggestTitle.Font = Theme.Font(9f, FontStyle.Bold);
            _lblErrSuggest.Font = Theme.Font(9.5f);
            _lblErrLogTitle.Font = Theme.Font(8.5f);
            _btnErrRetry.Font = Theme.Font(9.5f);
            _btnErrCpu.Font = Theme.Font(9.5f);
            _btnErrModels.Font = Theme.Font(9.5f);
            _btnErrCopy.Font = Theme.Font(9.5f);

            _lblErrTitle.Text = report.LTitle;
            _lblErrSuggestTitle.Text = L.T("err.suggest");
            _lblErrLogTitle.Text = L.T("err.log");
            _btnErrRetry.Text = L.T("err.retry");
            _btnErrCpu.Text = L.T("err.cpu");
            _btnErrModels.Text = L.T("err.models");
            _btnErrCopy.Text = L.T("err.copy");

            int W = 780;
            int y = 0;
            int th = TextRenderer.MeasureText(report.LTitle, _lblErrTitle.Font).Height;
            _lblErrTitle.Location = new Point(0, y);
            y += th + 12;

            string summary = report.LSummary ?? "";
            int sh = MeasureLabel(summary, _lblErrSummary.Font, W);
            _lblErrSummary.Text = summary;
            _lblErrSummary.SetBounds(0, y, W, sh);
            y += sh + 16;

            _lblErrSuggestTitle.Location = new Point(0, y);
            y += 26;
            string sug = "";
            var list = report.LSuggestions;
            if (list != null)
                for (int i = 0; i < list.Count; i++) sug += "•  " + list[i] + (i < list.Count - 1 ? "\n" : "");
            if (sug.Length == 0) sug = "•  " + (L.IsEn ? "Check the end of the log below for error / failed lines" : "查看下方原始日志末尾的 error / failed 行");
            int gh = MeasureLabel(sug, _lblErrSuggest.Font, W);
            _lblErrSuggest.Text = sug;
            _lblErrSuggest.SetBounds(0, y, W, gh);
            y += gh + 16;

            _lblErrLogTitle.Location = new Point(0, y);
            y += 24;
            _txtErrLog.SetBounds(0, y, W, 168);
            _txtErrLog.BackColor = Theme.Panel;
            _txtErrLog.ForeColor = Theme.SubText;
            _txtErrLog.Text = string.IsNullOrEmpty(report.LogTail) ? L.T("err.nolog") : report.LogTail;
            _txtErrLog.SelectionStart = _txtErrLog.TextLength;
            _txtErrLog.ScrollToCaret();
            y += 168 + 14;

            // 按钮根据文字宽度自适应
            int pad = 30;
            _btnErrRetry.Width = Math.Max(84, TextRenderer.MeasureText(_btnErrRetry.Text, _btnErrRetry.Font).Width + pad);
            _btnErrCpu.Width = Math.Max(120, TextRenderer.MeasureText(_btnErrCpu.Text, _btnErrCpu.Font).Width + pad);
            _btnErrModels.Width = Math.Max(96, TextRenderer.MeasureText(_btnErrModels.Text, _btnErrModels.Font).Width + pad);
            _btnErrCopy.Width = Math.Max(100, TextRenderer.MeasureText(_btnErrCopy.Text, _btnErrCopy.Font).Width + pad);

            _btnErrRetry.Location = new Point(0, y);
            _btnErrCpu.Visible = report.CanRetryCpu;
            _btnErrCpu.Location = new Point(_btnErrRetry.Right + 8, y);
            int bx = _btnErrCpu.Visible ? _btnErrCpu.Right + 8 : _btnErrRetry.Right + 8;
            _btnErrModels.Location = new Point(bx, y);
            _btnErrCopy.Location = new Point(_btnErrModels.Right + 8, y);
            y += 38;

            _errorBox.Size = new Size(W, y);
            _errorBox.BackColor = Theme.ContentBg;
            _errorView.BackColor = Theme.ContentBg;
            CenterIn(_errorBox, _errorView);
        }

        private static int MeasureLabel(string text, Font font, int width)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            var sz = TextRenderer.MeasureText(text, font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            return Math.Max(font.Height, sz.Height + 4);
        }

        #endregion

        #region WebView2 初始化与桥接

        private void EnsureWebViewInit()
        {
            if (_wvInitTask == null) _wvInitTask = InitWebViewsAsync();
        }

        private void CreateChatWebView()
        {
            DisposeChatWebView();
            _webChat = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Theme.ContentBg, Visible = false };
            _chatHost.Controls.Add(_webChat);
            _webChat.SendToBack();
            try { IntPtr h = _webChat.Handle; } catch { }
        }

        private void DisposeChatWebView()
        {
            if (_webChat != null)
            {
                try { _webChat.Dispose(); } catch { }
                try { _chatHost.Controls.Remove(_webChat); } catch { }
                _webChat = null;
                _chatReady = false;
            }
        }

        private async Task<bool> TryProbeAsync(string args)
        {
            try
            {
                CoreWebView2EnvironmentOptions opts = string.IsNullOrWhiteSpace(args) ? null : new CoreWebView2EnvironmentOptions(args);
                var env = await CoreWebView2Environment.CreateAsync(null, AppPaths.WebViewDir, opts);
                if (_webChat == null) CreateChatWebView();
                var web = _webChat;
                await web.EnsureCoreWebView2Async(env);
                var core = web.CoreWebView2;
                var tcs = new TaskCompletionSource<bool>();
                EventHandler<CoreWebView2ProcessFailedEventArgs> pf = (s, e) =>
                {
                    if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) tcs.TrySetResult(false);
                };
                EventHandler<CoreWebView2NavigationCompletedEventArgs> nv = (s, e) => tcs.TrySetResult(e.IsSuccess);
                core.ProcessFailed += pf;
                core.NavigationCompleted += nv;
                core.Navigate("about:blank");
                var done = await Task.WhenAny(tcs.Task, Task.Delay(4000));
                bool ok = done == tcs.Task && tcs.Task.Result;
                core.ProcessFailed -= pf;
                core.NavigationCompleted -= nv;
                if (ok)
                {
                    _env = env;
                    _chatReady = true;
                    Log("webview ready, args=" + (args ?? "(default)"));
                    HookChatEvents(core);
                    return true;
                }
                Log("webview probe failed, args=" + (args ?? "(default)"));
                DisposeChatWebView();
                return false;
            }
            catch (WebView2RuntimeNotFoundException)
            {
                _wvMissing = true;
                Log("webview runtime not found");
                return false;
            }
            catch (Exception ex)
            {
                Log("webview probe error: " + ex.Message);
                DisposeChatWebView();
                return false;
            }
        }

        private async Task InitWebViewsAsync()
        {
            string envArgs = Environment.GetEnvironmentVariable("LLAMA_CLIENT_WEBVIEW_ARGS");
            string first = string.IsNullOrWhiteSpace(envArgs) ? null : envArgs;
            bool ok = await TryProbeAsync(first);
            if (!ok && first == null)
            {
                // 等旧的 WebView2 环境/控件彻底释放后再用 --no-sandbox 重建
                await Task.Delay(500);
                try { GC.Collect(); GC.WaitForPendingFinalizers(); } catch { }
                Log("retry webview with --no-sandbox");
                ok = await TryProbeAsync("--no-sandbox");
            }
            if (!ok)
            {
                if (_wvMissing) _wvMissing = true;
                else _wvInitFailed = true;
                Log("webview unavailable (missing=" + _wvMissing + ")");
                if (_currentPage == "chat")
                {
                    if (_app.ServerRunning) _chatFallbackVisible(true);
                    else ShowIdle(_app.IdleNote);
                }
                if (_currentPage != "chat") ShowPanelFallback();
            }
            else
            {
                if (_pendingChatUrl != null && _currentPage == "chat")
                {
                    string u = _pendingChatUrl;
                    NavigateChat(u);
                }
                else if (_currentPage == "chat" && _app.ServerRunning && _webChat != null)
                {
                    _webChat.Visible = true;
                }
            }
            _wvInitDone = true;
            if (ok && _currentPage != "chat") EnsurePanelAsync();
        }

        private void HookChatEvents(CoreWebView2 core)
        {
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.IsStatusBarEnabled = false;
            core.NavigationCompleted += (s, e) => Log("chat nav completed ok=" + e.IsSuccess + " status=" + e.WebErrorStatus + " http=" + e.HttpStatusCode);
            core.NewWindowRequested += (s, e) => { e.Handled = true; OpenExternal(e.Uri); };
        }

        private async void EnsurePanelAsync()
        {
            if (_panelReady || _panelIniting || _panelFailed) return;
            if (!_wvInitDone) { _panelPending = true; return; }
            if (_wvMissing || _wvInitFailed) { ShowPanelFallback(); _panelFailed = true; return; }
            if (!File.Exists(Path.Combine(AppPaths.PanelDir, "index.html")))
            {
                Log("panel dir missing: " + AppPaths.PanelDir);
                ShowPanelFallback();
                _panelFailed = true;
                return;
            }
            _panelIniting = true;
            try
            {
                if (_webPanel != null)
                {
                    try { _webPanel.Dispose(); } catch { }
                    try { _panelHost.Controls.Remove(_webPanel); } catch { }
                    _webPanel = null;
                }
                _webPanel = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Theme.ContentBg };
                _panelHost.Controls.Add(_webPanel);
                _webPanel.SendToBack();
                try { IntPtr h = _webPanel.Handle; } catch { }
                await _webPanel.EnsureCoreWebView2Async(_env);
                var core = _webPanel.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = true;
                core.Settings.IsStatusBarEnabled = false;
                core.SetVirtualHostNameToFolderMapping("panel.local", AppPaths.PanelDir, CoreWebView2HostResourceAccessKind.Allow);
                core.WebMessageReceived += OnPanelMessage;
                core.ProcessFailed += (s, e) => Log("panel process failed: kind=" + e.ProcessFailedKind + " reason=" + e.Reason + " exit=" + e.ExitCode);
                core.NavigationStarting += (s, e) => Log("panel nav starting " + e.Uri);
                core.NavigationCompleted += (s, e) =>
                {
                    Log("panel nav ok=" + e.IsSuccess + " status=" + e.WebErrorStatus + " http=" + e.HttpStatusCode);
                    if (!e.IsSuccess) return;
                    _panelReady = true;
                    PostState(_app.BuildState());
                    string tab = string.IsNullOrEmpty(_pendingTab) ? _currentPage : _pendingTab;
                    if (tab != "chat") SendShowTab(tab);
                };
                core.NewWindowRequested += (s, e) => { e.Handled = true; OpenExternal(e.Uri); };
                core.Navigate("https://panel.local/index.html");
            }
            catch (Exception ex)
            {
                Log("panel init failed: " + ex.Message);
                ShowPanelFallback();
                _panelFailed = true;
            }
            finally { _panelIniting = false; }
        }

        private void ShowPanelFallback()
        {
            _panelFallback.Visible = true;
            _panelFallback.BringToFront();
        }

        private void SendShowTab(string key)
        {
            if (!_panelReady || _webPanel == null) return;
            try
            {
                if (key != "chat")
                    _webPanel.CoreWebView2.ExecuteScriptAsync("window.__panel && window.__panel.showTab('" + key + "')");
            }
            catch { }
        }

        private async void OnPanelMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string id = "";
            try
            {
                var d = JsonUtil.ParseObject(e.WebMessageAsJson);
                id = JsonUtil.Str(d, "id");
                var resp = await _app.HandleCommandAsync(d);
                var env = new Dictionary<string, object>();
                env["id"] = id;
                env["ok"] = true;
                env["data"] = resp ?? new Dictionary<string, object>();
                PostToPanel(JsonUtil.ToJson(env));
            }
            catch (CommandException cex)
            {
                var env = new Dictionary<string, object> { { "id", id }, { "ok", false }, { "error", cex.Message } };
                PostToPanel(JsonUtil.ToJson(env));
            }
            catch (Exception ex)
            {
                Log("panel cmd error: " + ex);
                var env = new Dictionary<string, object> { { "id", id }, { "ok", false }, { "error", "Internal error: " + ex.Message } };
                PostToPanel(JsonUtil.ToJson(env));
            }
        }

        private void PostToPanel(string json)
        {
            try
            {
                // 不依赖 _panelReady：页面脚本在 NavigationCompleted 之前发出的首个命令（如 getState）也要能收到响应，
                // 否则会等待 30 秒超时并把界面覆盖成错误横幅。
                if (_webPanel != null && _webPanel.CoreWebView2 != null)
                    _webPanel.CoreWebView2.PostWebMessageAsJson(json);
            }
            catch { }
        }

        public void PostState(Dictionary<string, object> state)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((Action)(() => PostState(state))); } catch { } return; }
            var msg = new Dictionary<string, object> { { "event", "state" }, { "state", state } };
            PostToPanel(JsonUtil.ToJson(msg));
        }

        /// <summary>向面板推送下载任务列表/进度更新。</summary>
        public void PostDownloads(List<Dictionary<string, object>> items)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((Action)(() => PostDownloads(items))); } catch { } return; }
            if (!_panelReady) return;
            var msg = new Dictionary<string, object> { { "event", "downloads" }, { "items", items } };
            PostToPanel(JsonUtil.ToJson(msg));
        }

        /// <summary>通知：面板可见时用面板内 toast，否则（对话页/加载错误页）用系统消息框。</summary>
        public void PostToast(string level, string message)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((Action)(() => PostToast(level, message))); } catch { } return; }
            if (_panelReady && _currentPage != "chat" && _panelHost.Visible)
            {
                var msg = new Dictionary<string, object> { { "event", "toast" }, { "level", level ?? "info" }, { "message", message ?? "" } };
                PostToPanel(JsonUtil.ToJson(msg));
            }
            else
            {
                try
                {
                    Icon ic = level == "error" ? SystemIcons.Error : (level == "warn" ? SystemIcons.Warning : SystemIcons.Information);
                    MessageBox.Show(this, message ?? "", L.T("app.name"), MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1);
                }
                catch { }
            }
        }

        private static void OpenExternal(string url)
        {
            try
            {
                if (Uri.TryCreate(url, UriKind.Absolute, out Uri u) && (u.Scheme == "http" || u.Scheme == "https"))
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { }
        }

        public void OpenExternalSafe(string url)
        {
            OpenExternal(url);
        }

        #endregion

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_app.IsExiting) return;
            if (e.CloseReason == CloseReason.UserClosing && _app.Config.CloseToTray)
            {
                e.Cancel = true;
                Hide();
                _app.OnMainHidden();
            }
        }
    }
}
