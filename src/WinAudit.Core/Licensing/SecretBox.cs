using System;
using System.Security.Cryptography;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Authenticated encryption: IV(16) ‖ AES-256-CBC ciphertext ‖ HMAC-SHA256(IV ‖ ciphertext)(32).</summary>
    public static class SecretBox
    {
        private const int IvLength = 16;
        private const int MacLength = 32;

        public static byte[] NewKey()
        {
            var k = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(k);
            return k;
        }

        public static byte[] Encrypt(byte[] key32, byte[] plain)
        {
            if (key32 == null || key32.Length != 32) throw new ArgumentException("Потрібен ключ 32 байти", "key32");
            using (var aes = Aes.Create())
            {
                aes.Key = SubKey(key32, "enc");
                aes.GenerateIV();
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                byte[] cipher;
                using (var enc = aes.CreateEncryptor()) cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
                var box = new byte[IvLength + cipher.Length + MacLength];
                Buffer.BlockCopy(aes.IV, 0, box, 0, IvLength);
                Buffer.BlockCopy(cipher, 0, box, IvLength, cipher.Length);
                var mac = Mac(key32, box, IvLength + cipher.Length);
                Buffer.BlockCopy(mac, 0, box, IvLength + cipher.Length, MacLength);
                return box;
            }
        }

        /// <summary>Plain bytes, or null for a wrong key, damaged or truncated box. Never throws.</summary>
        public static byte[] Decrypt(byte[] key32, byte[] box)
        {
            if (key32 == null || key32.Length != 32 || box == null || box.Length < IvLength + 16 + MacLength) return null;
            try
            {
                int body = box.Length - MacLength;
                var expected = Mac(key32, box, body);
                int diff = 0;
                for (int i = 0; i < MacLength; i++) diff |= expected[i] ^ box[body + i];
                if (diff != 0) return null;
                using (var aes = Aes.Create())
                {
                    aes.Key = SubKey(key32, "enc");
                    var iv = new byte[IvLength];
                    Buffer.BlockCopy(box, 0, iv, 0, IvLength);
                    aes.IV = iv;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    using (var dec = aes.CreateDecryptor()) return dec.TransformFinalBlock(box, IvLength, body - IvLength);
                }
            }
            catch (CryptographicException) { return null; }
        }

        /// <summary>Key that wraps the content key for one pair of hardware hashes.</summary>
        public static byte[] DeriveKek(byte[] hashA, byte[] hashB, string licenseId)
        {
            var k = new byte[hashA.Length + hashB.Length];
            Buffer.BlockCopy(hashA, 0, k, 0, hashA.Length);
            Buffer.BlockCopy(hashB, 0, k, hashA.Length, hashB.Length);
            using (var h = new HMACSHA256(k)) return h.ComputeHash(Encoding.UTF8.GetBytes("WinAudit/kek/v1/" + licenseId));
        }

        private static byte[] SubKey(byte[] key32, string purpose)
        {
            using (var h = new HMACSHA256(key32)) return h.ComputeHash(Encoding.ASCII.GetBytes(purpose));
        }

        private static byte[] Mac(byte[] key32, byte[] data, int count)
        {
            using (var h = new HMACSHA256(SubKey(key32, "mac"))) return h.ComputeHash(data, 0, count);
        }
    }
}
