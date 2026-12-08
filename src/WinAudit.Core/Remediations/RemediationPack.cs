using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>"How to fix" guides by finding id, stored encrypted with the content key (SecretBox of UTF-8 JSON).</summary>
    public sealed class RemediationPack
    {
        public static readonly RemediationPack Empty = new RemediationPack(new Dictionary<string, string>());

        private readonly Dictionary<string, string> _guides;

        private RemediationPack(Dictionary<string, string> guides) { _guides = guides; }

        public int Count { get { return _guides.Count; } }

        public string Get(string findingId)
        {
            string g;
            return findingId != null && _guides.TryGetValue(findingId, out g) ? g : null;
        }

        public static byte[] Build(IDictionary<string, string> guidesById, byte[] contentKey)
        {
            var obj = guidesById.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
            return SecretBox.Encrypt(contentKey, Encoding.UTF8.GetBytes(Json.Serialize(obj)));
        }

        /// <summary>Never throws: a missing, damaged or wrongly keyed pack opens as Empty.</summary>
        public static RemediationPack Open(byte[] box, byte[] contentKey)
        {
            var plain = SecretBox.Decrypt(contentKey, box);
            if (plain == null) return Empty;
            try
            {
                var root = Json.Parse(Encoding.UTF8.GetString(plain)) as Dictionary<string, object>;
                if (root == null) return Empty;
                return new RemediationPack(root.Where(kv => kv.Value is string).ToDictionary(kv => kv.Key, kv => (string)kv.Value));
            }
            catch (Exception) { return Empty; }
        }
    }
}
