using System;
using System.IO;
using WinAudit.Core;

namespace WinAudit
{
    /// <summary>The license state of this PC: Lite until a valid license file for this hardware is found.</summary>
    internal static class LicenseService
    {
        public const string LiteMessage = "WinAudit Lite (безкоштовна версія)";

        private static LicenseCheck _current;
        private static byte[][] _hashes;
        private static string _hardwareError;
        private static bool _probed;
        private static RemediationPack _guides;

        public static LicenseCheck Current
        {
            get
            {
                if (_current == null) Reload();
                return _current;
            }
        }

        /// <summary>Code to send to the seller, or an explanation when the hardware cannot be identified.</summary>
        public static string MachineCodeText
        {
            get
            {
                Probe();
                return _hashes != null ? MachineCode.Format(_hashes) : _hardwareError;
            }
        }

        public static bool MachineCodeAvailable
        {
            get { Probe(); return _hashes != null; }
        }

        /// <summary>Reads the license file again (after "Завантажити файл ліцензії…").</summary>
        public static void Reload()
        {
            _guides = null;
            var text = LicenseStore.Load(AppInfo.AppDataDir, AppInfo.ExeDir);
            if (text == null)   // Lite: no need to query the hardware at start-up
            {
                _current = new LicenseCheck { Status = LicenseStatus.None, Message = LiteMessage };
                return;
            }
            _current = Check(text);
        }

        /// <summary>Checks a license file from disk against this PC without installing it.</summary>
        public static LicenseCheck Check(string text)
        {
            Probe();
            return LicenseValidator.Validate(text, _hashes, AppInfo.BuildDate, LicenseKeys.PublicKey, LicenseKeys.Revoked);
        }

        /// <summary>Guides decrypted with this license; Empty in Lite or when the build has no guide pack.</summary>
        public static RemediationPack Guides()
        {
            if (_guides != null) return _guides;
            var c = Current;
            if (!c.IsPro) return _guides = RemediationPack.Empty;
            using (var s = typeof(LicenseService).Assembly.GetManifestResourceStream("Remediations.bin"))
            {
                if (s == null) return _guides = RemediationPack.Empty;
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return _guides = RemediationPack.Open(ms.ToArray(), c.ContentKey);
                }
            }
        }

        private static void Probe()
        {
            if (_probed) return;
            _probed = true;
            try { _hashes = HardwareId.Hashes(HardwareProbe.Read()); }
            catch (InvalidOperationException ex) { _hashes = null; _hardwareError = ex.Message; }
        }
    }
}
