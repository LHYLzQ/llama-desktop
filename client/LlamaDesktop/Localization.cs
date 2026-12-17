using System;
using System.Collections.Generic;

namespace LlamaDesktop
{
    /// <summary>原生外壳（导航栏、托盘、加载/错误视图等）的中英文本地化。</summary>
    public static class L
    {
        public static string Lang = "zh-CN";
        public static bool IsEn { get { return Lang == "en"; } }

        public static void Set(string lang)
        {
            Lang = lang == "en" ? "en" : "zh-CN";
        }

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            {"app.name", "Llama 桌面客户端"},
            {"nav.chat", "对话"}, {"nav.models", "模型"}, {"nav.settings", "设置"}, {"nav.env", "环境"}, {"nav.logs", "日志"},
            {"rail.stopped", "已停止"}, {"rail.loading", "加载中"}, {"rail.running", "运行中"}, {"rail.error", "启动失败"},
            {"idle.title", "还没有运行中的模型"},
            {"idle.sub", "从模型库选择一个本地 GGUF 模型开始对话，所有推理都在本机完成。"},
            {"idle.pick", "选择模型"}, {"idle.startLast", "启动上次模型"},
            {"idle.missingLast", "上次的模型文件不存在，请重新选择"},
            {"idle.missingRuntime", "未找到 llama.cpp 运行时：请在「设置 → 服务与网络 → 运行时目录」指定 llama-server.exe 所在文件夹，或使用完整版安装包"},
            {"load.title", "正在启动模型"}, {"load.cancel", "取消启动"}, {"load.prep", "准备中…"},
            {"stage.start", "正在启动服务进程…"},
            {"stage.loading", "正在加载模型… 已用 {0} 秒"},
            {"stage.gpu", "正在加载模型到显存… 已用 {0} 秒"},
            {"stage.ready", "模型已就绪"},
            {"err.suggest", "修复建议"}, {"err.log", "原始日志（末尾）"},
            {"err.retry", "重试"}, {"err.cpu", "用 CPU 模式重试"}, {"err.models", "返回模型库"}, {"err.copy", "复制诊断信息"},
            {"err.nolog", "（没有捕获到日志输出）"},
            {"tray.show", "显示主窗口"}, {"tray.models", "模型库"}, {"tray.settings", "设置"},
            {"tray.restart", "重启模型服务"}, {"tray.stop", "停止模型服务"}, {"tray.browser", "在浏览器打开对话"},
            {"tray.logs", "打开日志目录"}, {"tray.exit", "退出"},
            {"tray.tipTitle", "Llama 桌面客户端"},
            {"tray.tipText", "程序仍在后台运行，点击托盘图标可重新打开窗口；右键托盘图标可退出。"},
            {"fb.webview.title", "内嵌浏览器不可用"},
            {"fb.webview.chat", "未检测到可用的 Microsoft Edge WebView2 运行时，无法内嵌显示聊天界面。\n你仍然可以用系统浏览器打开对话页面。"},
            {"fb.webview.panel", "未检测到可用的 Microsoft Edge WebView2 运行时，模型/设置/环境/日志页面需要它来显示。\n安装 WebView2 Evergreen Runtime 后重新打开客户端即可。"},
            {"fb.browser", "用浏览器打开"}, {"fb.download", "打开 WebView2 下载页"},
            {"toast.diagCopied", "诊断信息已复制到剪贴板（{0} 字符）"},
            {"toast.copyFail", "复制失败：{0}"},
            {"toast.noModelRestart", "没有可重启的模型，请先在模型库中选择"},
            {"toast.lastMissing", "上次的模型文件不存在，请重新选择模型"},
            {"toast.noRunning", "当前没有运行中的模型服务"},
            {"fatal.title", "发生未处理的错误：\r\n{0}\r\n\r\n日志目录：\r\n{1}"},
            {"tray.welcome", "程序仍在后台运行，点击托盘图标可重新打开窗口；右键托盘图标可退出。"}
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            {"app.name", "Llama Desktop"},
            {"nav.chat", "Chat"}, {"nav.models", "Models"}, {"nav.settings", "Settings"}, {"nav.env", "Environment"}, {"nav.logs", "Logs"},
            {"rail.stopped", "Stopped"}, {"rail.loading", "Loading"}, {"rail.running", "Running"}, {"rail.error", "Failed"},
            {"idle.title", "No model is running"},
            {"idle.sub", "Pick a local GGUF model from the library to start chatting. Everything runs on your machine."},
            {"idle.pick", "Choose a model"}, {"idle.startLast", "Start last model"},
            {"idle.missingLast", "The previous model file no longer exists. Please choose a model."},
            {"idle.missingRuntime", "llama.cpp runtime not found: set the folder containing llama-server.exe in Settings → Server & Network → Runtime folder, or use the full installer."},
            {"load.title", "Starting model"}, {"load.cancel", "Cancel"}, {"load.prep", "Preparing…"},
            {"stage.start", "Starting server process…"},
            {"stage.loading", "Loading model… {0}s elapsed"},
            {"stage.gpu", "Loading model into VRAM… {0}s elapsed"},
            {"stage.ready", "Model ready"},
            {"err.suggest", "Suggestions"}, {"err.log", "Raw log (tail)"},
            {"err.retry", "Retry"}, {"err.cpu", "Retry on CPU"}, {"err.models", "Back to Models"}, {"err.copy", "Copy diagnostics"},
            {"err.nolog", "(no log output captured)"},
            {"tray.show", "Show window"}, {"tray.models", "Models"}, {"tray.settings", "Settings"},
            {"tray.restart", "Restart server"}, {"tray.stop", "Stop server"}, {"tray.browser", "Open chat in browser"},
            {"tray.logs", "Open logs folder"}, {"tray.exit", "Exit"},
            {"tray.tipTitle", "Llama Desktop"},
            {"tray.tipText", "Still running in the background. Click the tray icon to reopen, or right-click to exit."},
            {"fb.webview.title", "Embedded browser unavailable"},
            {"fb.webview.chat", "Microsoft Edge WebView2 Runtime was not found, so the chat view cannot be embedded.\nYou can still open the chat page in your system browser."},
            {"fb.webview.panel", "Microsoft Edge WebView2 Runtime was not found. Models / Settings / Environment / Logs pages need it.\nInstall WebView2 Evergreen Runtime and restart the client."},
            {"fb.browser", "Open in browser"}, {"fb.download", "Get WebView2 Runtime"},
            {"toast.diagCopied", "Diagnostics copied to clipboard ({0} chars)"},
            {"toast.copyFail", "Copy failed: {0}"},
            {"toast.noModelRestart", "No model to restart. Pick one in Models first."},
            {"toast.lastMissing", "The previous model file no longer exists. Please choose a model."},
            {"toast.noRunning", "No model server is running"},
            {"fatal.title", "Unhandled error:\r\n{0}\r\n\r\nLogs folder:\r\n{1}"},
            {"tray.welcome", "Still running in the background. Click the tray icon to reopen, or right-click to exit."}
        };

        public static string T(string key)
        {
            var d = IsEn ? En : Zh;
            string v;
            if (d.TryGetValue(key, out v)) return v;
            return Zh.TryGetValue(key, out v) ? v : key;
        }

        public static string F(string key, params object[] args)
        {
            try { return string.Format(T(key), args); } catch { return T(key); }
        }
    }
}
