using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace WinAudit.Core
{
    /// <summary>The code a user sends to get a license: "WA1-" + base32(3 × 8-byte hash + 2-byte checksum) in groups of 5.</summary>
    public static class MachineCode
    {
        public const string Prefix = "WA1";
        private const int HashBytes = 24;
        private const int CheckBytes = 2;

        public static string Format(byte[][] hashes)
        {
            if (hashes == null || hashes.Length != 3 || hashes.Any(h => h == null || h.Length != 8))
                throw new ArgumentException("Потрібно три хеші по 8 байт", "hashes");
            var payload = new byte[HashBytes + CheckBytes];
            for (int i = 0; i < 3; i++) Array.Copy(hashes[i], 0, payload, i * 8, 8);
            Array.Copy(Checksum(payload), 0, payload, HashBytes, CheckBytes);
            var text = Base32.Encode(payload);
            var groups = new List<string>();
            for (int i = 0; i < text.Length; i += 5) groups.Add(text.Substring(i, Math.Min(5, text.Length - i)));
            return Prefix + "-" + string.Join("-", groups);
        }

        public static bool TryParse(string code, out byte[][] hashes, out string error)
        {
            hashes = null;
            var t = (code ?? "").Trim().Replace("-", "").Replace(" ", "");
            if (!t.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                error = "Код комп'ютера має починатися з " + Prefix + "-";
                return false;
            }
            byte[] payload;
            try { payload = Base32.Decode(t.Substring(Prefix.Length)); }
            catch (FormatException ex) { error = "Код комп'ютера містить помилку: " + ex.Message; return false; }
            if (payload.Length != HashBytes + CheckBytes)
            {
                error = "Код комп'ютера неповний або задовгий";
                return false;
            }
            var check = Checksum(payload);
            if (payload[HashBytes] != check[0] || payload[HashBytes + 1] != check[1])
            {
                error = "Код комп'ютера введено з помилкою (не збігається контрольна сума)";
                return false;
            }
            hashes = new byte[3][];
            for (int i = 0; i < 3; i++)
            {
                hashes[i] = new byte[8];
                Array.Copy(payload, i * 8, hashes[i], 0, 8);
            }
            error = null;
            return true;
        }

        private static byte[] Checksum(byte[] payload)
        {
            using (var sha = SHA256.Create()) return sha.ComputeHash(payload, 0, HashBytes);
        }
    }
}
