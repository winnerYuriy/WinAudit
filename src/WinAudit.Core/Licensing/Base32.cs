using System;
using System.Collections.Generic;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Crockford base32: no I, L, O, U; decoding forgives case, dashes, spaces and O/I/L confusion.</summary>
    public static class Base32
    {
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        public static string Encode(byte[] data)
        {
            var sb = new StringBuilder((data.Length * 8 + 4) / 5);
            int buffer = 0, bits = 0;
            foreach (var b in data)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5)
                {
                    sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                    bits -= 5;
                }
            }
            if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
            return sb.ToString();
        }

        public static byte[] Decode(string text)
        {
            var result = new List<byte>();
            int buffer = 0, bits = 0;
            foreach (var raw in text ?? "")
            {
                if (raw == '-' || char.IsWhiteSpace(raw)) continue;
                var c = char.ToUpperInvariant(raw);
                if (c == 'O') c = '0';
                else if (c == 'I' || c == 'L') c = '1';
                var v = Alphabet.IndexOf(c);
                if (v < 0) throw new FormatException("Неприпустимий символ «" + raw + "»");
                buffer = ((buffer << 5) | v) & 0xFFFF;
                bits += 5;
                if (bits >= 8)
                {
                    result.Add((byte)(buffer >> (bits - 8)));
                    bits -= 8;
                }
            }
            return result.ToArray();
        }
    }
}
