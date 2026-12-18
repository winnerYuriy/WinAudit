using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class NetworkRules : IRule
    {
        private sealed class Db
        {
            public string Name; public int Port; public string[] Processes;
            public Db(string name, int port, params string[] processes) { Name = name; Port = port; Processes = processes; }
        }

        private static readonly Db[] Databases =
        {
            new Db("Redis", 6379, "redis-server"),
            new Db("MongoDB", 27017, "mongod"),
            new Db("MySQL", 3306, "mysqld"),
            new Db("PostgreSQL", 5432, "postgres"),
            new Db("Firebird", 3050, "fbserver", "firebird"),
            new Db("Microsoft SQL Server", 1433, "sqlservr"),
            new Db("Memcached", 11211, "memcached"),
            new Db("Elasticsearch", 9200, "elasticsearch"),
        };

        private static readonly KeyValuePair<string, string>[] Vpns =
        {
            new KeyValuePair<string, string>("zerotier", "ZeroTier"),
            new KeyValuePair<string, string>("tailscale", "Tailscale"),
            new KeyValuePair<string, string>("wireguard", "WireGuard"),
            new KeyValuePair<string, string>("openvpn", "OpenVPN"),
            new KeyValuePair<string, string>("hamachi", "Hamachi"),
            new KeyValuePair<string, string>("radmin", "Radmin VPN"),
        };

        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "network");
            if (d == null) yield break;

            // RDP
            if (Facts.Bool(d, "rdp.enabled") == true)
            {
                var rdp = Facts.Obj(d, "rdp");
                if (Facts.Bool(d, "rdp.nla") == true)
                    yield return R.F("net.rdp.enabled", Severity.Warning,
                        "fDenyTSConnections=0, NLA=1, port " + Facts.Int(d, "rdp.port"), new object[] { rdp });
                else
                    yield return R.F("net.rdp.noNla", Severity.Critical,
                        "fDenyTSConnections=0, NLA=0, port " + Facts.Int(d, "rdp.port"), new object[] { rdp });
            }

            // SMB1
            var smb1 = Facts.Obj(d, "smb1");
            if (Facts.Bool(d, "smb1.server") == true || string.Equals(Facts.Str(d, "smb1.feature"), "Enabled", StringComparison.OrdinalIgnoreCase))
                yield return R.F("net.smb1", Severity.Critical,
                    "SMB1 server=" + Facts.Bool(d, "smb1.server") + ", feature=" + Facts.Str(d, "smb1.feature"), new object[] { smb1 });
            else
                yield return R.Ok("net.smb1.ok",
                    "SMB1 disabled.");

            // Databases listening on all interfaces
            var listeners = Facts.List(d, "listeners")
                .Where(l => { var a = Facts.Str(l, "address"); return a == "0.0.0.0" || a == "::"; }).ToList();
            var fw = R.Data(scan, "firewall");
            var rules = Facts.List(fw, "inboundAllowRules");
            foreach (var db in Databases)
            {
                var hits = listeners.Where(l => Facts.Int(l, "port") == db.Port ||
                                                db.Processes.Any(p => string.Equals(p, Facts.Str(l, "process"), StringComparison.OrdinalIgnoreCase))).ToList();
                if (hits.Count == 0) continue;
                var matching = fw == null ? new List<object>() : rules.Where(r => hits.Any(l => RuleAllows(r, l))).ToList();
                bool reachable = fw == null || matching.Any(r => !LocalOnly(Facts.Str(r, "remote")));
                bool localOnly = !reachable && matching.Count > 0;
                var ports = string.Join(", ", hits.Select(l => Facts.Int(l, "port")).Distinct());
                var textKey = reachable ? "net.db.exposed" : localOnly ? "net.db.exposed.local" : "net.db.exposed.blocked";
                yield return R.FK("net.db.exposed", textKey, reachable ? Severity.Critical : Severity.Warning,
                    db.Name + " listens on all interfaces (port " + ports + ")" + (fw == null ? "; firewall section not available"
                        : reachable ? "; an inbound allow rule matches" : localOnly ? "; inbound allow rules match, limited to the local network" : "; no matching inbound allow rule"),
                    hits, db.Name);
            }

            // Remote access tools
            foreach (var t in Facts.List(d, "remoteTools").Where(t => Facts.Bool(t, "service") == true && Facts.Bool(t, "autoStart") == true))
                yield return R.F("net.remoteTool", Severity.Warning,
                    Facts.Str(t, "name") + ": service installed, start=Auto", new[] { t }, Facts.Str(t, "name"));

            // VPN clients (informational)
            var procs = Facts.List(d, "listeners").Concat(Facts.List(d, "connections")).Select(x => Facts.Str(x, "process") ?? "").ToList();
            var vpns = Vpns.Where(v => procs.Any(p => p.StartsWith(v.Key, StringComparison.OrdinalIgnoreCase))).Select(v => v.Value).Distinct().ToList();
            if (vpns.Count > 0)
                yield return R.F("net.vpn", Severity.Info,
                    "VPN processes: " + string.Join(", ", vpns), null, string.Join(", ", vpns));

            // Shares open to Everyone (excluding administrative X$ shares)
            var open = Facts.List(d, "shares").Where(s => Facts.Bool(s, "everyone") == true && !(Facts.Str(s, "name") ?? "").EndsWith("$", StringComparison.Ordinal)).ToList();
            if (open.Count > 0)
                yield return R.F("net.share.everyone", Severity.Warning,
                    "Shares granting Everyone: " + string.Join(", ", open.Select(s => Facts.Str(s, "name"))), open);

            if (Facts.Bool(d, "proxy.enabled") == true || !string.IsNullOrEmpty(Facts.Str(d, "proxy.pac")))
                yield return R.F("net.proxy", Severity.Info,
                    "ProxyEnable=" + Facts.Bool(d, "proxy.enabled") + ", server=" + Facts.Str(d, "proxy.server") + ", pac=" + Facts.Str(d, "proxy.pac"), new object[] { Facts.Obj(d, "proxy") });

            if (Facts.Bool(d, "smbSigningRequired") == false)
                yield return R.F("net.smbSigning.off", Severity.Info,
                    "SMB server does not require signing.");

            var remote = new List<string>();
            if (R.Has(Facts.Str(d, "winrm"), "Running")) remote.Add(Texts.Get(lang, "common.service.winrm"));
            if (R.Has(Facts.Str(d, "remoteRegistry"), "Running")) remote.Add(Texts.Get(lang, "common.service.remoteRegistry"));
            if (remote.Count > 0)
                yield return R.F("net.remoteServices.running", Severity.Info,
                    "Running: winrm=" + Facts.Str(d, "winrm") + ", remoteRegistry=" + Facts.Str(d, "remoteRegistry"), null, R.Join(remote));

            if (Facts.Bool(d, "llmnrDisabled") != true)
                yield return R.F("net.llmnr", Severity.Info,
                    "LLMNR EnableMulticast not set to 0.");

            var nb = Facts.List(d, "netbios").Where(n => Facts.Int(n, "option") != 2).ToList();
            if (nb.Count > 0)
                yield return R.F("net.netbios", Severity.Info,
                    "NetBIOS not disabled on: " + string.Join(", ", nb.Select(n => Facts.Str(n, "adapter"))), nb);
        }

        private static bool RuleAllows(object rule, object listener)
        {
            var program = Facts.Str(rule, "program") ?? "";
            var port = Facts.Str(rule, "port") ?? "";
            var path = Facts.Str(listener, "path") ?? "";
            var lport = (Facts.Int(listener, "port") ?? -1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (program.Length > 0 && path.Length > 0 && string.Equals(program, path, StringComparison.OrdinalIgnoreCase)) return true;
            if (port.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Any(p => p == lport || PortInRange(p, lport))) return true;
            return string.Equals(program, "Any", StringComparison.OrdinalIgnoreCase) && string.Equals(port, "Any", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when a rule's remote addresses are all on the local network: LocalSubnet or private IPv4/IPv6 ranges.
        /// Missing data, "Any", keywords such as "Internet" and public addresses count as open.</summary>
        private static bool LocalOnly(string remote)
        {
            if (string.IsNullOrWhiteSpace(remote)) return false;
            var tokens = remote.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return tokens.Length > 0 && tokens.All(t => string.Equals(t, "LocalSubnet", StringComparison.OrdinalIgnoreCase) || PrivateRange(t));
        }

        private static bool PrivateRange(string token)
        {
            var bounds = token.Split('-');
            if (bounds.Length == 2) return PrivateBlock(bounds[0]) != 0 && BlockKey(bounds[0]) == BlockKey(bounds[1]);
            if (bounds.Length != 1) return false;
            var parts = token.Split('/');
            int block = PrivateBlock(parts[0]);
            if (block == 0 || parts.Length > 2) return false;
            if (parts.Length == 1) return true;
            int prefix;
            System.Net.IPAddress mask;
            if (!int.TryParse(parts[1], out prefix))
            {
                if (!System.Net.IPAddress.TryParse(parts[1], out mask)) return false;
                prefix = mask.GetAddressBytes().Sum(x => Convert.ToString(x, 2).Count(c => c == '1'));
            }
            return prefix >= block;   // the subnet must not reach outside its private block
        }

        /// <summary>The private block an address belongs to, e.g. "10" or "192.168"; null when not private.</summary>
        private static string BlockKey(string text)
        {
            int block = PrivateBlock(text);
            if (block == 0) return null;
            var b = System.Net.IPAddress.Parse(text.Trim()).GetAddressBytes();
            return block + ":" + b[0] + "." + (block >= 12 ? (block == 12 ? b[1] & 0xF0 : b[1]) : 0);
        }

        /// <summary>Prefix length of the private block that holds the address (10/8, 172.16/12, 192.168/16, fc00::/7, fe80::/10), or 0.</summary>
        private static int PrivateBlock(string text)
        {
            System.Net.IPAddress ip;
            if (!System.Net.IPAddress.TryParse(text.Trim(), out ip)) return 0;
            var b = ip.GetAddressBytes();
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                return b[0] == 10 ? 8 : b[0] == 172 && b[1] >= 16 && b[1] <= 31 ? 12 : b[0] == 192 && b[1] == 168 ? 16 : 0;
            return ip.IsIPv6LinkLocal ? 10 : (b[0] & 0xFE) == 0xFC ? 7 : 0;
        }

        private static bool PortInRange(string spec, string port)
        {
            var dash = spec.IndexOf('-');
            int lo, hi, p;
            return dash > 0 && int.TryParse(spec.Substring(0, dash), out lo) && int.TryParse(spec.Substring(dash + 1), out hi) &&
                   int.TryParse(port, out p) && p >= lo && p <= hi;
        }
    }
}
