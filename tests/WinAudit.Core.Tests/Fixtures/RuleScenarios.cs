using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using WinAudit.Core;
using Xunit;

/// <summary>
/// The rule tests evaluate their scenarios through here: each scenario is first evaluated in English and its
/// client texts checked for Cyrillic, then evaluated in Ukrainian for the test's own assertions.
/// </summary>
public static class RuleScenarios
{
    static readonly Regex Cyrillic = new Regex("[Ѐ-ӿ]");

    public static List<Finding> Eval(ScanResult s, DateTime now)
    {
        foreach (var f in RulesEngine.Evaluate(s, now, "en"))
        {
            var problem = EnglishProblem(f);
            Assert.True(problem == null, problem);
        }
        return RulesEngine.Evaluate(s, now);
    }

    /// <summary>Null when the finding's English client texts are English; otherwise what is wrong.
    /// Values the rule took from the scan (its text arguments) are cut out first: they are machine data.</summary>
    public static string EnglishProblem(Finding f)
    {
        if (string.IsNullOrEmpty(f.Client.Title)) return f.Id + ": no English title";
        foreach (var t in new[] { f.Client.Title, f.Client.Risk, f.Client.Action })
        {
            if (t == null) continue;
            var rest = WithoutData(t, f.TextArgs);
            if (Cyrillic.IsMatch(rest)) return f.Id + ": " + t;
        }
        return null;
    }

    static string WithoutData(string text, object[] args)
    {
        foreach (var a in Strings(args).OrderByDescending(x => x.Length))
            if (a.Length > 0) text = text.Replace(a, "");
        return text;
    }

    static IEnumerable<string> Strings(object[] args)
    {
        if (args == null) yield break;
        foreach (var a in args)
        {
            if (a is string s) yield return s;
            else if (a is TextRef r) foreach (var x in Strings(r.Args)) yield return x;
        }
    }
}
