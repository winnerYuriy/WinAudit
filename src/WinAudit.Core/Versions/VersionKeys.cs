namespace WinAudit.Core
{
    /// <summary>The software version table: where Pro downloads it and the key its signature is checked with.</summary>
    public static class VersionKeys
    {
        /// <summary>base64(X ‖ Y) of the P-256 public key of the version table (not the license key);
        /// empty = version checks not configured in this build. The owner creates the pair with
        /// site/tools/versions-keygen.mjs (see README).</summary>
        public const string PublicKey = "1YuSart4u8XSij5LwsCxwZcuymmNRpfjvwjkUese/1vTt/tLPT678Ca+UoDCrQF/L6HIWcF87i58Tsk9JZJUhg==";

        public const string Url = "https://winaudit.pages.dev/versions.json";
    }
}
