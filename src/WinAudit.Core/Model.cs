using System;
using System.Collections.Generic;

namespace WinAudit.Core
{
    public enum Severity { Ok = 0, Info = 1, Warning = 2, Critical = 3 }

    /// <summary>Plain-language text for the client report.</summary>
    public sealed class ClientText : IJsonWritable
    {
        public string Title;
        public string Risk;
        public string Action;

        public void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("title", Title);
            w.Prop("risk", Risk);
            w.Prop("action", Action);
            w.EndObject();
        }
    }

    /// <summary>Technical description and evidence for the technician report.</summary>
    public sealed class TechInfo : IJsonWritable
    {
        public string Detail;
        public List<object> Evidence = new List<object>();

        public void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("detail", Detail);
            w.Prop("evidence", Evidence ?? new List<object>());
            w.EndObject();
        }
    }

    public sealed class Finding : IJsonWritable
    {
        public string Id;
        public string Section;
        public Severity Severity;
        public ClientText Client = new ClientText();
        public TechInfo Tech = new TechInfo();
        /// <summary>Catalog key of the texts: &lt;key&gt;.title, .risk, .action (not written to data.json).</summary>
        public string TextKey;
        public object[] TextArgs;

        public void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("id", Id);
            w.Prop("section", Section);
            w.Prop("severity", Severity.ToString().ToLowerInvariant());
            w.Prop("client", Client);
            w.Prop("tech", Tech);
            w.EndObject();
        }
    }

    public sealed class SectionResult : IJsonWritable
    {
        public string Section;
        public string Title;
        public bool Ok;
        public string Error;
        public long DurationMs;
        public Dictionary<string, object> Data = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<Finding> Findings = new List<Finding>();

        /// <summary>Builds a result from the JSON line a check emits: {"section":"id","data":{...}}; errors are in the language.</summary>
        public static SectionResult FromCheckOutput(string json, string title, long durationMs, string lang = "uk")
        {
            object parsed;
            try
            {
                parsed = Json.Parse(json ?? "");
            }
            catch (FormatException ex)
            {
                return Failed(null, title, Texts.Get(lang, "check.badjson", ex.Message), durationMs);
            }
            var root = parsed as Dictionary<string, object>;
            var section = Facts.Str(root, "section");
            var data = Facts.Obj(root, "data");
            if (root == null || data == null)
                return Failed(section, title, Texts.Get(lang, "check.nodataobject"), durationMs);
            return new SectionResult { Section = section, Title = title, Ok = true, DurationMs = durationMs, Data = data };
        }

        public static SectionResult Failed(string section, string title, string error, long durationMs)
        {
            return new SectionResult { Section = section, Title = title, Ok = false, Error = error, DurationMs = durationMs };
        }

        public void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("section", Section);
            w.Prop("title", Title);
            w.Prop("ok", Ok);
            w.Prop("error", Error);
            w.Prop("durationMs", DurationMs);
            w.Prop("data", Data);
            w.Prop("findings", Findings);
            w.EndObject();
        }
    }

    public sealed class ScanResult : IJsonWritable
    {
        public string MachineName;
        public DateTime StartedAt;
        public string AppVersion;
        public bool Cancelled;
        /// <summary>Language the scan was run in ("uk"/"en"); null for scans made before languages existed.</summary>
        public string Language;
        public List<SectionResult> Sections = new List<SectionResult>();
        /// <summary>The software version table the scan used; null when version checks did not run.</summary>
        public VersionTableChoice Versions;

        public SectionResult Get(string id)
        {
            foreach (var s in Sections)
                if (string.Equals(s.Section, id, StringComparison.Ordinal)) return s;
            return null;
        }

        public void Write(JsonWriter w)
        {
            w.BeginObject();
            w.Prop("machineName", MachineName);
            w.Prop("startedAt", StartedAt);
            w.Prop("appVersion", AppVersion);
            w.Prop("cancelled", Cancelled);
            if (Language != null) w.Prop("language", Language);
            if (Versions != null) w.Prop("versionTable", Versions);
            w.Prop("sections", Sections);
            w.EndObject();
        }
    }

    public sealed class ScanOptions
    {
        public HashSet<string> Sections = new HashSet<string>(StringComparer.Ordinal);
        public bool SearchPendingUpdates;
        /// <summary>Language of the scan; null keeps the result as before languages (Ukrainian texts, no "language" in data.json).</summary>
        public string Language;
    }
}
