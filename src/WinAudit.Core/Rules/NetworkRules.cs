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

        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            var d = R.Data(scan, "network");
            if (d == null) yield break;

            // RDP
            if (Facts.Bool(d, "rdp.enabled") == true)
            {
                var rdp = Facts.Obj(d, "rdp");
                if (Facts.Bool(d, "rdp.nla") == true)
                    yield return R.F("net.rdp.enabled", Severity.Warning,
                        "Увімкнено віддалений робочий стіл",
                        "Зловмисник може намагатися підібрати пароль і керувати комп'ютером.",
                        "Вимкнути, якщо віддаленим доступом не користуєтеся; інакше — надійний пароль і доступ лише через VPN.",
                        "fDenyTSConnections=0, NLA=1, port " + Facts.Int(d, "rdp.port"), new object[] { rdp });
                else
                    yield return R.F("net.rdp.noNla", Severity.Critical,
                        "Віддалений робочий стіл увімкнений без додаткового захисту",
                        "Без перевірки на рівні мережі комп'ютер вразливий до атак ще до введення пароля.",
                        "Вимкнути віддалений робочий стіл або увімкнути перевірку автентичності на рівні мережі (NLA).",
                        "fDenyTSConnections=0, NLA=0, port " + Facts.Int(d, "rdp.port"), new object[] { rdp });
            }

            // SMB1
            var smb1 = Facts.Obj(d, "smb1");
            if (Facts.Bool(d, "smb1.server") == true || string.Equals(Facts.Str(d, "smb1.feature"), "Enabled", StringComparison.OrdinalIgnoreCase))
                yield return R.F("net.smb1", Severity.Critical,
                    "Увімкнено застарілий протокол спільного доступу SMB1",
                    "Через SMB1 поширювалися віруси-вимагачі (наприклад, WannaCry).",
                    "Вимкнути компонент «Підтримка спільного доступу до файлів SMB 1.0».",
                    "SMB1 server=" + Facts.Bool(d, "smb1.server") + ", feature=" + Facts.Str(d, "smb1.feature"), new object[] { smb1 });
            else
                yield return R.Ok("net.smb1.ok", "Застарілий протокол SMB1 вимкнений", "SMB1 disabled.");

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
                bool allowed = fw == null || hits.Any(l => rules.Any(r => RuleAllows(r, l)));
                var ports = string.Join(", ", hits.Select(l => Facts.Int(l, "port")).Distinct());
                yield return R.F("net.db.exposed", allowed ? Severity.Critical : Severity.Warning,
                    "База даних " + db.Name + " доступна з мережі",
                    allowed
                        ? "Брандмауер пропускає підключення до бази даних ззовні; її можуть зламати й викрасти або зашифрувати дані."
                        : "Зараз брандмауер, ймовірно, блокує підключення, але одне змінене правило відкриє базу даних для всієї мережі.",
                    "Налаштувати базу даних так, щоб вона приймала підключення лише з цього комп'ютера, або обмежити доступ правилом брандмауера.",
                    db.Name + " listens on all interfaces (port " + ports + ")" + (fw == null ? "; firewall section not available" : allowed ? "; an inbound allow rule matches" : "; no matching inbound allow rule"),
                    hits);
            }

            // Remote access tools
            foreach (var t in Facts.List(d, "remoteTools").Where(t => Facts.Bool(t, "service") == true && Facts.Bool(t, "autoStart") == true))
                yield return R.F("net.remoteTool", Severity.Warning,
                    "Програма віддаленого доступу " + Facts.Str(t, "name") + " працює постійно",
                    "Якщо пароль доступу слабкий або його дізнаються шахраї, вони зможуть керувати комп'ютером.",
                    "Вимкнути автозапуск або видалити програму, якщо постійний доступ не потрібен; встановити надійний пароль.",
                    Facts.Str(t, "name") + ": service installed, start=Auto", new[] { t });

            // VPN clients (informational)
            var procs = Facts.List(d, "listeners").Concat(Facts.List(d, "connections")).Select(x => Facts.Str(x, "process") ?? "").ToList();
            var vpns = Vpns.Where(v => procs.Any(p => p.StartsWith(v.Key, StringComparison.OrdinalIgnoreCase))).Select(v => v.Value).Distinct().ToList();
            if (vpns.Count > 0)
                yield return R.F("net.vpn", Severity.Info,
                    "Встановлено VPN-клієнт: " + string.Join(", ", vpns),
                    "VPN з'єднує комп'ютер з іншою мережею; учасники цієї мережі можуть бачити його як сусіда в локальній мережі.",
                    "Переконатися, що VPN потрібен і в мережі лише довірені учасники.",
                    "VPN processes: " + string.Join(", ", vpns));

            // Shares open to Everyone (excluding administrative X$ shares)
            var open = Facts.List(d, "shares").Where(s => Facts.Bool(s, "everyone") == true && !(Facts.Str(s, "name") ?? "").EndsWith("$", StringComparison.Ordinal)).ToList();
            if (open.Count > 0)
                yield return R.F("net.share.everyone", Severity.Warning,
                    "Спільні папки доступні всім користувачам мережі",
                    "Будь-хто в мережі (наприклад, у кафе чи готелі) може переглядати або змінювати ці файли.",
                    "Обмежити доступ до спільних папок конкретними користувачами або прибрати спільний доступ.",
                    "Shares granting Everyone: " + string.Join(", ", open.Select(s => Facts.Str(s, "name"))), open);

            if (Facts.Bool(d, "proxy.enabled") == true || !string.IsNullOrEmpty(Facts.Str(d, "proxy.pac")))
                yield return R.F("net.proxy", Severity.Info,
                    "Інтернет іде через проксі-сервер",
                    "Проксі бачить увесь трафік; якщо його не налаштовували ви — це може бути шпигунська програма.",
                    "Перевірити, хто і навіщо налаштував проксі.",
                    "ProxyEnable=" + Facts.Bool(d, "proxy.enabled") + ", server=" + Facts.Str(d, "proxy.server") + ", pac=" + Facts.Str(d, "proxy.pac"),
                    new object[] { Facts.Obj(d, "proxy") });

            if (Facts.Bool(d, "llmnrDisabled") != true)
                yield return R.F("net.llmnr", Severity.Info,
                    "Увімкнено застарілий спосіб пошуку комп'ютерів у мережі",
                    "У чужих мережах його використовують для перехоплення паролів.",
                    "Вимкнути LLMNR через групову політику.",
                    "LLMNR EnableMulticast not set to 0.");

            var nb = Facts.List(d, "netbios").Where(n => Facts.Int(n, "option") != 2).ToList();
            if (nb.Count > 0)
                yield return R.F("net.netbios", Severity.Info,
                    "Увімкнено застарілий протокол NetBIOS",
                    "Може використовуватися для перехоплення паролів у локальній мережі.",
                    "Вимкнути NetBIOS у властивостях мережевого адаптера, якщо він не потрібен.",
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

        private static bool PortInRange(string spec, string port)
        {
            var dash = spec.IndexOf('-');
            int lo, hi, p;
            return dash > 0 && int.TryParse(spec.Substring(0, dash), out lo) && int.TryParse(spec.Substring(dash + 1), out hi) &&
                   int.TryParse(port, out p) && p >= lo && p <= hi;
        }
    }
}
