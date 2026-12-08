using System;
using System.Collections.Generic;

namespace WinAudit.Core
{
    /// <summary>Contents of a license file (JSON v1).</summary>
    public sealed class LicenseData
    {
        public string Id;
        public string Name;
        public DateTime Issued;
        public DateTime UpdatesUntil;
        /// <summary>3 × base64(first 16 bytes of SHA-256("verify" ‖ hardware hash)), order: uuid, board, disk.</summary>
        public string[] Hw;
        /// <summary>"12", "13", "23" → base64 of the content key encrypted for that pair of hardware hashes.</summary>
        public Dictionary<string, string> Keys;
    }

    public enum LicenseStatus { None, Valid, NotConfigured, Malformed, BadSignature, OtherMachine, UpdatesExpired, Revoked }

    public sealed class LicenseCheck
    {
        public LicenseStatus Status;
        public LicenseData Data;
        public byte[] ContentKey;
        public string Message;
        public bool IsPro { get { return Status == LicenseStatus.Valid; } }
    }

    /// <summary>Values filled in after the owner runs "keygen" (see docs/licensing.md).</summary>
    public static class LicenseKeys
    {
        /// <summary>base64(X ‖ Y) of the P-256 public key; empty = licensing not configured in this build.</summary>
        public const string PublicKey = "6eS6b9VI4aPyMC4/rjMBe4KIrsTOrT3eZaNj6/bUCywNp22AnvAsCWtkd13L2QMPStspfbi8xCXIiK84b2s00w==";
        public static readonly string[] Revoked = new string[0];
    }

    internal static class LicenseFormat
    {
        public const string Begin = "-----BEGIN WINAUDIT LICENSE-----";
        public const string End = "-----END WINAUDIT LICENSE-----";
        public const string DateFormat = "yyyy-MM-dd";
        public static readonly string[] Pairs = { "12", "13", "23" };

        public static string Verifier(byte[] hash)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var input = new byte[6 + hash.Length];
                System.Text.Encoding.ASCII.GetBytes("verify", 0, 6, input, 0);
                Buffer.BlockCopy(hash, 0, input, 6, hash.Length);
                var full = sha.ComputeHash(input);
                var v = new byte[16];
                Array.Copy(full, v, 16);
                return Convert.ToBase64String(v);
            }
        }

        public static System.Security.Cryptography.ECDsa PublicKey(string text)
        {
            var raw = Convert.FromBase64String(text);
            if (raw.Length != 64) throw new FormatException("public key must be 64 bytes");
            var x = new byte[32];
            var y = new byte[32];
            Buffer.BlockCopy(raw, 0, x, 0, 32);
            Buffer.BlockCopy(raw, 32, y, 0, 32);
            return System.Security.Cryptography.ECDsa.Create(new System.Security.Cryptography.ECParameters
            {
                Curve = System.Security.Cryptography.ECCurve.NamedCurves.nistP256,
                Q = new System.Security.Cryptography.ECPoint { X = x, Y = y }
            });
        }
    }
}
