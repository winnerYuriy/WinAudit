using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Creates signed, PC-bound license files (used by the owner's license tool).</summary>
    public static class LicenseIssuer
    {
        public static ECParameters NewKeyPair()
        {
            using (var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256)) return ec.ExportParameters(true);
        }

        public static string PublicKeyText(ECParameters p)
        {
            return Convert.ToBase64String(p.Q.X.Concat(p.Q.Y).ToArray());
        }

        public static string Issue(string id, string name, DateTime issued, DateTime updatesUntil, byte[][] machineHashes,
                                   byte[] contentKey, ECParameters privateKey)
        {
            if (machineHashes == null || machineHashes.Length != 3) throw new ArgumentException("Потрібно три хеші заліза", "machineHashes");
            var keys = new Dictionary<string, object>();
            foreach (var pair in LicenseFormat.Pairs)
            {
                var a = machineHashes[pair[0] - '1'];
                var b = machineHashes[pair[1] - '1'];
                keys[pair] = Convert.ToBase64String(SecretBox.Encrypt(SecretBox.DeriveKek(a, b, id), contentKey));
            }
            var payload = new Dictionary<string, object>
            {
                { "v", 1 },
                { "id", id },
                { "name", name },
                { "issued", issued.ToString(LicenseFormat.DateFormat, CultureInfo.InvariantCulture) },
                { "updatesUntil", updatesUntil.ToString(LicenseFormat.DateFormat, CultureInfo.InvariantCulture) },
                { "hw", machineHashes.Select(h => (object)LicenseFormat.Verifier(h)).ToList() },
                { "keys", keys },
            };
            var json = Encoding.UTF8.GetBytes(Json.Serialize(payload));
            byte[] signature;
            using (var ec = ECDsa.Create(privateKey)) signature = ec.SignData(json, HashAlgorithmName.SHA256);
            return LicenseFormat.Begin + "\r\n" + Convert.ToBase64String(json) + "\r\n" + Convert.ToBase64String(signature) + "\r\n" + LicenseFormat.End + "\r\n";
        }
    }
}
