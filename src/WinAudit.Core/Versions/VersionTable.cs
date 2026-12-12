using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>One program of the version table.</summary>
    public sealed class VersionProgram
    {
        public string Id;
        public string Name;
        /// <summary>Regex for DisplayName in the Uninstall registry (case-insensitive).</summary>
        public string Match;
        /// <summary>Optional regex for Publisher.</summary>
        public string Publisher;
        /// <summary>"browser" makes "outdated" a Warning by default.</summary>
        public string Category;
        public string Latest;
        public DateTime? LatestSince;
        public string MinSafe;
        public string MinSafeCve;
        public Dictionary<string, string> MinSafeNote = new Dictionary<string, string>(StringComparer.Ordinal);
        public DateTime? EndOfLife;
        public int OutdatedAfterDays = 14;
        public Severity OutdatedSeverity = Severity.Info;
        /// <summary>&gt; 0: compare only the first Parts numbers of the version.</summary>
        public int Parts;
    }

    public sealed class VersionTableLoad
    {
        public VersionTable Table;
        /// <summary>null, "notConfigured" (no public key in this build), "format" or "signature".</summary>
        public string Error;
    }

    /// <summary>The signed table: {"payload": base64(JSON bytes), "signature": base64(r‖s)}, ECDSA P-256 / SHA-256.</summary>
    public sealed class VersionTable
    {
        public DateTime Generated;
        public List<VersionProgram> Programs = new List<VersionProgram>();

        public static VersionTableLoad Load(string fileText, string publicKey)
        {
            if (!KeyUsable(publicKey)) return new VersionTableLoad { Error = "notConfigured" };
            byte[] payload, signature;
            try
            {
                var file = Json.Parse(fileText) as Dictionary<string, object>;
                var p = Facts.Str(file, "payload");
                var s = Facts.Str(file, "signature");
                if (p == null || s == null) return Fail("format");
                payload = Convert.FromBase64String(p);
                signature = Convert.FromBase64String(s);
            }
            catch (Exception) { return Fail("format"); }

            try
            {
                using (var ec = LicenseFormat.PublicKey(publicKey))
                    if (!ec.VerifyData(payload, signature, HashAlgorithmName.SHA256)) return Fail("signature");
            }
            catch (CryptographicException) { return Fail("signature"); }

            try
            {
                var table = Parse(Json.Parse(Encoding.UTF8.GetString(payload)) as Dictionary<string, object>);
                return table == null ? Fail("format") : new VersionTableLoad { Table = table };
            }
            catch (Exception) { return Fail("format"); }
        }

        /// <summary>The key is a base64 P-256 point (64 bytes); an empty or broken key means version checks are off in this build.</summary>
        public static bool KeyUsable(string publicKey)
        {
            if (string.IsNullOrEmpty(publicKey)) return false;
            try { using (LicenseFormat.PublicKey(publicKey)) return true; }
            catch (Exception) { return false; }
        }

        private static VersionTableLoad Fail(string error) { return new VersionTableLoad { Error = error }; }

        private static VersionTable Parse(Dictionary<string, object> d)
        {
            if (d == null) return null;
            DateTime generated;
            if (!DateTime.TryParse(Facts.Str(d, "generated"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out generated)) return null;
            if (!(Facts.Get(d, "programs") is List<object> list)) return null;
            var t = new VersionTable { Generated = generated };
            foreach (var item in list)
            {
                var o = item as Dictionary<string, object>;
                var id = Facts.Str(o, "id");
                var match = Facts.Str(o, "match");
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(match)) return null;
                var p = new VersionProgram
                {
                    Id = id,
                    Name = Facts.Str(o, "name") ?? id,
                    Match = match,
                    Publisher = Facts.Str(o, "publisher"),
                    Category = Facts.Str(o, "category"),
                    Latest = Facts.Str(o, "latest"),
                    LatestSince = Date(Facts.Str(o, "latestSince")),
                    EndOfLife = Date(Facts.Str(o, "endOfLife")),
                    Parts = (int)(Facts.Int(o, "parts") ?? 0),
                    OutdatedAfterDays = (int)(Facts.Int(o, "outdatedAfterDays") ?? 14),
                };
                var sev = Facts.Str(o, "outdatedSeverity");
                p.OutdatedSeverity = sev == "warning" ? Severity.Warning
                                   : sev == "info" ? Severity.Info
                                   : p.Category == "browser" ? Severity.Warning : Severity.Info;
                var min = Facts.Obj(o, "minSafe");
                if (min != null)
                {
                    p.MinSafe = Facts.Str(min, "version");
                    p.MinSafeCve = Facts.Str(min, "cve");
                    var note = Facts.Obj(min, "note");
                    if (note != null)
                        foreach (var kv in note) if (kv.Value is string s) p.MinSafeNote[kv.Key] = s;
                }
                t.Programs.Add(p);
            }
            return t;
        }

        private static DateTime? Date(string s)
        {
            DateTime d;
            return !string.IsNullOrEmpty(s) && DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                ? d : (DateTime?)null;
        }
    }
}
