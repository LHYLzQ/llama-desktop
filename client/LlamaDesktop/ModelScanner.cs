using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace LlamaDesktop
{
    public class ModelInfo
    {
        public string Name;
        public string Path;
        public long SizeBytes;
        public string Directory;
        public string Quant;
        public bool HasMmproj;
        public string MmprojPath;
        public string ModifiedUtc;

        public string SizeText
        {
            get
            {
                double gb = SizeBytes / 1024.0 / 1024.0 / 1024.0;
                if (gb >= 1) return gb.ToString("0.00") + " GB";
                return (SizeBytes / 1024.0 / 1024.0).ToString("0") + " MB";
            }
        }
    }

    public static class ModelScanner
    {
        private const long MinModelBytes = 50L * 1024 * 1024;
        private static readonly Regex QuantRegex = new Regex(
            @"(?i)(IQ\d+_[A-Z0-9]+|Q\d+_K_[A-Z]{1,2}|Q\d+_K|Q\d+_\d+|Q\d+|BF16|F16|F32|F8_E4M3)",
            RegexOptions.Compiled);

        public static List<ModelInfo> Scan(IEnumerable<string> configuredDirs)
        {
            var results = new List<ModelInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in configuredDirs)
            {
                string dir = AppPaths.Resolve(raw);
                if (dir == null || !Directory.Exists(dir)) continue;
                try
                {
                    foreach (string f in EnumerateSafe(dir, 0))
                    {
                        if (!f.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase)) continue;
                        string fileName = Path.GetFileName(f);
                        if (fileName.StartsWith("mmproj", StringComparison.OrdinalIgnoreCase)) continue;
                        FileInfo fi;
                        try { fi = new FileInfo(f); } catch { continue; }
                        if (!fi.Exists || fi.Length < MinModelBytes) continue;
                        if (!seen.Add(fi.FullName)) continue;

                        var m = new ModelInfo
                        {
                            Name = Path.GetFileNameWithoutExtension(fileName),
                            Path = fi.FullName,
                            SizeBytes = fi.Length,
                            Directory = fi.DirectoryName,
                            Quant = ParseQuant(fileName),
                            ModifiedUtc = fi.LastWriteTimeUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
                        };
                        try
                        {
                            string mmproj = FindMmproj(fi.DirectoryName);
                            if (mmproj != null)
                            {
                                m.HasMmproj = true;
                                m.MmprojPath = mmproj;
                            }
                        }
                        catch { }
                        results.Add(m);
                    }
                }
                catch { }
            }
            results.Sort((a, b) =>
            {
                int c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
            });
            return results;
        }

        public static ModelInfo FromPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;
                var fi = new FileInfo(path);
                if (!fi.Exists) return null;
                string fileName = fi.Name;
                var m = new ModelInfo
                {
                    Name = Path.GetFileNameWithoutExtension(fileName),
                    Path = fi.FullName,
                    SizeBytes = fi.Length,
                    Directory = fi.DirectoryName,
                    Quant = ParseQuant(fileName),
                    ModifiedUtc = fi.LastWriteTimeUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
                };
                string mm = FindMmproj(fi.DirectoryName);
                if (mm != null) { m.HasMmproj = true; m.MmprojPath = mm; }
                return m;
            }
            catch { return null; }
        }

        private static string ParseQuant(string fileName)
        {
            var ms = QuantRegex.Matches(fileName);
            if (ms.Count == 0) return "GGUF";
            return ms[ms.Count - 1].Value.ToUpperInvariant();
        }

        private static string FindMmproj(string dir)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.gguf"))
                {
                    string n = Path.GetFileName(f);
                    if (n.StartsWith("mmproj", StringComparison.OrdinalIgnoreCase)) return f;
                }
            }
            catch { }
            return null;
        }

        private static IEnumerable<string> EnumerateSafe(string dir, int depth)
        {
            var list = new List<string>();
            if (depth > 3) return list;
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*.gguf"))
                {
                    if (dir.IndexOf(".locks", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    list.Add(f);
                }
            }
            catch { }
            try
            {
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string name = Path.GetFileName(sub);
                    if (name.StartsWith(".", StringComparison.Ordinal)) continue;
                    list.AddRange(EnumerateSafe(sub, depth + 1));
                }
            }
            catch { }
            return list;
        }
    }
}
