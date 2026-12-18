using System;
using System.Collections.Generic;

namespace WinAudit.Core
{
    /// <summary>Which version table a scan used: the table itself (not written to data.json) and where it came from.</summary>
    public sealed class VersionTableChoice : IJsonWritable
    {
        public VersionTable Table;
        /// <summary>"online", "embedded" or "none".</summary>
        public string Source;
        public DateTime? Generated;
        /// <summary>Why the online table was not used (or why there is no table): null, "network", "format",
        /// "signature", "older", "future" or "notConfigured".</summary>
        public string Reason;

        public void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("source", Source);
            w.Prop("generated", Generated);
            w.Prop("reason", Reason);
            w.EndObject();
        }
    }

    /// <summary>When the program may go online for the version table: WinAudit Pro, the setting is on and the software
    /// section is part of the scan. Otherwise nothing is requested.</summary>
    public static class OnlineVersionPolicy
    {
        public static bool Allowed(bool isPro, bool setting, ICollection<string> sections)
        {
            return isPro && setting && sections != null && sections.Contains("software");
        }
    }

    public static class VersionTableChooser
    {
        /// <summary>Picks the table for a scan. fetchOnline is null when going online is not allowed; an exception from it
        /// counts as a network failure. An online table is used only if its signature is valid, it is not older than the
        /// embedded one and not dated more than a day after nowUtc.</summary>
        public static VersionTableChoice Choose(string embeddedText, Func<string> fetchOnline, string publicKey, DateTime nowUtc)
        {
            if (!VersionTable.KeyUsable(publicKey)) return new VersionTableChoice { Source = "none", Reason = "notConfigured" };

            VersionTable embedded = null;
            if (!string.IsNullOrEmpty(embeddedText)) embedded = VersionTable.Load(embeddedText, publicKey).Table;

            string reason = null;
            if (fetchOnline != null)
            {
                string text = null;
                try { text = fetchOnline(); }
                catch (Exception) { reason = "network"; }
                if (reason == null)
                {
                    var online = VersionTable.Load(text, publicKey);
                    if (online.Error != null) reason = online.Error;
                    else if (online.Table.Generated > nowUtc.AddDays(1)) reason = "future";
                    else if (embedded != null && online.Table.Generated < embedded.Generated) reason = "older";
                    else return Of(online.Table, "online", null);
                }
            }
            return embedded != null ? Of(embedded, "embedded", reason) : new VersionTableChoice { Source = "none", Reason = reason };
        }

        private static VersionTableChoice Of(VersionTable t, string source, string reason)
        {
            return new VersionTableChoice { Table = t, Source = source, Generated = t.Generated, Reason = reason };
        }
    }
}
