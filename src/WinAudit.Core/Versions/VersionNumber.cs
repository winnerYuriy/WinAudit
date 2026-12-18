using System;
using System.Collections.Generic;
using System.Globalization;

namespace WinAudit.Core
{
    /// <summary>Program versions as numeric parts: "24.09" = "24.9.0", "6.2.11 (52286)" → 6.2.11.</summary>
    public static class VersionNumber
    {
        /// <summary>Numeric parts, or null when the text is not a dotted number (after dropping leading non-digits
        /// and anything from the first space or "(").</summary>
        public static int[] Parse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            var t = s.Trim();
            int start = 0;
            while (start < t.Length && !char.IsDigit(t[start])) start++;   // "v1.2", AnyDesk's "ad 9.0.4"
            t = t.Substring(start);
            var cut = t.IndexOfAny(new[] { ' ', '(' });
            if (cut >= 0) t = t.Substring(0, cut);
            if (t.Length == 0) return null;
            var parts = t.Split('.');
            var result = new List<int>(parts.Length);
            foreach (var p in parts)
            {
                int n;
                if (p.Length == 0 || p.Length > 9 || !int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return null;
                result.Add(n);
            }
            return result.ToArray();
        }

        /// <summary>Sign of a − b; parts &gt; 0 compares only the first parts numbers; null if either is not a version.</summary>
        public static int? Compare(string a, string b, int parts = 0)
        {
            var x = Parse(a);
            var y = Parse(b);
            if (x == null || y == null) return null;
            var n = Math.Max(x.Length, y.Length);
            if (parts > 0) n = parts;
            for (int i = 0; i < n; i++)
            {
                var xi = i < x.Length ? x[i] : 0;
                var yi = i < y.Length ? y[i] : 0;
                if (xi != yi) return xi < yi ? -1 : 1;
            }
            return 0;
        }
    }
}
