using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace LlamaDesktop
{
    public static class EnvProbe
    {
        public static string ClientVersion
        {
            get
            {
                try
                {
                    var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                    return v.Major + "." + v.Minor + "." + v.Build;
                }
                catch { return "2.0.0"; }
            }
        }

        public static async Task<Dictionary<string, object>> ProbeAsync(AppConfig cfg)
        {
            var env = new Dictionary<string, object>();
            env["clientVersion"] = ClientVersion;

            // ---------- 运行时 ----------
            var runtime = new Dictionary<string, object>();
            string versionOut = await RunAsync(AppPaths.ServerExe, "--version", 8000);
            string verRaw = versionOut == null ? "" : versionOut.Trim();
            runtime["raw"] = FirstLines(verRaw, 3);
            runtime["exists"] = File.Exists(AppPaths.ServerExe);
            string build = "", commit = "", compiler = "";
            var m = Regex.Match(verRaw, @"version:\s*([^\s]+)\s*\(build\s*(\d+),\s*commit\s*([0-9a-fA-F]+)\)");
            if (m.Success)
            {
                runtime["semver"] = m.Groups[1].Value;
                build = "b" + m.Groups[2].Value;
                commit = m.Groups[3].Value;
            }
            var mc = Regex.Match(verRaw, @"built with\s+(.+)");
            if (mc.Success) compiler = mc.Groups[1].Value.Trim();
            runtime["build"] = build;
            runtime["commit"] = commit;
            runtime["compiler"] = compiler;
            runtime["ok"] = File.Exists(AppPaths.ServerExe) && build.Length > 0;
            runtime["path"] = AppPaths.ServerExe;
            runtime["usingCustom"] = AppPaths.UsingCustomRuntime;
            runtime["configured"] = AppPaths.RuntimeConfiguredPath;
            runtime["bundledExists"] = File.Exists(AppPaths.BundledServerExe);
            runtime["customInvalid"] = !string.IsNullOrEmpty(AppPaths.RuntimeConfiguredPath) && !AppPaths.UsingCustomRuntime;

            var missing = new List<string>();
            string[] required = { "llama-server.exe", "llama-server-impl.dll", "llama-common.dll", "llama.dll", "ggml.dll", "ggml-base.dll", "ggml-cuda.dll", "mtmd.dll", "libomp.dll", "cublas64_12.dll", "cublasLt64_12.dll", "cudart64_12.dll" };
            if (AppPaths.UsingCustomRuntime)
            {
                // 自定义官方构建的 DLL 组成与内置版可能不同，只要求 llama-server.exe 存在，其余以 --version 能否输出为准
                if (!File.Exists(AppPaths.ServerExe)) missing.Add("llama-server.exe");
            }
            else if (File.Exists(AppPaths.BundledServerExe))
            {
                foreach (string f in required)
                {
                    try { if (!File.Exists(Path.Combine(AppPaths.RuntimeBin, f))) missing.Add(f); } catch { missing.Add(f); }
                }
            }
            else
            {
                // 轻量版未内置 runtime/bin：只提示缺少 llama-server.exe，不逐项列出 12 个内置 DLL
                missing.Add("llama-server.exe");
            }
            runtime["missingFiles"] = missing;

            // 参数兼容性：检查当前运行时是否接受客户端会用到的主要参数
            var unsupported = new List<string>();
            string helpOut = await RunAsync(AppPaths.ServerExe, "--help", 10000);
            runtime["helpChecked"] = !string.IsNullOrEmpty(helpOut);
            if (!string.IsNullOrEmpty(helpOut))
            {
                string[] flagChecks = { "-fa", "--jinja", "--fit", "--reasoning-budget", "--no-cache-prompt", "--path", "--mmproj", "--api-key", "--parallel", "-ctk", "-ctv", "--no-kv-offload", "-lm" };
                foreach (string f in flagChecks)
                    if (helpOut.IndexOf(f, StringComparison.Ordinal) < 0) unsupported.Add(f);
            }
            runtime["unsupportedFlags"] = unsupported;

            // ---------- 设备 ----------
            var devices = new List<Dictionary<string, object>>();
            string devOut = await RunAsync(AppPaths.ServerExe, "--list-devices", 10000);
            if (!string.IsNullOrEmpty(devOut))
            {
                foreach (var rawLine in devOut.Replace("\r\n", "\n").Split('\n'))
                {
                    string line = rawLine.Trim();
                    var md = Regex.Match(line, @"^([A-Za-z0-9_]+):\s+(.+?)\s+\((\d+)\s*MiB,\s*(\d+)\s*MiB free\)");
                    if (md.Success)
                    {
                        var d = new Dictionary<string, object>();
                        d["id"] = md.Groups[1].Value;
                        d["name"] = md.Groups[2].Value;
                        d["totalMB"] = int.Parse(md.Groups[3].Value);
                        d["freeMB"] = int.Parse(md.Groups[4].Value);
                        d["isCuda"] = md.Groups[1].Value.StartsWith("CUDA", StringComparison.OrdinalIgnoreCase);
                        devices.Add(d);
                    }
                }
            }
            env["devices"] = devices;
            bool cudaDevice = false;
            foreach (var d in devices) if ((bool)d["isCuda"]) cudaDevice = true;

            // ---------- GPU / 驱动 ----------
            var gpus = new List<Dictionary<string, object>>();
            string smi = await RunAsync("nvidia-smi.exe", "--query-gpu=name,driver_version,memory.total,memory.free --format=csv,noheader,nounits", 6000);
            if (!string.IsNullOrEmpty(smi))
            {
                foreach (var rawLine in smi.Replace("\r\n", "\n").Split('\n'))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0) continue;
                    var parts = line.Split(',');
                    if (parts.Length < 4) continue;
                    var g = new Dictionary<string, object>();
                    g["name"] = parts[0].Trim();
                    g["driver"] = parts[1].Trim();
                    int total, free;
                    int.TryParse(parts[2].Trim(), out total);
                    int.TryParse(parts[3].Trim(), out free);
                    g["totalMB"] = total;
                    g["freeMB"] = free;
                    gpus.Add(g);
                }
            }
            env["gpus"] = gpus;
            env["hasNvidiaDriver"] = AppPaths.HasNvidiaDriver();
            env["cudaDevice"] = cudaDevice;

            // ---------- 系统 ----------
            var sys = new Dictionary<string, object>();
            try
            {
                string product = RegStr(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "");
                sys["cpu"] = product.Trim();
            }
            catch { sys["cpu"] = "未知"; }
            sys["logicalCpu"] = Environment.ProcessorCount;
            sys["ramTotalGB"] = Math.Round(TotalRamBytes() / 1024.0 / 1024.0 / 1024.0, 1);
            sys["ramAvailGB"] = Math.Round(AvailRamBytes() / 1024.0 / 1024.0 / 1024.0, 1);
            string osName = "Windows";
            string osVer = "";
            try
            {
                string pn = RegStr(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName", "Windows");
                string dv = RegStr(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "");
                string cb = RegStr(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "");
                string ubr = RegStr(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", "");
                osName = pn;
                osVer = (dv.Length > 0 ? dv + " " : "") + (cb.Length > 0 ? "Build " + cb + (ubr.Length > 0 ? "." + ubr : "") : "");
            }
            catch { }
            sys["os"] = osName;
            sys["osVersion"] = osVer.Trim();
            sys["dotnet"] = DotnetVersion();
            sys["arch"] = Environment.Is64BitOperatingSystem ? "x64" : "x86";
            env["system"] = sys;

            // ---------- WebView2 ----------
            string wv = "";
            try { wv = Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch { }
            env["webview2"] = wv;
            env["webview2Ok"] = !string.IsNullOrEmpty(wv);

            // ---------- UI ----------
            var ui = new Dictionary<string, object>();
            string uiVerRaw = "";
            try
            {
                string vf = Path.Combine(AppPaths.RuntimeUi, "_app", "version.json");
                if (File.Exists(vf)) uiVerRaw = File.ReadAllText(vf, Encoding.UTF8);
            }
            catch { }
            string uiVer = "", uiBuildDate = "";
            var mv = Regex.Match(uiVerRaw, "\"version\"\\s*:\\s*\"(\\d+)\"");
            if (mv.Success)
            {
                uiVer = mv.Groups[1].Value;
                long ms;
                if (long.TryParse(uiVer, out ms))
                {
                    try { uiBuildDate = DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString("yyyy-MM-dd HH:mm"); } catch { }
                }
            }
            int uiFiles = 0;
            try { uiFiles = Directory.GetFiles(AppPaths.RuntimeUi, "*", SearchOption.AllDirectories).Length; } catch { }
            ui["exists"] = File.Exists(Path.Combine(AppPaths.RuntimeUi, "index.html"));
            ui["version"] = uiVer;
            ui["buildDate"] = uiBuildDate;
            ui["fileCount"] = uiFiles;
            env["ui"] = ui;

            // ---------- 目录 ----------
            var dirs = new Dictionary<string, object>();
            dirs["appDir"] = AppPaths.AppDir;
            dirs["runtimeBin"] = AppPaths.RuntimeBin;
            dirs["runtimeUi"] = AppPaths.RuntimeUi;
            dirs["runtimeSource"] = AppPaths.UsingCustomRuntime ? "custom" : "bundled";
            dirs["runtimeConfigured"] = AppPaths.RuntimeConfiguredPath;
            dirs["bundledRuntimeBin"] = AppPaths.BundledRuntimeBin;
            dirs["modelsDir"] = AppPaths.ModelsDir;
            dirs["dataDir"] = AppPaths.DataDir;
            dirs["logsDir"] = AppPaths.LogsDir;
            dirs["configFile"] = AppPaths.ConfigPath;
            env["dirs"] = dirs;

            var modelDirs = new List<Dictionary<string, object>>();
            foreach (string raw in cfg.ModelDirs)
            {
                string resolved = AppPaths.Resolve(raw);
                var md2 = new Dictionary<string, object>();
                md2["configured"] = raw;
                md2["path"] = resolved;
                md2["exists"] = !string.IsNullOrEmpty(resolved) && Directory.Exists(resolved);
                modelDirs.Add(md2);
            }
            env["modelDirs"] = modelDirs;

            var disks = new List<Dictionary<string, object>>();
            var seenDrive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rootCandidate in new[] { AppPaths.AppDir, AppPaths.ModelsDir })
            {
                try
                {
                    string root = Path.GetPathRoot(rootCandidate);
                    if (string.IsNullOrEmpty(root) || !seenDrive.Add(root)) continue;
                    var di = new DriveInfo(root);
                    if (!di.IsReady) continue;
                    var dd = new Dictionary<string, object>();
                    dd["name"] = di.Name.TrimEnd('\\');
                    dd["freeGB"] = Math.Round(di.AvailableFreeSpace / 1024.0 / 1024.0 / 1024.0, 1);
                    dd["totalGB"] = Math.Round(di.TotalSize / 1024.0 / 1024.0 / 1024.0, 1);
                    disks.Add(dd);
                }
                catch { }
            }
            env["disks"] = disks;

            // ---------- 健康检查 ----------
            var checks = new List<Dictionary<string, object>>();
            bool rtOk = runtime["ok"] is bool && (bool)runtime["ok"];
            bool usingCustom = AppPaths.UsingCustomRuntime;
            bool invalidCustom = runtime["customInvalid"] is bool && (bool)runtime["customInvalid"];
            bool bundledExists = File.Exists(AppPaths.BundledServerExe);
            string rtDetailZh, rtDetailEn;
            if (rtOk)
            {
                string desc = build.Length > 0 ? build + " · " + commit : "已找到 llama-server";
                rtDetailZh = desc + (usingCustom ? " · 自定义运行时" : " · 内置运行时");
                rtDetailEn = desc + (usingCustom ? " · custom runtime" : " · bundled runtime");
            }
            else if (invalidCustom)
            {
                rtDetailZh = "自定义运行时路径无效：" + AppPaths.RuntimeConfiguredPath + (bundledExists ? "（已回退到内置运行时）" : "");
                rtDetailEn = "Configured custom runtime path is invalid: " + AppPaths.RuntimeConfiguredPath + (bundledExists ? " (fell back to the bundled runtime)" : "");
            }
            else if (!bundledExists)
            {
                rtDetailZh = "未找到 llama-server.exe：请在「设置 → 服务与网络 → 运行时目录」指定，或使用完整版安装包";
                rtDetailEn = "llama-server.exe not found: set a runtime folder in Settings → Server & Network, or use the full installer";
            }
            else
            {
                rtDetailZh = "未找到可用的 llama-server.exe，请检查 runtime\\bin 是否完整";
                rtDetailEn = "No usable llama-server.exe found; check runtime\\bin";
            }
            AddCheck(checks, rtOk ? "ok" : "error", "llama.cpp 运行时", "llama.cpp runtime", rtDetailZh, rtDetailEn);

            if (invalidCustom)
            {
                AddCheck(checks, "warn", "自定义运行时路径", "Custom runtime folder",
                    "配置的路径无效：" + AppPaths.RuntimeConfiguredPath + (bundledExists ? "，当前使用内置运行时" : ""),
                    "Invalid configured path: " + AppPaths.RuntimeConfiguredPath + (bundledExists ? "; currently using the bundled runtime" : ""));
            }
            if (missing.Count > 0)
                AddCheck(checks, "error", "运行时关键文件", "Runtime key files", "缺少：" + string.Join("、", missing), "Missing: " + string.Join(", ", missing));
            else if (usingCustom)
                AddCheck(checks, "ok", "运行时关键文件", "Runtime key files", "自定义运行时已找到 llama-server.exe", "llama-server.exe found in the custom runtime folder");
            else
                AddCheck(checks, "ok", "运行时关键文件", "Runtime key files", "核心 DLL 齐全（" + required.Length + " 项）", "Core DLLs present (" + required.Length + ")");

            var unsupportedFlags = runtime["unsupportedFlags"] as List<string>;
            if (runtime["helpChecked"] is bool && (bool)runtime["helpChecked"])
            {
                if (unsupportedFlags != null && unsupportedFlags.Count > 0)
                    AddCheck(checks, "warn", "运行时兼容性", "Runtime compatibility",
                        "当前版本不支持这些启动参数：" + string.Join("、", unsupportedFlags) + "；相关设置可能不生效，建议使用 llama.cpp b13171 或更新版本",
                        "This build does not accept these flags: " + string.Join(", ", unsupportedFlags) + "; related settings may not take effect. llama.cpp b13171 or newer is recommended");
                else
                    AddCheck(checks, "ok", "运行时兼容性", "Runtime compatibility",
                        "支持客户端使用的启动参数（-fa / --jinja / --fit / --reasoning-budget 等）",
                        "Supports the flags used by the client (-fa / --jinja / --fit / --reasoning-budget, etc.)");
            }
            else if (rtOk)
            {
                AddCheck(checks, "warn", "运行时兼容性", "Runtime compatibility",
                    "无法读取 --help 输出，未能验证参数兼容性",
                    "Could not read --help output; flag compatibility was not verified");
            }

            if ((bool)env["webview2Ok"]) AddCheck(checks, "ok", "WebView2 运行时", "WebView2 Runtime", wv, wv);
            else AddCheck(checks, "warn", "WebView2 运行时", "WebView2 Runtime", "未检测到，界面将无法内嵌（可用系统浏览器打开，或安装 WebView2 Evergreen Runtime）", "Not found; embedding is unavailable (open in system browser or install WebView2 Evergreen Runtime)");

            if ((bool)ui["exists"])
                AddCheck(checks, "ok", "定制 UI 文件", "Custom UI files",
                    (uiBuildDate.Length > 0 ? "构建于 " + uiBuildDate + "，" : "") + "共 " + uiFiles + " 个文件",
                    (uiBuildDate.Length > 0 ? "built " + uiBuildDate + ", " : "") + uiFiles + " files");
            else AddCheck(checks, "error", "定制 UI 文件", "Custom UI files", "runtime\\ui\\index.html 缺失，请从原始压缩包恢复", "runtime\\ui\\index.html is missing; restore it from the original archive");

            if (cudaDevice)
                AddCheck(checks, "ok", "GPU 加速", "GPU acceleration", "CUDA 设备可用（" + devices.Count + " 个）", "CUDA device available (" + devices.Count + ")");
            else if ((bool)env["hasNvidiaDriver"])
                AddCheck(checks, "warn", "GPU 加速", "GPU acceleration", "检测到 NVIDIA 驱动，但运行时未列出 CUDA 设备；将使用 CPU 模式", "NVIDIA driver found but the runtime lists no CUDA device; CPU mode will be used");
            else
                AddCheck(checks, "warn", "GPU 加速", "GPU acceleration", "未检测到 NVIDIA 显卡/驱动，将以 CPU 模式运行", "No NVIDIA GPU/driver detected; CPU mode will be used");

            if (gpus.Count > 0)
                AddCheck(checks, "ok", "NVIDIA 驱动", "NVIDIA driver", gpus[0]["name"] + " · 驱动 " + gpus[0]["driver"] + " · " + gpus[0]["totalMB"] + " MiB", gpus[0]["name"] + " · driver " + gpus[0]["driver"] + " · " + gpus[0]["totalMB"] + " MiB");
            else if ((bool)env["hasNvidiaDriver"])
                AddCheck(checks, "warn", "NVIDIA 驱动", "NVIDIA driver", "存在 nvcuda.dll，但无法通过 nvidia-smi 读取驱动版本", "nvcuda.dll found, but nvidia-smi could not read the driver version");
            else
                AddCheck(checks, "warn", "NVIDIA 驱动", "NVIDIA driver", "未安装 NVIDIA 驱动（或非 NVIDIA 显卡）", "No NVIDIA driver installed (or non-NVIDIA GPU)");

            int existingDirs = 0, missingDirs = 0;
            foreach (var d in modelDirs) { if ((bool)d["exists"]) existingDirs++; else missingDirs++; }
            if (existingDirs > 0)
                AddCheck(checks, "ok", "模型目录", "Model folders",
                    existingDirs + " 个可用目录" + (missingDirs > 0 ? "，" + missingDirs + " 个路径不存在（已忽略）" : ""),
                    existingDirs + " available folder(s)" + (missingDirs > 0 ? ", " + missingDirs + " path(s) not found (ignored)" : ""));
            else AddCheck(checks, "warn", "模型目录", "Model folders", "没有可用的模型目录，请添加包含 .gguf 的文件夹", "No usable model folder; add one containing .gguf files");

            bool diskLow = false;
            foreach (var d in disks) if ((double)d["freeGB"] < 2.0) diskLow = true;
            if (disks.Count > 0)
                AddCheck(checks, diskLow ? "warn" : "ok", "磁盘空间", "Disk space",
                    string.Join("，", disks.ConvertAll(d => d["name"] + ": 剩余 " + d["freeGB"] + " GB")),
                    string.Join(", ", disks.ConvertAll(d => d["name"] + ": " + d["freeGB"] + " GB free")));

            AddCheck(checks, "ok", "系统", "System",
                (osName + " " + osVer).Trim() + " · .NET " + sys["dotnet"] + " · " + sys["ramTotalGB"] + " GB 内存",
                (osName + " " + osVer).Trim() + " · .NET " + sys["dotnet"] + " · " + sys["ramTotalGB"] + " GB RAM");

            env["checks"] = checks;
            return env;
        }

        private static void AddCheck(List<Dictionary<string, object>> list, string level, string titleZh, string titleEn, string detailZh, string detailEn)
        {
            var c = new Dictionary<string, object>();
            c["level"] = level;
            c["title"] = titleZh;
            c["titleEn"] = titleEn;
            c["detail"] = detailZh;
            c["detailEn"] = detailEn;
            list.Add(c);
        }

        private static string FirstLines(string text, int n)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n');
            var list = new List<string>();
            foreach (var l in lines)
            {
                if (l.Trim().Length == 0) continue;
                list.Add(l.Trim());
                if (list.Count >= n) break;
            }
            return string.Join("\n", list);
        }

        public static string RegStr(string subKey, string name, string def)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(subKey))
                {
                    if (k == null) return def;
                    object v = k.GetValue(name);
                    return v == null ? def : Convert.ToString(v);
                }
            }
            catch { return def; }
        }

        private static string DotnetVersion()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    if (k == null) return "未知";
                    object relObj = k.GetValue("Release");
                    object verObj = k.GetValue("Version");
                    int rel = relObj == null ? 0 : Convert.ToInt32(relObj);
                    string ver = verObj == null ? "" : Convert.ToString(verObj);
                    string label = rel >= 533320 ? "4.8.1" : (rel >= 528040 ? "4.8" : (rel >= 461808 ? "4.7.2" : ""));
                    if (label.Length > 0) return label + (rel > 0 ? " (Release " + rel + ")" : "");
                    return (ver.Length > 0 ? ver : "未知") + (rel > 0 ? " (Release " + rel + ")" : "");
                }
            }
            catch { return "未知"; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        private static ulong TotalRamBytes()
        {
            try { var s = new MEMORYSTATUSEX(); s.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); GlobalMemoryStatusEx(s); return s.ullTotalPhys; } catch { return 0; }
        }

        private static ulong AvailRamBytes()
        {
            try { var s = new MEMORYSTATUSEX(); s.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); GlobalMemoryStatusEx(s); return s.ullAvailPhys; } catch { return 0; }
        }

        public static Task<string> RunAsync(string exe, string args, int timeoutMs)
        {
            return Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo();
                    if (exe.IndexOf('\\') < 0 && exe.IndexOf('/') < 0)
                        psi.FileName = exe;
                    else
                        psi.FileName = exe;
                    psi.Arguments = args;
                    if (exe.EndsWith("llama-server.exe", StringComparison.OrdinalIgnoreCase))
                        psi.WorkingDirectory = AppPaths.RuntimeBin;
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.StandardOutputEncoding = Encoding.UTF8;
                    psi.StandardErrorEncoding = Encoding.UTF8;
                    var p = new Process { StartInfo = psi };
                    var sb = new StringBuilder();
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    if (!p.Start()) return "";
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return "";
                    }
                    p.WaitForExit();
                    lock (sb) return sb.ToString();
                }
                catch { return ""; }
            });
        }

        /// <summary>生成可复制的纯文本诊断报告。</summary>
        public static string BuildDiagnosticReport(AppConfig cfg, Dictionary<string, object> env, string serverTail)
        {
            var sb = new StringBuilder();
            sb.AppendLine("===== Llama 桌面客户端 诊断信息 =====");
            sb.AppendLine("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("客户端版本: v" + ClientVersion);
            sb.AppendLine();
            sb.AppendLine("---- 环境 ----");
            sb.AppendLine("目录: " + AppPaths.AppDir);
            if (env != null)
            {
                sb.AppendLine("WebView2: " + Str(env, "webview2"));
                object sysObj;
                if (env.TryGetValue("system", out sysObj))
                {
                    var sys = sysObj as Dictionary<string, object>;
                    if (sys != null)
                    {
                        sb.AppendLine("系统: " + Val(sys, "os") + " " + Val(sys, "osVersion") + " (" + Val(sys, "arch") + ")");
                        sb.AppendLine("CPU: " + Val(sys, "cpu") + " x" + Val(sys, "logicalCpu"));
                        sb.AppendLine("内存: " + Val(sys, "ramTotalGB") + " GB (可用 " + Val(sys, "ramAvailGB") + " GB)");
                        sb.AppendLine(".NET: " + Val(sys, "dotnet"));
                    }
                }
                object devObj;
                if (env.TryGetValue("devices", out devObj))
                {
                    var devs = devObj as List<Dictionary<string, object>>;
                    if (devs != null)
                        foreach (var d in devs)
                            sb.AppendLine("设备: " + Val(d, "id") + " " + Val(d, "name") + " (" + Val(d, "totalMB") + " MiB, 可用 " + Val(d, "freeMB") + " MiB)");
                }
                object gpuObj;
                if (env.TryGetValue("gpus", out gpuObj))
                {
                    var gpus = gpuObj as List<Dictionary<string, object>>;
                    if (gpus != null)
                        foreach (var g in gpus)
                            sb.AppendLine("GPU: " + Val(g, "name") + " 驱动 " + Val(g, "driver") + " 显存 " + Val(g, "totalMB") + " MiB");
                }
                object rtObj;
                if (env.TryGetValue("runtime", out rtObj))
                {
                    var rt = rtObj as Dictionary<string, object>;
                    if (rt != null)
                        sb.AppendLine("运行时: " + Val(rt, "build") + " " + Val(rt, "commit") + " · " + Val(rt, "compiler") +
                            " · " + Val(rt, "path") + (rt.ContainsKey("usingCustom") && (bool)rt["usingCustom"] ? " [自定义]" : " [内置]") +
                            " · 缺失文件: " + string.Join(",", ((List<string>)rt["missingFiles"]).ToArray()));
                }
                object uiObj;
                if (env.TryGetValue("ui", out uiObj))
                {
                    var ui = uiObj as Dictionary<string, object>;
                    if (ui != null) sb.AppendLine("UI: 构建于 " + Val(ui, "buildDate") + " (" + Val(ui, "version") + "), 文件 " + Val(ui, "fileCount"));
                }
                object chkObj;
                if (env.TryGetValue("checks", out chkObj))
                {
                    var checks = chkObj as List<Dictionary<string, object>>;
                    if (checks != null)
                    {
                        sb.AppendLine();
                        sb.AppendLine("---- 自检 ----");
                        foreach (var c in checks)
                            sb.AppendLine("[" + Val(c, "level") + "] " + Val(c, "title") + ": " + Val(c, "detail"));
                    }
                }
            }
            sb.AppendLine();
            sb.AppendLine("---- 配置 ----");
            try { sb.AppendLine(AppConfigJson.Serialize(cfg)); } catch { }
            sb.AppendLine();
            sb.AppendLine("---- 模型服务日志（末尾）----");
            sb.AppendLine(string.IsNullOrEmpty(serverTail) ? "(无)" : serverTail);
            return sb.ToString();
        }

        private static string Str(Dictionary<string, object> d, string k)
        {
            object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : "";
        }
        private static string Val(Dictionary<string, object> d, string k)
        {
            object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : "";
        }
    }
}
