using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace WinAudit.Core
{
    public sealed class JournalEntry
    {
        public string Id;
        public string Name;
        public string MachineCode;
        public DateTime Issued;
        public DateTime UpdatesUntil;
    }

    /// <summary>The owner's local list of issued licenses (licenses.csv next to the keys).</summary>
    public static class LicenseJournal
    {
        public const int ReissueDays = 183;
        private const string Header = "id;name;machineCode;issued;updatesUntil";
        private const string DateFormat = "yyyy-MM-dd";

        public static List<JournalEntry> Read(string csvPath)
        {
            var list = new List<JournalEntry>();
            if (!File.Exists(csvPath)) return list;
            foreach (var line in File.ReadAllLines(csvPath, Encoding.UTF8).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var f = SplitCsv(line);
                if (f.Count < 5) continue;
                list.Add(new JournalEntry
                {
                    Id = f[0], Name = f[1], MachineCode = f[2],
                    Issued = DateTime.ParseExact(f[3], DateFormat, CultureInfo.InvariantCulture),
                    UpdatesUntil = DateTime.ParseExact(f[4], DateFormat, CultureInfo.InvariantCulture),
                });
            }
            return list;
        }

        public static void Append(string csvPath, JournalEntry e)
        {
            var sb = new StringBuilder();
            if (!File.Exists(csvPath)) sb.Append(Header).Append("\r\n");
            sb.Append(string.Join(";", new[]
            {
                Quote(e.Id), Quote(e.Name), Quote(e.MachineCode),
                e.Issued.ToString(DateFormat, CultureInfo.InvariantCulture), e.UpdatesUntil.ToString(DateFormat, CultureInfo.InvariantCulture)
            })).Append("\r\n");
            File.AppendAllText(csvPath, sb.ToString(), new UTF8Encoding(true));
        }

        public static string NextId(IEnumerable<JournalEntry> entries)
        {
            int max = 0;
            foreach (var e in entries)
            {
                int n;
                if (e.Id != null && e.Id.StartsWith("WA-", StringComparison.Ordinal) && int.TryParse(e.Id.Substring(3), NumberStyles.None, CultureInfo.InvariantCulture, out n))
                    max = Math.Max(max, n);
            }
            return "WA-" + (max + 1).ToString("000000", CultureInfo.InvariantCulture);
        }

        /// <summary>The latest license for this name issued less than 183 days before today, or null.</summary>
        public static JournalEntry RecentIssue(IEnumerable<JournalEntry> entries, string name, DateTime today)
        {
            var n = (name ?? "").Trim();
            return entries.Where(e => string.Equals((e.Name ?? "").Trim(), n, StringComparison.OrdinalIgnoreCase)
                                      && (today.Date - e.Issued.Date).TotalDays < ReissueDays)
                          .OrderByDescending(e => e.Issued).FirstOrDefault();
        }

        private static string Quote(string s)
        {
            s = s ?? "";
            return s.IndexOf(';') >= 0 || s.IndexOf('"') >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        private static List<string> SplitCsv(string line)
        {
            var result = new List<string>();
            var cur = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cur.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ';') { result.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(c);
            }
            result.Add(cur.ToString());
            return result;
        }
    }
}
