using System;
using System.Collections.Generic;

namespace WinAudit.Core
{
    /// <summary>Null-safe access to parsed JSON facts by dotted path ("rdp.enabled").</summary>
    public static class Facts
    {
        public static object Get(object node, string path)
        {
            if (node == null || string.IsNullOrEmpty(path)) return node;
            object cur = node;
            foreach (var part in path.Split('.'))
            {
                var d = cur as IDictionary<string, object>;
                if (d == null) return null;
                object next;
                if (!d.TryGetValue(part, out next)) return null;
                cur = next;
            }
            return cur;
        }

        public static string Str(object node, string path)
        {
            var v = Get(node, path);
            if (v == null) return null;
            if (v is string) return (string)v;
            if (v is IDictionary<string, object> || v is List<object>) return null;
            if (v is bool) return (bool)v ? "true" : "false";
            return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }

        public static long? Int(object node, string path)
        {
            var v = Get(node, path);
            if (v is long) return (long)v;
            if (v is int) return (int)v;
            if (v is double)
            {
                var d = (double)v;
                if (Math.Abs(d - Math.Round(d)) < 1e-9 && d >= long.MinValue && d <= long.MaxValue) return (long)Math.Round(d);
            }
            return null;
        }

        public static bool? Bool(object node, string path)
        {
            var v = Get(node, path);
            if (v is bool) return (bool)v;
            return null;
        }

        public static List<object> List(object node, string path)
        {
            return Get(node, path) as List<object> ?? new List<object>();
        }

        public static Dictionary<string, object> Obj(object node, string path)
        {
            return Get(node, path) as Dictionary<string, object>;
        }
    }
}
