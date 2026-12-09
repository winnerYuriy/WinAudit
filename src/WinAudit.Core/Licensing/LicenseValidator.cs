using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Checks a license file offline: signature, hardware (2 of 3), revocation, updates term.</summary>
    public static class LicenseValidator
    {
        public static LicenseCheck Validate(string text, byte[][] currentHashes, DateTime buildDate, string publicKeyText, ICollection<string> revoked,
                                            string lang = "uk")
        {
            if (string.IsNullOrWhiteSpace(publicKeyText))
                return Fail(LicenseStatus.NotConfigured, Texts.Get(lang, "license.notconfigured"));

            byte[] json, signature;
            LicenseData data;
            if (!TryRead(text, out json, out signature) || (data = ParseData(json)) == null)
                return Fail(LicenseStatus.Malformed, Texts.Get(lang, "license.malformed"));

            bool signed;
            try
            {
                using (var ec = LicenseFormat.PublicKey(publicKeyText)) signed = ec.VerifyData(json, signature, HashAlgorithmName.SHA256);
            }
            catch (Exception ex) when (ex is CryptographicException || ex is FormatException) { signed = false; }
            if (!signed) return Fail(LicenseStatus.BadSignature, Texts.Get(lang, "license.badsignature"));

            if (revoked != null && revoked.Contains(data.Id))
                return Fail(LicenseStatus.Revoked, Texts.Get(lang, "license.revoked"), data);

            var match = new bool[3];
            for (int i = 0; i < 3 && currentHashes != null && i < currentHashes.Length; i++)
                match[i] = currentHashes[i] != null && LicenseFormat.Verifier(currentHashes[i]) == data.Hw[i];
            byte[] contentKey = null;
            foreach (var pair in LicenseFormat.Pairs)
            {
                int a = pair[0] - '1', b = pair[1] - '1';
                string wrapped;
                if (!match[a] || !match[b] || !data.Keys.TryGetValue(pair, out wrapped)) continue;
                try { contentKey = SecretBox.Decrypt(SecretBox.DeriveKek(currentHashes[a], currentHashes[b], data.Id), Convert.FromBase64String(wrapped)); }
                catch (FormatException) { contentKey = null; }
                if (contentKey != null) break;
            }
            if (contentKey == null) return Fail(LicenseStatus.OtherMachine, Texts.Get(lang, "license.othermachine"), data);

            var until = data.UpdatesUntil.ToString(lang == LanguageChoice.En ? "d MMM yyyy" : "dd.MM.yyyy", CultureInfo.InvariantCulture);
            if (buildDate.Date > data.UpdatesUntil.Date)
                return Fail(LicenseStatus.UpdatesExpired, Texts.Get(lang, "license.updatesexpired", until), data);

            return new LicenseCheck { Status = LicenseStatus.Valid, Data = data, ContentKey = contentKey,
                                      Message = Texts.Get(lang, "license.valid", ProductInfo.ProName, data.Name, until) };
        }

        private static LicenseCheck Fail(LicenseStatus s, string message, LicenseData data = null)
        {
            return new LicenseCheck { Status = s, Message = message, Data = data };
        }

        /// <summary>Finds the armored block anywhere in the text (e-mail around it, any line endings, trailing spaces).</summary>
        private static bool TryRead(string text, out byte[] json, out byte[] signature)
        {
            json = signature = null;
            if (string.IsNullOrEmpty(text)) return false;
            var lines = text.Split('\n').Select(l => l.Trim()).ToList();
            int begin = lines.IndexOf(LicenseFormat.Begin), end = lines.IndexOf(LicenseFormat.End);
            if (begin < 0 || end < begin) return false;
            var body = lines.Skip(begin + 1).Take(end - begin - 1).Where(l => l.Length > 0).ToList();
            if (body.Count != 2) return false;
            try
            {
                json = Convert.FromBase64String(body[0]);
                signature = Convert.FromBase64String(body[1]);
                return true;
            }
            catch (FormatException) { return false; }
        }

        private static LicenseData ParseData(byte[] json)
        {
            try
            {
                var root = Json.Parse(Encoding.UTF8.GetString(json)) as Dictionary<string, object>;
                if (root == null || Facts.Int(root, "v") != 1) return null;
                var hw = Facts.List(root, "hw").OfType<string>().ToArray();
                var keys = Facts.Obj(root, "keys");
                var id = Facts.Str(root, "id");
                if (hw.Length != 3 || keys == null || string.IsNullOrEmpty(id)) return null;
                return new LicenseData
                {
                    Id = id,
                    Name = Facts.Str(root, "name") ?? "",
                    Issued = DateTime.ParseExact(Facts.Str(root, "issued"), LicenseFormat.DateFormat, CultureInfo.InvariantCulture),
                    UpdatesUntil = DateTime.ParseExact(Facts.Str(root, "updatesUntil"), LicenseFormat.DateFormat, CultureInfo.InvariantCulture),
                    Hw = hw,
                    Keys = keys.Where(k => k.Value is string).ToDictionary(k => k.Key, k => (string)k.Value),
                };
            }
            catch (Exception) { return null; }
        }
    }
}
