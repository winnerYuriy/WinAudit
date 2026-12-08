using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Raw hardware identifiers read on the PC (never stored or shown, only hashed).</summary>
    public sealed class HardwareComponents
    {
        public string SmbiosUuid;
        public string BoardSerial;
        public string DiskSerial;
        public string MacAddress;
    }

    /// <summary>Turns hardware identifiers into three stable 8-byte hashes: uuid, board, disk.
    /// Placeholder values ("To be filled by O.E.M." and the like) are replaced by the MAC address.</summary>
    public static class HardwareId
    {
        private static readonly string[] Placeholders =
        {
            "NONE", "0", "N/A", "NA", "NULL", "UNKNOWN", "DEFAULT", "TBD",
            "03000200-0400-0500-0006-000700080009",
        };

        private static readonly string[] PlaceholderParts =
        {
            "O.E.M", "SERIAL NUMBER", "DEFAULT STRING", "NOT APPLICABLE", "NOT SPECIFIED", "NOT AVAILABLE",
        };

        public static bool IsPlaceholder(string value)
        {
            var v = Normalize(value);
            if (v.Length == 0) return true;
            if (Placeholders.Contains(v)) return true;
            if (PlaceholderParts.Any(p => v.Contains(p.Replace(" ", "")))) return true;
            var chars = v.Replace("-", "");
            return chars.Length > 0 && chars.All(c => c == chars[0]);
        }

        public static byte[][] Hashes(HardwareComponents c)
        {
            var named = new[] { new[] { "uuid", c.SmbiosUuid }, new[] { "board", c.BoardSerial }, new[] { "disk", c.DiskSerial } };
            bool macOk = !IsPlaceholder(c.MacAddress);
            int real = named.Count(n => !IsPlaceholder(n[1])) + (macOk ? 1 : 0);
            if (real < 2) throw new InvalidOperationException("Не вдалося визначити залізо цього комп'ютера");

            var result = new byte[3][];
            int replaced = 0;
            for (int i = 0; i < 3; i++)
            {
                if (!IsPlaceholder(named[i][1])) { result[i] = Hash(named[i][0], named[i][1]); continue; }
                replaced++;
                result[i] = macOk ? Hash(replaced == 1 ? "mac" : "mac2", c.MacAddress) : Hash("missing" + i, "");
            }
            return result;
        }

        private static string Normalize(string value)
        {
            if (value == null) return "";
            var sb = new StringBuilder(value.Length);
            foreach (var ch in value.Trim()) if (!char.IsWhiteSpace(ch)) sb.Append(char.ToUpperInvariant(ch));
            return sb.ToString();
        }

        private static byte[] Hash(string name, string value)
        {
            using (var sha = SHA256.Create())
            {
                var full = sha.ComputeHash(Encoding.UTF8.GetBytes("WinAudit/hw/v1/" + name + ":" + Normalize(value)));
                var h = new byte[8];
                Array.Copy(full, h, 8);
                return h;
            }
        }
    }
}
