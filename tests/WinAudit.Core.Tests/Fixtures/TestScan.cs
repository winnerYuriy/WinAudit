using System;
using System.Collections.Generic;
using System.IO;
using WinAudit.Core;

/// <summary>Builds ScanResult objects from JSON fixtures for rule and report tests.</summary>
internal static class TestScan
{
    public static ScanResult Load(string fixture)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture);
        var root = (Dictionary<string, object>)Json.Parse(File.ReadAllText(path));
        var scan = new ScanResult
        {
            MachineName = Facts.Str(root, "machineName"),
            StartedAt = DateTime.Parse(Facts.Str(root, "startedAt"), System.Globalization.CultureInfo.InvariantCulture),
            AppVersion = "0.1.0-test"
        };
        foreach (var s in Facts.List(root, "sections"))
            scan.Sections.Add(FromSectionObject(s));
        return scan;
    }

    /// <summary>Each argument is a check output line: {"section":"id","data":{...}}.</summary>
    public static ScanResult Of(params string[] sectionJson)
    {
        var scan = new ScanResult { MachineName = "PC1", StartedAt = new DateTime(2026, 12, 4, 15, 30, 0), AppVersion = "0.1.0-test" };
        foreach (var j in sectionJson) scan.Sections.Add(FromSectionObject(Json.Parse(j)));
        return scan;
    }

    private static SectionResult FromSectionObject(object s)
    {
        var id = Facts.Str(s, "section");
        var info = SectionCatalog.Find(id);
        return SectionResult.FromCheckOutput(Json.Serialize(s), info != null ? info.Title : id, 10);
    }

    /// <summary>Replaces one data value of one section (dotted path inside data) — for variations of the owner fixture.</summary>
    public static ScanResult With(this ScanResult scan, string section, string key, object value)
    {
        var parts = key.Split('.');
        object node = scan.Get(section).Data;
        for (int i = 0; i < parts.Length - 1; i++) node = ((Dictionary<string, object>)node)[parts[i]];
        ((Dictionary<string, object>)node)[parts[parts.Length - 1]] = value is string s && (s.StartsWith("[") || s.StartsWith("{")) ? Json.Parse(s) : value;
        return scan;
    }
}
