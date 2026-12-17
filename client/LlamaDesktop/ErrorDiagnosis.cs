using System;
using System.Collections.Generic;
using System.IO;

namespace LlamaDesktop
{
    /// <summary>面向用户的错误报告：一句可读结论 + 修复建议 + 原始日志（中英双语）。</summary>
    public class ErrorReport
    {
        public string Title = "模型服务启动失败";
        public string Summary = "";
        public List<string> Suggestions = new List<string>();
        public string TitleEn = "Model server failed to start";
        public string SummaryEn = "";
        public List<string> SuggestionsEn = new List<string>();
        public string LogTail = "";
        public int ExitCode;
        public bool CanRetryCpu;
        public string Kind = "generic";

        public string LTitle { get { return L.IsEn && !string.IsNullOrEmpty(TitleEn) ? TitleEn : Title; } }
        public string LSummary { get { return L.IsEn && !string.IsNullOrEmpty(SummaryEn) ? SummaryEn : Summary; } }
        public List<string> LSuggestions
        {
            get { return L.IsEn && SuggestionsEn.Count > 0 ? SuggestionsEn : Suggestions; }
        }
    }

    public static class ErrorAnalyzer
    {
        private static void Set(ErrorReport r, string title, string summary, string titleEn, string summaryEn)
        {
            r.Title = title; r.Summary = summary; r.TitleEn = titleEn; r.SummaryEn = summaryEn;
        }

        private static void Sug(ErrorReport r, string zh, string en)
        {
            r.Suggestions.Add(zh);
            r.SuggestionsEn.Add(en);
        }

        public static ErrorReport Analyze(int exitCode, string logTail, string modelPath, AppConfig cfg)
        {
            string log = logTail ?? "";
            string lower = log.ToLowerInvariant();
            var r = new ErrorReport { ExitCode = exitCode, LogTail = log };
            bool gpuEnabled = cfg != null && cfg.GpuLayers > 0;

            if (exitCode == -1073741515 || exitCode == unchecked((int)0xC0000135) || Has(lower, "was not found", "procedure entry point", "cannot find"))
            {
                r.Kind = "dll";
                Set(r, "缺少运行库或依赖文件", "模型服务依赖的 DLL 或系统运行库缺失，进程无法启动。",
                    "Missing runtime or dependency files", "A DLL or system runtime library required by llama-server is missing, so the process cannot start.");
                Sug(r, "确认 runtime\\bin 目录完整（重点看 ggml-cuda.dll、cublas64_12.dll、cublasLt64_12.dll、llama.dll 是否存在）",
                    "Make sure runtime\\bin is complete (check ggml-cuda.dll, cublas64_12.dll, cublasLt64_12.dll and llama.dll)");
                Sug(r, "检查杀毒软件是否隔离了 runtime\\bin 中的文件，如有请恢复并加入信任",
                    "Check whether your antivirus quarantined files in runtime\\bin; restore them and add an exclusion");
                Sug(r, "从原始压缩包重新解压 runtime 目录", "Re-extract the runtime folder from the original archive");
                return r;
            }

            if (Has(lower, "out of memory", "cudamalloc", "cudahostalloc", "fail to allocate", "failed to allocate", "insufficient memory",
                "cudaerrormemoryallocation", "unable to allocate", "alloc_buffer", "failed to fit", "ggml_backend_alloc", "not enough memory"))
            {
                r.Kind = "oom";
                Set(r, "显存或内存不足", "加载模型或分配 KV 缓存时空间不够，服务无法启动。",
                    "Out of VRAM or system memory", "There was not enough memory to load the model or allocate the KV cache.");
                Sug(r, "把「GPU 层数」调小（例如从 99 改成中间值），或直接设为 0 使用 CPU 模式",
                    "Lower \"GPU layers\" (e.g. from 99 to a smaller value) or set it to 0 to run on CPU");
                Sug(r, "把「上下文长度」调小（例如 16384 → 8192 或 4096）", "Reduce the context size (e.g. 16384 → 8192 or 4096)");
                Sug(r, "关闭其它占用显存的程序（游戏、浏览器硬件加速、其它推理服务）", "Close other programs using VRAM (games, browser hardware acceleration, other inference servers)");
                Sug(r, "可把「KV 缓存类型 K/V」改为 q8_0 以节省约一半 KV 显存", "Set KV cache type K/V to q8_0 to save about half of the KV cache memory");
                r.CanRetryCpu = gpuEnabled;
                return r;
            }

            if (Has(lower, "no cuda-capable device", "failed to initialize cuda", "cuda driver", "nvcuda.dll", "cuda error", "cuda_init",
                "an illegal memory access", "device-side assert", "unsupported device", "no devices found", "ggml_cuda_init"))
            {
                r.Kind = "cuda";
                Set(r, "CUDA / 显卡初始化失败", "显卡驱动或 CUDA 运行环境异常，无法把模型放到显卡上运行。",
                    "CUDA / GPU initialization failed", "The GPU driver or CUDA runtime is not working, so the model cannot be offloaded to the GPU.");
                Sug(r, "更新 NVIDIA 显卡驱动到较新版本（本客户端自带 CUDA 12 运行库，无需安装 CUDA Toolkit）",
                    "Update your NVIDIA driver (the client bundles CUDA 12 runtime; no CUDA Toolkit is needed)");
                Sug(r, "把「GPU 层数」改为 0，改用 CPU 模式启动", "Set \"GPU layers\" to 0 and start in CPU mode");
                Sug(r, "关闭其它占用显卡的程序后重试", "Close other programs using the GPU and retry");
                r.CanRetryCpu = gpuEnabled;
                return r;
            }

            if (Has(lower, "failed to load model", "error loading model", "unknown model architecture", "invalid magic", "invalid gguf",
                "failed to open gguf", "failed to load model from", "not a gguf", "gguf_init", "bad magic", "tensor data is corrupted"))
            {
                r.Kind = "model";
                Set(r, "模型文件无法加载", "GGUF 模型文件损坏、不完整，或当前运行时版本不支持该模型架构。",
                    "The model file could not be loaded", "The GGUF file is corrupt or incomplete, or this runtime does not support its architecture.");
                Sug(r, "确认模型文件已完整下载（文件大小应与模型发布页一致）", "Make sure the model file finished downloading (size should match the release page)");
                Sug(r, "确认模型路径存在且文件名没有异常字符；被移动或删除后请在「模型」页重新选择", "Verify the path exists and has no unusual characters; re-select it in Models if it was moved");
                Sug(r, "换一个已知可用的模型测试，以确认是模型问题还是运行时问题", "Try another known-good model to tell whether the model or the runtime is at fault");
                return r;
            }

            if (Has(lower, "couldn't bind http", "address already in use", "failed to bind", "bind http server socket", "port is already in use", "address in use"))
            {
                r.Kind = "port";
                Set(r, "端口被占用", "所选端口已被其它程序或另一个模型服务占用。",
                    "Port already in use", "The selected port is occupied by another program or model server.");
                Sug(r, "在「设置 → 服务与网络」中更换端口", "Change the port in Settings → Server & Network");
                Sug(r, "关闭占用该端口的程序后重试", "Close the program using that port and retry");
                return r;
            }

            if (Has(lower, "invalid argument", "unknown argument", "error: unrecognized", "unrecognized argument", "unexpected argument"))
            {
                r.Kind = "args";
                Set(r, "启动参数不被运行时支持", "传入的某个启动参数在当前 llama.cpp 版本中无效，服务拒绝启动。",
                    "Unsupported launch argument", "A launch argument is not valid for this llama.cpp build, so the server refused to start.");
                Sug(r, "检查「设置 → 服务与网络 → 额外启动参数」中是否有多余或拼写错误的选项", "Check \"Settings → Server & Network → Extra arguments\" for typos or unsupported options");
                Sug(r, "在「设置」页点击「恢复默认设置」后再试", "Click \"Restore defaults\" in Settings and try again");
                Sug(r, "把日志里的 error 行复制出来确认是哪个参数", "Copy the error line from the log to identify the offending argument");
                return r;
            }

            if (Has(lower, "permission denied", "access is denied", "failed to open", "permissionerror"))
            {
                r.Kind = "permission";
                Set(r, "文件访问被拒绝", "模型服务无权读取模型文件或写入运行目录。",
                    "File access denied", "The model server is not allowed to read the model file or write to the working directory.");
                Sug(r, "检查模型文件所在磁盘/目录权限，或杀毒软件是否拦截", "Check folder permissions and whether antivirus software is blocking access");
                Sug(r, "把客户端所在目录移动到有读写权限的位置（不要放在受保护的系统目录）", "Move the client to a folder with read/write permission (not a protected system folder)");
                return r;
            }

            if (exitCode == unchecked((int)0xC0000005))
            {
                Set(r, "模型服务异常崩溃（访问冲突）", "进程因内存访问冲突退出，通常与显卡驱动或运行时文件不匹配有关。",
                    "Model server crashed (access violation)", "The process exited with an access violation, usually caused by the GPU driver or mismatched runtime files.");
                Sug(r, "更新显卡驱动后重试", "Update the GPU driver and retry");
                Sug(r, "尝试把「GPU 层数」改为 0，用 CPU 模式确认是否为 GPU 相关问题", "Try \"GPU layers\" = 0 to check whether this is GPU related");
                r.CanRetryCpu = gpuEnabled;
                return r;
            }
            if (exitCode == unchecked((int)0xC000001D))
            {
                Set(r, "CPU 不支持所需指令集", "当前 CPU 缺少运行时使用的指令集，模型服务无法执行。",
                    "CPU lacks a required instruction set", "This CPU does not support instructions used by the runtime.");
                Sug(r, "这通常表示 CPU 过旧；请尝试其它机器或更新版本的运行时", "The CPU is probably too old; try another machine or a different runtime build");
                return r;
            }

            r.Kind = "generic";
            Set(r, "模型服务启动失败", "服务进程提前退出" + (exitCode != 0 ? "（退出码 " + exitCode + "）" : "") + "。请查看下方日志末尾定位原因。",
                "Model server failed to start", "The server process exited early" + (exitCode != 0 ? " (exit code " + exitCode + ")" : "") + ". Check the end of the log below.");
            Sug(r, "查看日志末尾的 error / failed 行", "Look for error / failed lines at the end of the log");
            Sug(r, "尝试在「设置」中把「GPU 层数」改为 0 后再启动", "Set \"GPU layers\" to 0 in Settings and try again");
            Sug(r, "点「环境」页的「复制诊断信息」把环境与日志一起保存，便于排查", "Use \"Copy diagnostics\" on the Environment page to save environment info and logs");
            r.CanRetryCpu = gpuEnabled;
            return r;
        }

        public static ErrorReport Timeout(string logTail, AppConfig cfg)
        {
            var r = new ErrorReport { LogTail = logTail ?? "", Kind = "timeout" };
            Set(r, "启动超时", "等待模型加载超过 300 秒仍未就绪，可能是模型过大、磁盘过慢或进程卡住。",
                "Startup timed out", "The model was not ready after 300 seconds. It may be too large, the disk too slow, or the process stuck.");
            Sug(r, "点击重试；首次加载大模型可能较慢，可适当等待", "Retry; the first load of a large model can take a while");
            Sug(r, "确认没有其它模型服务占用显存/内存", "Make sure no other model server is using VRAM/memory");
            Sug(r, "尝试把「上下文长度」调小，或换较小的模型验证", "Reduce the context size or try a smaller model");
            r.CanRetryCpu = cfg != null && cfg.GpuLayers > 0;
            return r;
        }

        public static ErrorReport ModelMissing(string modelPath)
        {
            var r = new ErrorReport { Kind = "model" };
            Set(r, "找不到模型文件", "上次使用的模型文件不存在（可能已被移动、删除或所在磁盘未连接）：\n" + modelPath,
                "Model file not found", "The previously used model file does not exist (it may have been moved, deleted, or its drive is disconnected):\n" + modelPath);
            Sug(r, "打开「模型」页刷新列表，重新选择一个可用模型", "Open Models, refresh the list and pick an available model");
            Sug(r, "把模型放回原路径，或重新「添加模型文件夹」", "Put the model back, or add its folder again");
            return r;
        }

        public static ErrorReport RuntimeMissing(string path)
        {
            var r = new ErrorReport { Kind = "missing" };
            bool invalidCustom = !string.IsNullOrEmpty(AppPaths.RuntimeConfiguredPath) && !AppPaths.UsingCustomRuntime;
            if (invalidCustom)
            {
                Set(r, "自定义运行时路径无效",
                    "在配置的运行时路径中没有找到 llama-server.exe：\n" + AppPaths.RuntimeConfiguredPath +
                    "\n请重新选择正确的目录，或清空该项后使用内置运行时。",
                    "Invalid custom runtime path",
                    "llama-server.exe was not found in the configured runtime folder://n" + AppPaths.RuntimeConfiguredPath +
                    "\nChoose a valid folder, or clear it to use the bundled runtime.");
                Sug(r, "到「设置 → 服务与网络 → 运行时目录」点击「浏览…」，选择包含 llama-server.exe 的文件夹（通常是 llama.cpp 的 bin 目录）",
                    "Open Settings → Server & Network → Runtime folder, click Browse and pick the folder containing llama-server.exe (usually the llama.cpp bin folder)");
                Sug(r, "如果选的是整个 llama.cpp 解压目录也可以，客户端会自动查找其下的 bin 目录",
                    "Selecting the extracted llama.cpp root folder also works; the client will look for its bin folder automatically");
                return r;
            }

            bool bundledMissing = !File.Exists(AppPaths.BundledServerExe);
            if (bundledMissing)
            {
                Set(r, "缺少 llama.cpp 运行时（轻量版）",
                    "当前安装包未内置 llama.cpp 运行时，也没有指定有效的运行时目录。\n请指定 llama-server.exe 所在的文件夹。",
                    "llama.cpp runtime not configured (lite edition)",
                    "This package does not bundle the llama.cpp runtime and no valid runtime folder is configured.\nPlease select the folder containing llama-server.exe.");
                Sug(r, "到「设置 → 服务与网络 → 运行时目录」点击「浏览…」，选择已下载的 llama.cpp 目录（其中包含 llama-server.exe，或其 bin 目录）",
                    "Open Settings → Server & Network → Runtime folder, click Browse and pick your downloaded llama.cpp folder (containing llama-server.exe, or its bin folder)");
                Sug(r, "可从 llama.cpp 官方 Releases 下载 Windows 构建（CUDA 或 CPU 版）并解压使用",
                    "Download an official llama.cpp Windows build (CUDA or CPU) from llama.cpp Releases and extract it");
                Sug(r, "也可以使用完整版安装包（约 682 MB），已内置 b13171 运行时",
                    "Alternatively use the full installer (about 682 MB) which bundles the b13171 runtime");
                return r;
            }

            Set(r, "缺少 llama.cpp 运行时", "找不到模型服务程序：\n" + path + "\n请确认客户端目录完整（runtime\\bin 未被删除）。",
                "llama.cpp runtime is missing", "Cannot find the server executable://n" + path + "\nMake sure the client folder is complete (runtime\\bin not deleted).");
            Sug(r, "从原始压缩包重新解压 runtime 目录", "Re-extract the runtime folder from the original archive");
            Sug(r, "检查杀毒软件是否隔离了 llama-server.exe / DLL 文件", "Check whether antivirus quarantined llama-server.exe / DLLs");
            return r;
        }

        private static bool Has(string lower, params string[] needles)
        {
            foreach (string n in needles)
                if (lower.Contains(n)) return true;
            return false;
        }

        public static string TailLines(string text, int maxLines)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var lines = text.Replace("\r\n", "\n").Split('\n');
            int start = Math.Max(0, lines.Length - maxLines);
            return string.Join("\n", lines, start, lines.Length - start);
        }
    }
}
