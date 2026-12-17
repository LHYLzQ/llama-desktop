using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Web.Script.Serialization;

namespace LlamaDesktop
{
    public static class AppConfigJson
    {
        public static string Serialize(AppConfig cfg)
        {
            var ms = new MemoryStream();
            using (var writer = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, true, "  "))
            {
                var ser = new DataContractJsonSerializer(typeof(AppConfig));
                ser.WriteObject(writer, cfg);
                writer.Flush();
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        public static AppConfig FromJson(string json)
        {
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var ser = new DataContractJsonSerializer(typeof(AppConfig));
                var cfg = ser.ReadObject(ms) as AppConfig;
                if (cfg == null) throw new ConfigException("配置格式无效");
                cfg.Normalize();
                return cfg;
            }
        }
    }

    public static class JsonUtil
    {
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static string ToJson(object obj)
        {
            try { return Ser.Serialize(obj); }
            catch { return "{}"; }
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, object>();
                var d = Ser.Deserialize<Dictionary<string, object>>(json);
                return d ?? new Dictionary<string, object>();
            }
            catch { return new Dictionary<string, object>(); }
        }

        public static string Str(Dictionary<string, object> d, string key, string def = "")
        {
            if (d == null) return def;
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return def;
            return Convert.ToString(v);
        }

        public static int Int(Dictionary<string, object> d, string key, int def)
        {
            if (d == null) return def;
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return def;
            try
            {
                if (v is int) return (int)v;
                if (v is long) return (int)(long)v;
                if (v is decimal) return (int)(decimal)v;
                if (v is double) return (int)(double)v;
                int r;
                if (int.TryParse(Convert.ToString(v), out r)) return r;
            }
            catch { }
            return def;
        }

        public static bool Bool(Dictionary<string, object> d, string key, bool def)
        {
            if (d == null) return def;
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return def;
            try
            {
                if (v is bool) return (bool)v;
                bool r;
                if (bool.TryParse(Convert.ToString(v), out r)) return r;
            }
            catch { }
            return def;
        }

        public static Dictionary<string, object> Obj(Dictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            if (d.TryGetValue(key, out v)) return v as Dictionary<string, object>;
            return null;
        }
    }
}
