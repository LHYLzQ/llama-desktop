using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace LlamaDesktop
{
    public class ConfigException : Exception
    {
        public ConfigException(string message) : base(message) { }
    }

    [DataContract]
    public class AppConfig
    {
        // ---- 基础 ----
        [DataMember(Name = "modelDirs", Order = 1)] public List<string> ModelDirs { get; set; }
        [DataMember(Name = "lastModel", Order = 2)] public string LastModel { get; set; }
        [DataMember(Name = "port", Order = 3)] public int Port { get; set; }
        [DataMember(Name = "ctxSize", Order = 4)] public int CtxSize { get; set; }
        [DataMember(Name = "gpuLayers", Order = 5)] public int GpuLayers { get; set; }
        [DataMember(Name = "closeToTray", Order = 6)] public bool CloseToTray { get; set; }
        [DataMember(Name = "autoStart", Order = 7)] public bool AutoStart { get; set; }
        /// <summary>自定义 llama.cpp 运行时目录（留空 = 使用内置 runtime\bin；可填 llama-server.exe 所在目录、其上层目录或 llama.cpp 解压目录）。</summary>
        [DataMember(Name = "runtimeDir", Order = 8)] public string RuntimeDir { get; set; }

        // ---- 模型与推理 ----
        [DataMember(Name = "parallel", Order = 10)] public int Parallel { get; set; }
        [DataMember(Name = "flashAttn", Order = 11)] public string FlashAttn { get; set; }
        [DataMember(Name = "reasoning", Order = 12)] public string Reasoning { get; set; }
        [DataMember(Name = "reasoningBudget", Order = 13)] public int ReasoningBudget { get; set; }
        [DataMember(Name = "jinja", Order = 14)] public bool Jinja { get; set; }
        [DataMember(Name = "autoMmproj", Order = 15)] public bool AutoMmproj { get; set; }
        [DataMember(Name = "promptCache", Order = 16)] public bool PromptCache { get; set; }

        // ---- 采样（空字符串表示使用服务端默认值）----
        [DataMember(Name = "temp", Order = 20)] public string Temp { get; set; }
        [DataMember(Name = "topP", Order = 21)] public string TopP { get; set; }
        [DataMember(Name = "topK", Order = 22)] public string TopK { get; set; }
        [DataMember(Name = "minP", Order = 23)] public string MinP { get; set; }
        [DataMember(Name = "repeatPenalty", Order = 24)] public string RepeatPenalty { get; set; }
        [DataMember(Name = "repeatLastN", Order = 25)] public string RepeatLastN { get; set; }
        [DataMember(Name = "presencePenalty", Order = 26)] public string PresencePenalty { get; set; }
        [DataMember(Name = "frequencyPenalty", Order = 27)] public string FrequencyPenalty { get; set; }
        [DataMember(Name = "seed", Order = 28)] public string Seed { get; set; }
        [DataMember(Name = "nPredict", Order = 29)] public string NPredict { get; set; }

        // ---- 性能与显存 ----
        [DataMember(Name = "threads", Order = 30)] public int Threads { get; set; }
        [DataMember(Name = "threadsBatch", Order = 31)] public int ThreadsBatch { get; set; }
        [DataMember(Name = "batchSize", Order = 32)] public int BatchSize { get; set; }
        [DataMember(Name = "ubatchSize", Order = 33)] public int UBatchSize { get; set; }
        [DataMember(Name = "kvCacheTypeK", Order = 34)] public string KvCacheTypeK { get; set; }
        [DataMember(Name = "kvCacheTypeV", Order = 35)] public string KvCacheTypeV { get; set; }
        [DataMember(Name = "kvOffload", Order = 36)] public bool KvOffload { get; set; }
        [DataMember(Name = "loadMode", Order = 37)] public string LoadMode { get; set; }
        [DataMember(Name = "fit", Order = 38)] public bool Fit { get; set; }

        // ---- 服务与网络 ----
        [DataMember(Name = "allowLan", Order = 40)] public bool AllowLan { get; set; }
        [DataMember(Name = "apiKey", Order = 41)] public string ApiKey { get; set; }
        [DataMember(Name = "verbosity", Order = 42)] public int Verbosity { get; set; }
        [DataMember(Name = "extraArgs", Order = 43)] public string ExtraArgs { get; set; }

        // ---- 客户端行为 ----
        [DataMember(Name = "launchAtLogin", Order = 50)] public bool LaunchAtLogin { get; set; }
        [DataMember(Name = "language", Order = 51)] public string Language { get; set; }
        [DataMember(Name = "uiFontSize", Order = 52)] public int UiFontSize { get; set; }

        public AppConfig()
        {
            SetDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext ctx)
        {
            SetDefaults();
        }

        public void SetDefaults()
        {
            ModelDirs = new List<string> { "models" };
            LastModel = "";
            Port = 8080;
            CtxSize = 16384;
            GpuLayers = 99;
            CloseToTray = true;
            AutoStart = true;
            RuntimeDir = "";

            Parallel = 1;
            FlashAttn = "on";
            Reasoning = "auto";
            ReasoningBudget = -1;
            Jinja = true;
            AutoMmproj = true;
            PromptCache = true;

            Temp = "";
            TopP = "";
            TopK = "";
            MinP = "";
            RepeatPenalty = "";
            RepeatLastN = "";
            PresencePenalty = "";
            FrequencyPenalty = "";
            Seed = "";
            NPredict = "";

            Threads = 0;
            ThreadsBatch = 0;
            BatchSize = 2048;
            UBatchSize = 512;
            KvCacheTypeK = "f16";
            KvCacheTypeV = "f16";
            KvOffload = true;
            LoadMode = "auto";
            Fit = true;

            AllowLan = false;
            ApiKey = "";
            Verbosity = 3;
            ExtraArgs = "";

            LaunchAtLogin = false;
            Language = "zh-CN";
            UiFontSize = 14;
        }

        public void Normalize()
        {
            if (ModelDirs == null || ModelDirs.Count == 0) ModelDirs = new List<string> { "models" };
            if (LastModel == null) LastModel = "";
            if (RuntimeDir == null) RuntimeDir = "";
            RuntimeDir = RuntimeDir.Trim();
            if (FlashAttn != "on" && FlashAttn != "off" && FlashAttn != "auto") FlashAttn = "on";
            if (Reasoning != "on" && Reasoning != "off" && Reasoning != "auto") Reasoning = "auto";
            if (LoadMode != "auto" && LoadMode != "mmap" && LoadMode != "none" && LoadMode != "mlock" && LoadMode != "mmap+mlock" && LoadMode != "dio") LoadMode = "auto";
            if (string.IsNullOrEmpty(KvCacheTypeK)) KvCacheTypeK = "f16";
            if (string.IsNullOrEmpty(KvCacheTypeV)) KvCacheTypeV = "f16";
            if (Temp == null) Temp = "";
            if (TopP == null) TopP = "";
            if (TopK == null) TopK = "";
            if (MinP == null) MinP = "";
            if (RepeatPenalty == null) RepeatPenalty = "";
            if (RepeatLastN == null) RepeatLastN = "";
            if (PresencePenalty == null) PresencePenalty = "";
            if (FrequencyPenalty == null) FrequencyPenalty = "";
            if (Seed == null) Seed = "";
            if (NPredict == null) NPredict = "";
            if (ApiKey == null) ApiKey = "";
            if (ExtraArgs == null) ExtraArgs = "";
            if (Port < 1024 || Port > 65000) Port = 8080;
            if (CtxSize < 256) CtxSize = 16384;
            if (GpuLayers < 0) GpuLayers = 0;
            if (Parallel < 1) Parallel = 1;
            if (Verbosity < 0 || Verbosity > 5) Verbosity = 3;
            if (ReasoningBudget < -1) ReasoningBudget = -1;
            if (BatchSize < 1) BatchSize = 2048;
            if (UBatchSize < 1) UBatchSize = 512;
            if (Threads < 0) Threads = 0;
            if (ThreadsBatch < 0) ThreadsBatch = 0;
            if (Language != "en") Language = "zh-CN";
            if (UiFontSize < 12 || UiFontSize > 18) UiFontSize = 14;
            if (RuntimeDir.Length > 500) RuntimeDir = RuntimeDir.Substring(0, 500);
        }

        /// <summary>校验并规范化；不合法时抛出 ConfigException（消息可直接展示给用户）。</summary>
        public void Validate()
        {
            Normalize();
            Require(Port >= 1024 && Port <= 65000, "端口必须在 1024 ~ 65000 之间");
            Require(CtxSize >= 256 && CtxSize <= 2097152, "上下文长度必须在 256 ~ 2097152 之间");
            Require(GpuLayers >= 0 && GpuLayers <= 999, "GPU 层数必须在 0 ~ 999 之间");
            Require(Parallel >= 1 && Parallel <= 16, "并行槽位必须在 1 ~ 16 之间");
            Require(Threads >= 0 && Threads <= 512, "线程数必须在 0 ~ 512 之间（0 表示自动）");
            Require(ThreadsBatch >= 0 && ThreadsBatch <= 512, "批处理线程数必须在 0 ~ 512 之间（0 表示自动）");
            Require(BatchSize >= 1 && BatchSize <= 65536, "逻辑批大小必须在 1 ~ 65536 之间");
            Require(UBatchSize >= 1 && UBatchSize <= 65536, "物理批大小必须在 1 ~ 65536 之间");
            Require(ReasoningBudget >= -1 && ReasoningBudget <= 1000000, "思考预算必须在 -1（不限）~ 1000000 之间");
            Require(Verbosity >= 0 && Verbosity <= 5, "日志详细度必须在 0 ~ 5 之间");
            if (ExtraArgs.Length > 2000) throw new ConfigException("额外启动参数过长（最多 2000 个字符）");

            ValidateFloat(Temp, "温度", 0, 5);
            ValidateFloat(TopP, "Top-P", 0, 1);
            ValidateInt(TopK, "Top-K", 0, 100000);
            ValidateFloat(MinP, "Min-P", 0, 1);
            ValidateFloat(RepeatPenalty, "重复惩罚", 0, 10);
            ValidateInt(RepeatLastN, "重复惩罚窗口", 0, 1000000);
            ValidateFloat(PresencePenalty, "存在惩罚", -2, 2);
            ValidateFloat(FrequencyPenalty, "频率惩罚", -2, 2);
            ValidateInt(Seed, "随机种子", -1, int.MaxValue);
            ValidateInt(NPredict, "最大生成长度", -1, 10000000);
            if (ApiKey.Length > 200) throw new ConfigException("API Key 过长");
            if (RuntimeDir.Length > 500) throw new ConfigException("运行时路径过长（最多 500 个字符）");
            Require(UiFontSize >= 12 && UiFontSize <= 18, "界面字号必须在 12 ~ 18 之间");
        }

        private void Require(bool ok, string message)
        {
            if (!ok) throw new ConfigException(message);
        }

        private static void ValidateFloat(string raw, string label, double min, double max)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            double v;
            if (!double.TryParse(raw.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                throw new ConfigException(label + " 必须是数字");
            if (v < min - 1e-9 || v > max + 1e-9)
                throw new ConfigException(string.Format("{0} 必须在 {1} ~ {2} 之间", label, min, max));
        }

        private static void ValidateInt(string raw, string label, long min, long max)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            long v;
            if (!long.TryParse(raw.Trim(), out v))
                throw new ConfigException(label + " 必须是整数");
            if (v < min || v > max)
                throw new ConfigException(string.Format("{0} 必须在 {1} ~ {2} 之间", label, min, max));
        }

        public AppConfig Clone()
        {
            var copy = new AppConfig();
            copy.ModelDirs = new List<string>(ModelDirs);
            copy.LastModel = LastModel;
            copy.Port = Port;
            copy.CtxSize = CtxSize;
            copy.GpuLayers = GpuLayers;
            copy.CloseToTray = CloseToTray;
            copy.AutoStart = AutoStart;
            copy.RuntimeDir = RuntimeDir;
            copy.Parallel = Parallel;
            copy.FlashAttn = FlashAttn;
            copy.Reasoning = Reasoning;
            copy.ReasoningBudget = ReasoningBudget;
            copy.Jinja = Jinja;
            copy.AutoMmproj = AutoMmproj;
            copy.PromptCache = PromptCache;
            copy.Temp = Temp; copy.TopP = TopP; copy.TopK = TopK; copy.MinP = MinP;
            copy.RepeatPenalty = RepeatPenalty; copy.RepeatLastN = RepeatLastN;
            copy.PresencePenalty = PresencePenalty; copy.FrequencyPenalty = FrequencyPenalty;
            copy.Seed = Seed; copy.NPredict = NPredict;
            copy.Threads = Threads; copy.ThreadsBatch = ThreadsBatch;
            copy.BatchSize = BatchSize; copy.UBatchSize = UBatchSize;
            copy.KvCacheTypeK = KvCacheTypeK; copy.KvCacheTypeV = KvCacheTypeV;
            copy.KvOffload = KvOffload; copy.LoadMode = LoadMode; copy.Fit = Fit;
            copy.AllowLan = AllowLan; copy.ApiKey = ApiKey; copy.Verbosity = Verbosity; copy.ExtraArgs = ExtraArgs;
            copy.LaunchAtLogin = LaunchAtLogin;
            copy.Language = Language;
            copy.UiFontSize = UiFontSize;
            return copy;
        }

        /// <summary>会改变 llama-server 启动参数、需要重启服务才生效的字段。</summary>
        public static bool LaunchSettingsDiffer(AppConfig a, AppConfig b)
        {
            if (a.RuntimeDir != b.RuntimeDir) return true;
            if (a.Port != b.Port || a.CtxSize != b.CtxSize || a.GpuLayers != b.GpuLayers ||
                a.Parallel != b.Parallel || a.FlashAttn != b.FlashAttn ||
                a.Reasoning != b.Reasoning || a.ReasoningBudget != b.ReasoningBudget ||
                a.Jinja != b.Jinja || a.AutoMmproj != b.AutoMmproj || a.PromptCache != b.PromptCache ||
                a.Temp != b.Temp || a.TopP != b.TopP || a.TopK != b.TopK || a.MinP != b.MinP ||
                a.RepeatPenalty != b.RepeatPenalty || a.RepeatLastN != b.RepeatLastN ||
                a.PresencePenalty != b.PresencePenalty || a.FrequencyPenalty != b.FrequencyPenalty ||
                a.Seed != b.Seed || a.NPredict != b.NPredict ||
                a.Threads != b.Threads || a.ThreadsBatch != b.ThreadsBatch ||
                a.BatchSize != b.BatchSize || a.UBatchSize != b.UBatchSize ||
                a.KvCacheTypeK != b.KvCacheTypeK || a.KvCacheTypeV != b.KvCacheTypeV ||
                a.KvOffload != b.KvOffload || a.LoadMode != b.LoadMode || a.Fit != b.Fit ||
                a.AllowLan != b.AllowLan || a.ApiKey != b.ApiKey || a.Verbosity != b.Verbosity ||
                a.ExtraArgs != b.ExtraArgs)
                return true;
            return false;
        }

        public static AppConfig Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    using (var fs = File.OpenRead(path))
                    {
                        var ser = new DataContractJsonSerializer(typeof(AppConfig));
                        var cfg = ser.ReadObject(fs) as AppConfig;
                        if (cfg != null)
                        {
                            cfg.Normalize();
                            return cfg;
                        }
                    }
                }
            }
            catch
            {
                // 配置损坏时回退默认值
            }
            var def = new AppConfig();
            def.Normalize();
            return def;
        }

        public void Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var ms = new MemoryStream();
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, true, "  "))
                {
                    var ser = new DataContractJsonSerializer(typeof(AppConfig));
                    ser.WriteObject(writer, this);
                    writer.Flush();
                }
                File.WriteAllBytes(path, ms.ToArray());
            }
            catch
            {
                // 忽略保存失败
            }
        }
    }

    public static class AppPaths
    {
        public static readonly string AppDir;
        public static readonly string DataDir;
        public static readonly string LogsDir;
        public static readonly string WebViewDir;
        public static readonly string ModelsDir;
        public static readonly string RuntimeDir;
        public static readonly string RuntimeUi;
        public static readonly string BundledRuntimeBin;
        public static readonly string BundledServerExe;
        public static readonly string PanelDir;
        public static readonly string ConfigPath;

        /// <summary>当前实际生效的运行时 bin 目录（内置或用户自定义）。</summary>
        public static string RuntimeBin { get; private set; }
        /// <summary>当前实际生效的 llama-server.exe 路径。</summary>
        public static string ServerExe { get; private set; }
        /// <summary>用户配置的自定义运行时路径（原始值，可能无效）。</summary>
        public static string RuntimeConfiguredPath { get; private set; }
        /// <summary>解析成功的自定义运行时 bin 目录；使用内置运行时为 null。</summary>
        public static string CustomRuntimeDir { get; private set; }
        public static bool UsingCustomRuntime { get { return CustomRuntimeDir != null; } }

        static AppPaths()
        {
            AppDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string data = Path.Combine(AppDir, "data");
            bool fallback = false;
            if (!CanWrite(data))
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                data = Path.Combine(local, "LlamaDesktop");
                fallback = true;
            }
            DataDir = data;
            LogsDir = Path.Combine(DataDir, "logs");
            WebViewDir = Path.Combine(DataDir, "webview2");
            ConfigPath = Path.Combine(DataDir, "config.json");
            ModelsDir = fallback ? Path.Combine(DataDir, "models") : Path.Combine(AppDir, "models");
            RuntimeDir = Path.Combine(AppDir, "runtime");
            RuntimeUi = Path.Combine(RuntimeDir, "ui");
            BundledRuntimeBin = Path.Combine(RuntimeDir, "bin");
            BundledServerExe = Path.Combine(BundledRuntimeBin, "llama-server.exe");
            PanelDir = Path.Combine(AppDir, "panel");
            RuntimeConfiguredPath = "";
            CustomRuntimeDir = null;
            RuntimeBin = BundledRuntimeBin;
            ServerExe = BundledServerExe;
        }

        private static bool CanWrite(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".write_probe");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void EnsureDirs()
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                Directory.CreateDirectory(LogsDir);
                Directory.CreateDirectory(ModelsDir);
            }
            catch { }
        }

        public static string Resolve(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            if (Path.IsPathRooted(path)) return path;
            return Path.GetFullPath(Path.Combine(AppDir, path));
        }

        /// <summary>判断目录是否为可用的运行时 bin 目录（含 llama-server.exe）。</summary>
        public static bool IsRuntimeBin(string dir)
        {
            try
            {
                return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "llama-server.exe"));
            }
            catch { return false; }
        }

        /// <summary>把用户配置的路径解析成 llama-server.exe 所在目录。
        /// 支持：llama-server.exe 本身、bin 目录、runtime 目录、llama.cpp 解压目录（含 bin 或 build\bin\Release）。</summary>
        public static string FindRuntimeBin(string configured)
        {
            if (string.IsNullOrWhiteSpace(configured)) return null;
            string full;
            try { full = Resolve(configured.Trim()); } catch { return null; }
            if (string.IsNullOrEmpty(full)) return null;
            try
            {
                if (File.Exists(full))
                {
                    return Path.GetFileName(full).Equals("llama-server.exe", StringComparison.OrdinalIgnoreCase)
                        ? Path.GetDirectoryName(full) : null;
                }
                if (Directory.Exists(full))
                {
                    string[] candidates =
                    {
                        full,
                        Path.Combine(full, "bin"),
                        Path.Combine(full, "build", "bin", "Release"),
                        Path.Combine(full, "build", "bin", "Debug")
                    };
                    foreach (string c in candidates)
                        if (IsRuntimeBin(c)) return c;
                }
            }
            catch { }
            return null;
        }

        /// <summary>根据配置应用运行时路径：自定义有效则用自定义，否则回退内置运行时。</summary>
        public static void ApplyRuntimeConfig(string configured)
        {
            RuntimeConfiguredPath = (configured ?? "").Trim();
            string found = FindRuntimeBin(RuntimeConfiguredPath);
            CustomRuntimeDir = found;
            RuntimeBin = found ?? BundledRuntimeBin;
            ServerExe = Path.Combine(RuntimeBin, "llama-server.exe");
        }

        public static bool HasNvidiaDriver()
        {
            try
            {
                string sys = Environment.SystemDirectory;
                return File.Exists(Path.Combine(sys, "nvcuda.dll"));
            }
            catch
            {
                return false;
            }
        }
    }
}
