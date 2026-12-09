using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>A text looked up later, in the language of whatever it is formatted into.</summary>
    public sealed class TextRef
    {
        public readonly string Key;
        public readonly object[] Args;

        public TextRef(string key, params object[] args)
        {
            Key = key;
            Args = args ?? new object[0];
        }
    }

    /// <summary>All user-visible strings, from the embedded Texts.uk.json and Texts.en.json (flat key → text, {0} placeholders).</summary>
    public static class Texts
    {
        private static readonly Dictionary<string, Dictionary<string, string>> ByLang = new Dictionary<string, Dictionary<string, string>>
        {
            { LanguageChoice.Uk, Load(LanguageChoice.Uk) },
            { LanguageChoice.En, Load(LanguageChoice.En) },
        };

        private static Dictionary<string, string> Load(string lang)
        {
            using (var s = typeof(Texts).Assembly.GetManifestResourceStream("Texts." + lang + ".json"))
            {
                if (s == null) throw new InvalidOperationException("Missing embedded resource Texts." + lang + ".json");
                using (var r = new StreamReader(s, Encoding.UTF8))
                {
                    var d = Json.Parse(r.ReadToEnd()) as Dictionary<string, object>;
                    return d.ToDictionary(kv => kv.Key, kv => Convert.ToString(kv.Value, CultureInfo.InvariantCulture), StringComparer.Ordinal);
                }
            }
        }

        private static Dictionary<string, string> Table(string lang)
        {
            Dictionary<string, string> t;
            return lang != null && ByLang.TryGetValue(lang, out t) ? t : ByLang[LanguageChoice.Uk];
        }

        /// <summary>The template as written, or null.</summary>
        public static string Raw(string lang, string key)
        {
            string v;
            return key != null && Table(lang).TryGetValue(key, out v) ? v : null;
        }

        public static bool Has(string lang, string key) { return Raw(lang, key) != null; }

        public static IReadOnlyCollection<string> Keys(string lang) { return Table(lang).Keys.ToList(); }

        /// <summary>The text of a key in a language; a missing key comes back as the key itself, so a gap shows but never crashes.</summary>
        public static string Get(string lang, string key, params object[] args)
        {
            var template = Raw(lang, key);
            return template == null ? key : Format(lang, template, args);
        }

        /// <summary>A count with its noun: the key holds the forms split by '|' (uk: one|few|many, en: one|other), each with {0} for n.</summary>
        public static string Plural(string lang, string key, long n)
        {
            var forms = (Raw(lang, key) ?? key).Split('|');
            int i;
            if (lang == LanguageChoice.En) i = n == 1 ? 0 : 1;
            else
            {
                var form = Html.Plural(n, "0", "1", "2");
                i = form == "0" ? 0 : form == "1" ? 1 : 2;
            }
            return string.Format(CultureInfo.InvariantCulture, forms[Math.Min(i, forms.Length - 1)], n);
        }

        /// <summary>string.Format with the invariant culture; TextRef arguments are translated into the same language.</summary>
        public static string Format(string lang, string template, params object[] args)
        {
            if (args == null || args.Length == 0) return template;
            var resolved = args.Select(a => a is TextRef ? (object)Get(lang, ((TextRef)a).Key, ((TextRef)a).Args) : a).ToArray();
            return string.Format(CultureInfo.InvariantCulture, template, resolved);
        }
    }
}
