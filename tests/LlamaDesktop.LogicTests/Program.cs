using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using LlamaDesktop;

namespace LlamaDesktop.Tests
{
    /// <summary>无第三方依赖的核心逻辑测试（net48 控制台），由 CI 运行：dotnet run --project tests/LlamaDesktop.LogicTests -c Release</summary>
    internal static class Program
    {
        private static int _pass;
        private static int _fail;

        private static void Check(bool ok, string name, string detail = "")
        {
            if (ok)
            {
                _pass++;
                Console.WriteLine("PASS  " + name);
            }
            else
            {
                _fail++;
                Console.WriteLine("FAIL  " + name + (detail.Length > 0 ? " :: " + detail : ""));
            }
        }

        private static void CheckThrows<T>(Action action, string name) where T : Exception
        {
            try
            {
                action();
                Check(false, name, "expected " + typeof(T).Name + " but no exception thrown");
            }
            catch (T)
            {
                Check(true, name);
            }
            catch (Exception ex)
            {
                Check(false, name, "unexpected " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static string TempDir(string tag)
        {
            string d = Path.Combine(Path.GetTempPath(), "llama_tests_" + tag + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Touch(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, "x");
        }

        private static int Main()
        {
            TestConfig();
            TestRuntimePathResolution();
            TestBuildArguments();
            TestPorts();
            TestDownloader();
            Console.WriteLine();
            Console.WriteLine("Result: {0} passed, {1} failed", _pass, _fail);
            return _fail == 0 ? 0 : 1;
        }

        // ---------------- AppConfig ----------------

        private static void TestConfig()
        {
            var c = new AppConfig();
            Check(c.Port == 8080 && c.CtxSize == 16384 && c.GpuLayers == 99, "默认配置：端口/上下文/GPU层数");
            Check(c.RuntimeDir == "", "默认配置：runtimeDir 为空");
            Check(c.Language == "zh-CN" && c.UiFontSize == 14, "默认配置：语言与字号");
            Check(c.FlashAttn == "on" && c.Jinja && c.AutoMmproj && c.PromptCache, "默认配置：推理开关");

            // Normalize 修复空字段/越界值
            var bad = new AppConfig();
            bad.RuntimeDir = null;
            bad.FlashAttn = "weird";
            bad.Language = "fr";
            bad.UiFontSize = 99;
            bad.Port = 80;
            bad.Normalize();
            Check(bad.RuntimeDir == "" && bad.FlashAttn == "on" && bad.Language == "zh-CN" && bad.UiFontSize == 14 && bad.Port == 8080,
                "Normalize 修正非法与空字段");

            // Validate：可自愈的越界值会被 Normalize 修正；无法自愈的输入抛 ConfigException
            var fixedPort = new AppConfig(); fixedPort.Port = 80; fixedPort.Validate();
            Check(fixedPort.Port == 8080, "Validate 将越界端口回退为默认 8080");
            var longPath = new AppConfig(); longPath.RuntimeDir = new string('x', 600); longPath.Validate();
            Check(longPath.RuntimeDir.Length == 500, "Validate 截断过长 runtimeDir 为 500 字符");
            CheckThrows<ConfigException>(() => { var x = new AppConfig(); x.Temp = "abc"; x.Validate(); }, "Validate 拒绝非数字温度");
            CheckThrows<ConfigException>(() => { var x = new AppConfig(); x.TopP = "2.0"; x.Validate(); }, "Validate 拒绝越界 Top-P");

            var okCfg = new AppConfig();
            okCfg.RuntimeDir = @"D:\llama_cpp\win-x64\bin";
            okCfg.Validate();
            Check(true, "Validate 接受合法配置");

            // Clone 深拷贝
            var clone = okCfg.Clone();
            Check(clone.RuntimeDir == okCfg.RuntimeDir && !ReferenceEquals(clone.ModelDirs, okCfg.ModelDirs), "Clone 复制 RuntimeDir 与模型目录列表");

            // LaunchSettingsDiffer
            var a = new AppConfig(); var b = new AppConfig();
            Check(!AppConfig.LaunchSettingsDiffer(a, b), "LaunchSettingsDiffer：相同配置返回 false");
            b.RuntimeDir = @"D:\runtime";
            Check(AppConfig.LaunchSettingsDiffer(a, b), "LaunchSettingsDiffer：runtimeDir 改变返回 true");
            var c2 = new AppConfig(); c2.Language = "en"; c2.UiFontSize = 16;
            Check(!AppConfig.LaunchSettingsDiffer(new AppConfig(), c2), "LaunchSettingsDiffer：语言/字号变化不影响启动参数");

            // 旧配置缺字段兼容（Load）
            string dir = TempDir("cfg");
            try
            {
                string path = Path.Combine(dir, "config.json");
                File.WriteAllText(path, "{\"modelDirs\":[\"models\"],\"lastModel\":\"\",\"port\":9001}");
                var loaded = AppConfig.Load(path);
                Check(loaded.Port == 9001 && loaded.RuntimeDir == "" && loaded.CtxSize == 16384,
                    "Load 兼容缺少新字段的旧配置");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        // ---------------- AppPaths 运行时解析 ----------------

        private static void TestRuntimePathResolution()
        {
            string root = TempDir("rt");
            try
            {
                string binDir = Path.Combine(root, "bin");
                Touch(Path.Combine(binDir, "llama-server.exe"));
                string rootDir = Path.Combine(root, "root");
                Touch(Path.Combine(rootDir, "bin", "llama-server.exe"));
                string buildDir = Path.Combine(root, "src");
                Touch(Path.Combine(buildDir, "build", "bin", "Release", "llama-server.exe"));

                Check(AppPaths.FindRuntimeBin(binDir) != null &&
                      string.Equals(Path.GetFullPath(AppPaths.FindRuntimeBin(binDir)), Path.GetFullPath(binDir), StringComparison.OrdinalIgnoreCase),
                    "FindRuntimeBin：识别 bin 目录");
                Check(AppPaths.FindRuntimeBin(rootDir) != null &&
                      string.Equals(Path.GetFullPath(AppPaths.FindRuntimeBin(rootDir)), Path.GetFullPath(Path.Combine(rootDir, "bin")), StringComparison.OrdinalIgnoreCase),
                    "FindRuntimeBin：识别解压根目录下的 bin");
                Check(AppPaths.FindRuntimeBin(buildDir) != null &&
                      string.Equals(Path.GetFullPath(AppPaths.FindRuntimeBin(buildDir)), Path.GetFullPath(Path.Combine(buildDir, "build", "bin", "Release")), StringComparison.OrdinalIgnoreCase),
                    "FindRuntimeBin：识别 build\\bin\\Release");
                Check(AppPaths.FindRuntimeBin(Path.Combine(binDir, "llama-server.exe")) != null &&
                      string.Equals(Path.GetFullPath(AppPaths.FindRuntimeBin(Path.Combine(binDir, "llama-server.exe"))), Path.GetFullPath(binDir), StringComparison.OrdinalIgnoreCase),
                    "FindRuntimeBin：识别 llama-server.exe 文件路径");
                Check(AppPaths.FindRuntimeBin(Path.Combine(root, "no_such_dir")) == null, "FindRuntimeBin：无效路径返回 null");
                Check(AppPaths.FindRuntimeBin("") == null, "FindRuntimeBin：空路径返回 null");

                // ApplyRuntimeConfig
                AppPaths.ApplyRuntimeConfig(binDir);
                Check(AppPaths.UsingCustomRuntime && AppPaths.ServerExe.StartsWith(Path.GetFullPath(binDir), StringComparison.OrdinalIgnoreCase),
                    "ApplyRuntimeConfig：有效自定义路径生效");
                AppPaths.ApplyRuntimeConfig("");
                Check(!AppPaths.UsingCustomRuntime && AppPaths.RuntimeBin == AppPaths.BundledRuntimeBin && AppPaths.ServerExe == AppPaths.BundledServerExe,
                    "ApplyRuntimeConfig：留空回退内置运行时");
                AppPaths.ApplyRuntimeConfig(Path.Combine(root, "missing"));
                Check(!AppPaths.UsingCustomRuntime && AppPaths.RuntimeConfiguredPath.EndsWith("missing", StringComparison.OrdinalIgnoreCase) && AppPaths.ServerExe == AppPaths.BundledServerExe,
                    "ApplyRuntimeConfig：无效路径回退内置并保留配置值");
            }
            finally
            {
                AppPaths.ApplyRuntimeConfig("");
                try { Directory.Delete(root, true); } catch { }
            }
        }

        // ---------------- BuildArguments ----------------

        private static void TestBuildArguments()
        {
            var model = new ModelInfo { Name = "demo", Path = @"C:\models\demo-Q4_K_M.gguf" };
            var cfg = new AppConfig();
            cfg.ApiKey = "secret-key-123";
            string args = ServerManager.BuildArguments(model, cfg, 8085);

            Check(args.Contains("-m \"C:\\models\\demo-Q4_K_M.gguf\""), "BuildArguments：包含 -m 模型路径");
            Check(args.Contains("--host 127.0.0.1") && args.Contains("--port 8085"), "BuildArguments：默认仅监听 127.0.0.1 与指定端口");
            Check(args.Contains("-ngl 99") && args.Contains("-c 16384") && args.Contains("--parallel 1") && args.Contains("-fa on"),
                "BuildArguments：模型/上下文/并行/FlashAttention 参数");
            Check(!args.Contains("--api-key") && !args.Contains("secret-key-123"), "BuildArguments：API Key 不写入命令行参数");
            Check(args.Contains("-b 2048") && args.Contains("-ub 512") && args.Contains("-ctk f16") && args.Contains("-ctv f16"),
                "BuildArguments：批大小与 KV 缓存类型");

            var cfg2 = new AppConfig();
            cfg2.AllowLan = true;
            cfg2.Jinja = false;
            cfg2.Fit = false;
            cfg2.KvOffload = false;
            cfg2.FlashAttn = "auto";
            cfg2.Temp = "0.7";
            cfg2.Seed = "42";
            cfg2.ExtraArgs = "--no-warmup";
            string args2 = ServerManager.BuildArguments(model, cfg2, 9000);
            Check(args2.Contains("--host 0.0.0.0"), "BuildArguments：局域网模式监听 0.0.0.0");
            Check(args2.Contains("--no-jinja") && args2.Contains("--fit off") && args2.Contains("--no-kv-offload"),
                "BuildArguments：关闭开关生成对应 no-* 参数");
            Check(args2.Contains("-fa auto") && args2.Contains("--temp 0.7") && args2.Contains("-s 42") && args2.EndsWith("--no-warmup"),
                "BuildArguments：采样参数与额外参数追加");
        }

        // ---------------- 端口分配 ----------------

        private static void TestPorts()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int busy = ((IPEndPoint)probe.LocalEndpoint).Port;
            try
            {
                int got = ServerManager.FindFreePort(busy);
                Check(got != busy, "FindFreePort：优先端口被占用时顺延");
                bool free = true;
                try
                {
                    var chk = new TcpListener(IPAddress.Loopback, got);
                    chk.ExclusiveAddressUse = true;
                    chk.Start();
                    chk.Stop();
                }
                catch { free = false; }
                Check(free && got >= 1024 && got <= 65000, "FindFreePort：返回的端口实际可用");
            }
            finally
            {
                probe.Stop();
            }
        }

        // ---------------- 模型下载器 ----------------

        private static void TestDownloader()
        {
            Check(ModelDownloader.NormalizeSource("hf-mirror") == "hf-mirror" && ModelDownloader.NormalizeSource("weird") == "modelscope",
                "下载器：来源归一化");

            Check(ModelDownloader.NormalizeRepo("modelscope", "Qwen/Qwen3-8B-GGUF") == "Qwen/Qwen3-8B-GGUF", "下载器：owner/name 原样通过");
            Check(ModelDownloader.NormalizeRepo("modelscope", "https://www.modelscope.cn/models/Qwen/Qwen3-8B-GGUF") == "Qwen/Qwen3-8B-GGUF",
                "下载器：ModelScope 页面链接归一化");
            Check(ModelDownloader.NormalizeRepo("hf-mirror", "https://hf-mirror.com/Qwen/Qwen3-8B-GGUF/tree/main") == "Qwen/Qwen3-8B-GGUF",
                "下载器：hf-mirror 链接归一化");
            CheckThrows<CommandException>(() => ModelDownloader.NormalizeRepo("modelscope", "not a repo"), "下载器：拒绝非法模型 ID");
            CheckThrows<CommandException>(() => ModelDownloader.NormalizeRepo("modelscope", "   "), "下载器：拒绝空输入");

            string msList = ModelDownloader.BuildListUrl("modelscope", "Qwen/Qwen3-8B-GGUF");
            Check(msList.Contains("www.modelscope.cn/api/v1/models/Qwen/Qwen3-8B-GGUF/repo/files"), "下载器：ModelScope 文件列表地址");
            string hfList = ModelDownloader.BuildListUrl("hf-mirror", "Qwen/Qwen3-8B-GGUF");
            Check(hfList.Contains("hf-mirror.com/api/models/Qwen/Qwen3-8B-GGUF?blobs=true"), "下载器：hf-mirror 文件列表地址");

            string msUrl = ModelDownloader.BuildResolveUrl("modelscope", "Qwen/Qwen3-8B-GGUF", "Qwen3-8B-Q4_K_M.gguf");
            Check(msUrl == "https://www.modelscope.cn/models/Qwen/Qwen3-8B-GGUF/resolve/master/Qwen3-8B-Q4_K_M.gguf", "下载器：ModelScope 下载地址");
            string hfUrl = ModelDownloader.BuildResolveUrl("hf-mirror", "Qwen/Qwen3-8B-GGUF", "Qwen3-8B-Q4_K_M.gguf");
            Check(hfUrl == "https://hf-mirror.com/Qwen/Qwen3-8B-GGUF/resolve/main/Qwen3-8B-Q4_K_M.gguf", "下载器：hf-mirror 下载地址");
            string sub = ModelDownloader.BuildResolveUrl("modelscope", "org/repo", "sub dir/model v2.gguf");
            Check(sub.EndsWith("/resolve/master/sub%20dir/model%20v2.gguf"), "下载器：路径分段 URL 编码");
            CheckThrows<CommandException>(() => ModelDownloader.BuildResolveUrl("modelscope", "org/repo", "../secret.gguf"), "下载器：拒绝路径穿越");

            string su = ModelDownloader.BuildSearchUrl("Qwen3 8B");
            Check(su.Contains("hf-mirror.com/api/models?search=Qwen3%208B") && su.Contains("filter=gguf"), "下载器：hf-mirror 搜索地址");
            CheckThrows<CommandException>(() => ModelDownloader.BuildSearchUrl("  "), "下载器：拒绝空搜索词");

            Check(ModelDownloader.FormatBytes(0) == "0 B" && ModelDownloader.FormatBytes(1024) == "1 KB" && ModelDownloader.FormatBytes(5027783488).EndsWith("GB"),
                "下载器：字节大小格式化");
        }
    }
}
