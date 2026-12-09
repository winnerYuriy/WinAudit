using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using WinAudit.Core;

namespace WinAudit.LicenseTool;

/// <summary>Owner-only tool: keygen, issue, verify, pack. Keys never leave the keys folder.</summary>
public static class Commands
{
    public const string ContentKeyEnv = "WINAUDIT_CONTENT_KEY";

    private const string Usage =
        "WinAudit.LicenseTool keygen [--keys <папка>]\n" +
        "WinAudit.LicenseTool issue --name \"Ім'я Прізвище\" --code <WA1-…> [--updates-until yyyy-MM-dd] [--out <файл>] [--force] [--keys <папка>]\n" +
        "WinAudit.LicenseTool verify <файл> [--code <WA1-…>] [--keys <папка>]\n" +
        "WinAudit.LicenseTool pack --src <папка> --out <файл> [--keys <папка>]   (ключ вмісту: --keys або змінна " + ContentKeyEnv + ")\n" +
        "Папка ключів за замовчуванням: %USERPROFILE%\\WinAudit-keys";

    public static int Run(string[] args, TextWriter output, DateTime today)
    {
        if (args.Length == 0) { output.WriteLine(Usage); return 2; }
        var opts = ParseOptions(args.Skip(1).ToArray(), out var positional);
        var keys = opts.TryGetValue("keys", out var k) ? k : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "WinAudit-keys");
        try
        {
            switch (args[0].ToLowerInvariant())
            {
                case "keygen": return Keygen(keys, output);
                case "issue": return Issue(keys, opts, output, today);
                case "verify": return Verify(keys, opts, positional, output, today);
                case "pack": return Pack(keys, opts, output);
                default: output.WriteLine(Usage); return 2;
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FormatException || ex is CryptographicException)
        {
            output.WriteLine("Помилка: " + ex.Message);
            return 1;
        }
    }

    private static int Keygen(string keys, TextWriter output)
    {
        var signing = Path.Combine(keys, "signing.json");
        if (File.Exists(signing))
        {
            output.WriteLine("Ключі вже існують у " + keys + ". Повторне створення зробить недійсними всі видані ліцензії, тому його заборонено.");
            return 1;
        }
        Directory.CreateDirectory(keys);
        var p = LicenseIssuer.NewKeyPair();
        File.WriteAllText(signing, Json.Serialize(new Dictionary<string, object>
        {
            { "d", Convert.ToBase64String(p.D) }, { "x", Convert.ToBase64String(p.Q.X) }, { "y", Convert.ToBase64String(p.Q.Y) },
        }));
        File.WriteAllText(Path.Combine(keys, "content.key"), Convert.ToBase64String(SecretBox.NewKey()));
        var pub = LicenseIssuer.PublicKeyText(p);
        File.WriteAllText(Path.Combine(keys, "public.txt"), pub);
        output.WriteLine("Ключі створено в " + keys);
        output.WriteLine("Відкритий ключ (вбудовується в програму, він не секретний):");
        output.WriteLine(pub);
        output.WriteLine("Зробіть резервну копію папки " + keys + ". Без неї нові ліцензії не прийме жодна випущена версія.");
        return 0;
    }

    /// <summary>Shown to the client in the app and in reports: no shell or markup characters (a stray "&gt;" from a command line).</summary>
    private static readonly System.Text.RegularExpressions.Regex ValidName =
        new System.Text.RegularExpressions.Regex(@"^[\p{L}\p{N}][\p{L}\p{N} .,'’ʼ()\-]*$");

    private static int Issue(string keys, Dictionary<string, string> o, TextWriter output, DateTime today)
    {
        if (!o.TryGetValue("name", out var name) || string.IsNullOrWhiteSpace(name) || !o.TryGetValue("code", out var code))
        {
            output.WriteLine(Usage);
            return 2;
        }
        if (!ValidName.IsMatch(name.Trim()))
        {
            output.WriteLine("Ім'я «" + name.Trim() + "» не підходить: можна лише літери, цифри, пробіли та знаки . , ' - ( ), і починатися воно має з літери чи цифри.");
            return 2;
        }
        if (!MachineCode.TryParse(code, out var hashes, out var error)) { output.WriteLine(error); return 2; }
        var journalPath = Path.Combine(keys, "licenses.csv");
        var journal = LicenseJournal.Read(journalPath);
        var recent = LicenseJournal.RecentIssue(journal, name, today);
        if (recent != null && !o.ContainsKey("force"))
        {
            output.WriteLine("Цьому користувачу вже видано ліцензію " + recent.Id + " " + recent.Issued.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
                             + ". Перевидача — раз на 6 місяців. Додайте --force, щоб видати все одно.");
            return 3;
        }
        var until = o.TryGetValue("updates-until", out var u)
            ? DateTime.ParseExact(u, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : today.Date.AddYears(1);
        var id = LicenseJournal.NextId(journal);
        var text = LicenseIssuer.Issue(id, name.Trim(), today.Date, until, hashes, ReadContentKey(keys), ReadSigningKey(keys));
        var outFile = o.TryGetValue("out", out var f) ? f : Path.Combine(Environment.CurrentDirectory, "license-" + id + ".key");
        File.WriteAllText(outFile, text);
        LicenseJournal.Append(journalPath, new JournalEntry { Id = id, Name = name.Trim(), MachineCode = code.Trim().ToUpperInvariant(), Issued = today.Date, UpdatesUntil = until });
        output.WriteLine("Видано ліцензію " + id + " для «" + name.Trim() + "», оновлення до " + until.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
        output.WriteLine("Файл: " + outFile);
        return 0;
    }

    private static int Verify(string keys, Dictionary<string, string> o, List<string> positional, TextWriter output, DateTime today)
    {
        if (positional.Count != 1) { output.WriteLine(Usage); return 2; }
        var text = File.ReadAllText(positional[0]);
        var pub = File.ReadAllText(Path.Combine(keys, "public.txt")).Trim();
        byte[][] hashes = null;
        if (o.TryGetValue("code", out var code) && !MachineCode.TryParse(code, out hashes, out var error)) { output.WriteLine(error); return 2; }
        var check = LicenseValidator.Validate(text, hashes, today, pub, LicenseKeys.Revoked);
        if (check.Data != null)
        {
            output.WriteLine("Номер: " + check.Data.Id);
            output.WriteLine("Ім'я: " + check.Data.Name);
            output.WriteLine("Видано: " + check.Data.Issued.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
            output.WriteLine("Оновлення до: " + check.Data.UpdatesUntil.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
        }
        if (hashes != null || check.Data == null) output.WriteLine(check.Message);
        else output.WriteLine("Підпис правильний. Щоб перевірити прив'язку, додайте --code.");
        return check.Data != null && (hashes == null || check.IsPro) ? 0 : 1;
    }

    private static int Pack(string keys, Dictionary<string, string> o, TextWriter output)
    {
        if (!o.TryGetValue("src", out var src) || !o.TryGetValue("out", out var outFile)) { output.WriteLine(Usage); return 2; }
        byte[] key = null;
        var env = Environment.GetEnvironmentVariable(ContentKeyEnv);
        if (!string.IsNullOrWhiteSpace(env)) key = Convert.FromBase64String(env.Trim());
        else if (File.Exists(Path.Combine(keys, "content.key"))) key = ReadContentKey(keys);
        if (key == null)
        {
            output.WriteLine("Ключ вмісту не задано — пакет інструкцій не створено.");
            return 0;
        }
        // remediations/uk/*.md and remediations/en/*.md; a language without a folder is simply absent.
        var guides = new Dictionary<string, string>(StringComparer.Ordinal);
        var counts = new List<string>();
        foreach (var lang in new[] { "uk", "en" })
        {
            var dirOf = Path.Combine(src, lang);
            var files = Directory.Exists(dirOf) ? Directory.GetFiles(dirOf, "*.md") : new string[0];
            foreach (var f in files) guides[RemediationPack.Key(lang, Path.GetFileNameWithoutExtension(f))] = File.ReadAllText(f);
            counts.Add(lang + ": " + files.Length);
        }
        var dir = Path.GetDirectoryName(Path.GetFullPath(outFile));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(outFile, RemediationPack.Build(guides, key));
        output.WriteLine("Пакет інструкцій: " + string.Join(", ", counts) + " → " + outFile);
        return 0;
    }

    private static byte[] ReadContentKey(string keys)
    {
        var key = Convert.FromBase64String(File.ReadAllText(Path.Combine(keys, "content.key")).Trim());
        if (key.Length != 32) throw new FormatException("content.key має містити 32 байти");
        return key;
    }

    private static ECParameters ReadSigningKey(string keys)
    {
        var root = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(keys, "signing.json")));
        return new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = Convert.FromBase64String(Facts.Str(root, "d")),
            Q = new ECPoint { X = Convert.FromBase64String(Facts.Str(root, "x")), Y = Convert.FromBase64String(Facts.Str(root, "y")) },
        };
    }

    private static Dictionary<string, string> ParseOptions(string[] args, out List<string> positional)
    {
        var o = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        positional = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) { positional.Add(args[i]); continue; }
            var name = args[i].Substring(2);
            if (name == "force") { o[name] = "true"; continue; }
            o[name] = i + 1 < args.Length ? args[++i] : "";
        }
        return o;
    }
}
