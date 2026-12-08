using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core
{
    /// <summary>How one registry policy value is treated.</summary>
    public enum PolicyKind
    {
        /// <summary>Weakens protection or is a sign of malware: becomes a finding of its group.</summary>
        Problem,
        /// <summary>Turns off a Windows feature or telemetry ("tweaker"): one Info finding lists them all.</summary>
        Tweak,
        /// <summary>Known and assessed in another section (UAC, Windows Update mode...): no finding here.</summary>
        Covered,
        /// <summary>Known policy at a value that changes nothing important.</summary>
        Default,
        /// <summary>Under SOFTWARE\Policies but not in the catalog.</summary>
        Unknown,
        /// <summary>Not in the catalog, under ...\CurrentVersion\Policies, where Windows keeps its own defaults.</summary>
        Standard,
        /// <summary>Empty default value of a key: nothing to show.</summary>
        Empty,
    }

    /// <summary>One collected policy value with its interpretation.</summary>
    public sealed class PolicyItem
    {
        public string Key;
        public string Name;
        public string Value;
        public PolicyKind Kind;
        /// <summary>Finding id for Problem items ("pol.defender.off"), otherwise null.</summary>
        public string Group;
        /// <summary>What the value means, in Ukrainian; null for Unknown/Standard/Empty.</summary>
        public string Meaning;
    }

    /// <summary>Finding produced for a group of Problem items.</summary>
    public sealed class PolicyGroup
    {
        public string Id;
        public Severity Severity;
        public string Title;
        public string Risk;
        public string Action;
    }

    /// <summary>Known policies of HKLM/HKCU\SOFTWARE\Policies and ...\CurrentVersion\Policies
    /// and what each value means for security.</summary>
    public static class PolicyCatalog
    {
        private const string Pol = @"SOFTWARE\Policies\Microsoft\";
        private const string Cvp = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\";

        private sealed class Def
        {
            public string Path;      // relative to the hive, e.g. SOFTWARE\Policies\Microsoft\Windows\GameDVR
            public string Name;      // value name; null = any value of the key
            public string[] Values;  // values that trigger Kind; null = any non-empty value
            public PolicyKind Kind;
            public string Group;
            public string Meaning;
        }

        public static readonly IReadOnlyList<PolicyGroup> Groups = new[]
        {
            new PolicyGroup { Id = "pol.tools.blocked", Severity = Severity.Critical,
                Title = "Заблоковано системні інструменти Windows",
                Risk = "Так роблять віруси, щоб їх не можна було знайти й зупинити: забороняють Диспетчер завдань, редактор реєстру, командний рядок. Виняток — ПК організації, де це налаштував адміністратор.",
                Action = "Якщо ПК не належить організації з адміністратором, перевірити його антивірусом і прибрати ці політики." },
            new PolicyGroup { Id = "pol.installer.elevated", Severity = Severity.Critical,
                Title = "Будь-яка програма встановлюється з правами адміністратора",
                Risk = "Політика AlwaysInstallElevated дає кожному інсталятору повні права без запиту UAC — цим користуються віруси, щоб захопити комп'ютер.",
                Action = "Вимкнути політику «Завжди встановлювати з підвищеними привілеями»." },
            new PolicyGroup { Id = "pol.defender.off", Severity = Severity.Warning,
                Title = "Захист Microsoft Defender вимкнено або послаблено через політику",
                Risk = "Так роблять активатори, «оптимізатори» й віруси. Антивірус захищає гірше або не захищає зовсім, а увімкнути його через «Параметри» не вийде.",
                Action = "З'ясувати, хто вимкнув захист, прибрати політики Defender і перевірити комп'ютер антивірусом." },
            new PolicyGroup { Id = "pol.smartscreen.off", Severity = Severity.Warning,
                Title = "SmartScreen вимкнено через політику",
                Risk = "Windows і браузер не попереджатимуть про шкідливі файли й шахрайські сайти.",
                Action = "Прибрати політику, що вимикає SmartScreen." },
            new PolicyGroup { Id = "pol.updates.off", Severity = Severity.Warning,
                Title = "Оновлення Windows вимкнено через політику",
                Risk = "Без оновлень безпеки діри в Windows залишаються відкритими.",
                Action = "Прибрати політики, що вимикають Windows Update, і встановити оновлення." },
            new PolicyGroup { Id = "pol.updates.wsus", Severity = Severity.Warning,
                Title = "Оновлення беруться не з серверів Microsoft",
                Risk = "Windows шукає оновлення на окремому сервері (WSUS). В організації це нормально, а на домашньому ПК так блокують оновлення.",
                Action = "Якщо ПК не належить організації, прибрати політику WUServer, щоб оновлення йшли від Microsoft." },
            new PolicyGroup { Id = "pol.firewall.off", Severity = Severity.Warning,
                Title = "Брандмауер вимкнено через політику",
                Risk = "Комп'ютер доступний з мережі без фільтрації, а увімкнути брандмауер звичайним способом не вийде.",
                Action = "Прибрати політику, що вимикає брандмауер Windows." },
            new PolicyGroup { Id = "pol.restore.off", Severity = Severity.Warning,
                Title = "Точки відновлення заборонено через політику",
                Risk = "Після збою чи вірусу систему не вдасться відкотити. Програми-вимагачі часто вимикають відновлення.",
                Action = "Прибрати політику, що вимикає захист системи, і створити точку відновлення." },
            new PolicyGroup { Id = "pol.user.restricted", Severity = Severity.Warning,
                Title = "Користувачу заборонено частину налаштувань Windows",
                Risk = "Заборону панелі керування чи вікна «Виконати» ставлять адміністратори організацій, але також віруси, щоб їх важче було прибрати.",
                Action = "Якщо ПК не належить організації, з'ясувати, звідки ці обмеження, і прибрати їх." },
            new PolicyGroup { Id = "pol.remote.weak", Severity = Severity.Warning,
                Title = "Послаблено захист віддаленого доступу",
                Risk = "Зловмиснику простіше підключитися до комп'ютера по мережі або вкраденим паролем.",
                Action = "Повернути стандартні значення цих політик." },
        };

        private static readonly Def[] Defs = Build();

        private static Def[] Build()
        {
            var d = new List<Def>();
            Action<string, string, string, PolicyKind, string, string> add = (path, name, values, kind, group, meaning) =>
                d.Add(new Def { Path = path, Name = name, Values = values == null ? null : values.Split('|'), Kind = kind, Group = group, Meaning = meaning });
            const PolicyKind P = PolicyKind.Problem, T = PolicyKind.Tweak, C = PolicyKind.Covered;

            // Signs of malware / blocked system tools
            add(Cvp + "System", "DisableTaskMgr", "1", P, "pol.tools.blocked", "Диспетчер завдань заборонено");
            add(Cvp + "System", "DisableRegistryTools", "1|2", P, "pol.tools.blocked", "Редактор реєстру заборонено");
            add(Pol + @"Windows\System", "DisableCMD", "1|2", P, "pol.tools.blocked", "Командний рядок заборонено");
            add(Cvp + "Explorer", "NoFolderOptions", "1", P, "pol.tools.blocked", "Заборонено «Параметри папок» (не можна показати приховані файли й розширення)");
            add(Cvp + "Explorer", "NoControlPanel", "1", P, "pol.user.restricted", "Панель керування й «Параметри» заборонено");
            add(Cvp + "Explorer", "NoRun", "1", P, "pol.user.restricted", "Вікно «Виконати» (Win+R) заборонено");
            add(Cvp + "Explorer", "DisallowRun", "1", P, "pol.user.restricted", "Заборонено запуск вибраних програм");
            add(Cvp + "System", "DisableChangePassword", "1", P, "pol.user.restricted", "Заборонено змінювати пароль");
            add(Cvp + "System", "DisableLockWorkstation", "1", P, "pol.user.restricted", "Заборонено блокувати комп'ютер");
            add(Pol + @"Windows\Installer", "AlwaysInstallElevated", "1", P, "pol.installer.elevated", "Інсталятори завжди отримують права адміністратора");

            // Microsoft Defender
            add(Pol + "Windows Defender", "DisableAntiSpyware", "1", P, "pol.defender.off", "Microsoft Defender вимкнено");
            add(Pol + "Windows Defender", "DisableAntiVirus", "1", P, "pol.defender.off", "Антивірус Microsoft Defender вимкнено");
            add(Pol + "Windows Defender", "DisableRoutinelyTakingAction", "1", P, "pol.defender.off", "Defender не знешкоджує знайдені загрози автоматично");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableRealtimeMonitoring", "1", P, "pol.defender.off", "Захист Microsoft Defender у реальному часі вимкнено");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableBehaviorMonitoring", "1", P, "pol.defender.off", "Стеження Defender за поведінкою програм вимкнено");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableOnAccessProtection", "1", P, "pol.defender.off", "Перевірка файлів Defender під час відкриття вимкнена");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableIOAVProtection", "1", P, "pol.defender.off", "Перевірка завантажених файлів і вкладень Defender вимкнена");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableScanOnRealtimeEnable", "1", P, "pol.defender.off", "Перевірка процесів Defender під час запуску вимкнена");
            add(Pol + @"Windows Defender\Spynet", "SpynetReporting", "0", P, "pol.defender.off", "Хмарний захист Microsoft Defender вимкнено");
            add(Pol + @"Windows Defender\Spynet", "SubmitSamplesConsent", "2", T, null, "Defender не надсилає зразки підозрілих файлів у Microsoft");
            add(Pol + @"Windows Defender Security Center\Virus and threat protection", "UILockdown", "1", P, "pol.defender.off", "Розділ «Захист від вірусів і загроз» приховано від користувача");
            add(Pol + @"Windows Defender Security Center\Notifications", "DisableNotifications", "1", T, null, "Сповіщення Безпеки Windows вимкнено");
            add(Pol + @"Windows Defender\Exclusions\Paths", null, null, C, null, "Виключення антивірусу — див. розділ «Захист і антивірус»");
            add(Pol + @"Windows Defender\Exclusions\Processes", null, null, C, null, "Виключення антивірусу — див. розділ «Захист і антивірус»");
            add(Pol + @"Windows Defender\Exclusions\Extensions", null, null, C, null, "Виключення антивірусу — див. розділ «Захист і антивірус»");

            // SmartScreen
            add(Pol + @"Windows\System", "EnableSmartScreen", "0", P, "pol.smartscreen.off", "SmartScreen у Windows вимкнено");
            add(Pol + "Edge", "SmartScreenEnabled", "0", P, "pol.smartscreen.off", "SmartScreen у браузері Edge вимкнено");
            add(Pol + @"MicrosoftEdge\PhishingFilter", "EnabledV9", "0", P, "pol.smartscreen.off", "Фільтр шахрайських сайтів у Edge вимкнено");

            // Windows Update
            add(Pol + @"Windows\WindowsUpdate\AU", "NoAutoUpdate", "1", P, "pol.updates.off", "Автоматичні оновлення вимкнено");
            add(Pol + @"Windows\WindowsUpdate", "DisableWindowsUpdateAccess", "1", P, "pol.updates.off", "Доступ до Windows Update заборонено");
            add(Pol + @"Windows\WindowsUpdate", "DoNotConnectToWindowsUpdateInternetLocations", "1", P, "pol.updates.off", "Заборонено звертатися до серверів оновлень Microsoft");
            add(Pol + @"Windows\WindowsUpdate", "SetDisableUXWUAccess", "1", P, "pol.updates.off", "Кнопки Windows Update приховано від користувача");
            add(Pol + @"Windows\WindowsUpdate", "WUServer", null, P, "pol.updates.wsus", "Оновлення беруться з сервера, вказаного в значенні");
            add(Pol + @"Windows\WindowsUpdate\AU", "UseWUServer", "1", C, null, "Використовується сервер оновлень WUServer (див. вище)");
            add(Pol + @"Windows\WindowsUpdate\AU", "AUOptions", null, C, null, "Режим автоматичних оновлень — див. розділ «Оновлення Windows»");
            add(Pol + @"Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", "1", T, null, "Драйвери не оновлюються через Windows Update");
            add(Pol + @"Windows\WindowsUpdate", "TargetReleaseVersion", "1", T, null, "Версію Windows зафіксовано: великі оновлення не встановлюються");
            add(Pol + @"Windows\WindowsUpdate", "TargetReleaseVersionInfo", null, T, null, "Зафіксована версія Windows");
            add(Pol + @"Windows\WindowsUpdate", "ProductVersion", null, T, null, "Зафіксована редакція Windows (10 або 11)");
            add(Pol + @"Windows\WindowsUpdate", "DeferFeatureUpdates", "1", T, null, "Великі оновлення Windows відкладено");
            add(Pol + @"Windows\DeliveryOptimization", "DODownloadMode", "0|99|100", T, null, "Оновлення завантажуються без обміну з іншими ПК");

            // Firewall
            foreach (var profile in new[] { "DomainProfile", "StandardProfile", "PublicProfile" })
                add(Pol + @"WindowsFirewall\" + profile, "EnableFirewall", "0", P, "pol.firewall.off", "Брандмауер вимкнено (" + ProfileName(profile) + ")");

            // System restore
            add(@"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore", "DisableSR", "1", P, "pol.restore.off", "Точки відновлення вимкнено");
            add(@"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore", "DisableConfig", "1", P, "pol.restore.off", "Налаштування захисту системи заборонено");

            // Remote access
            add(@"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services", "UserAuthentication", "0", P, "pol.remote.weak", "Для віддаленого робочого столу вимкнено перевірку на рівні мережі (NLA)");
            add(Cvp + "System", "LocalAccountTokenFilterPolicy", "1", P, "pol.remote.weak", "Локальні адміністратори мають повні права й при підключенні по мережі");
            add(@"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services", "fDenyTSConnections", null, C, null, "Віддалений робочий стіл — див. розділ «Мережа та віддалений доступ»");

            // Assessed in other sections
            add(Cvp + "System", "EnableLUA", "0", C, null, "UAC вимкнено — див. розділ «Облікові записи»");
            add(Cvp + "System", "ConsentPromptBehaviorAdmin", "0", C, null, "UAC не питає адміністратора — див. розділ «Облікові записи»");
            add(Cvp + "Explorer", "NoDriveTypeAutoRun", null, C, null, "Автозапуск з дисків і флешок — див. розділ «Захист системи»");
            add(Pol + @"Google\Chrome\ExtensionInstallForcelist", null, null, C, null, "Примусово встановлене розширення — див. розділ «Браузери»");
            add(Pol + @"Edge\ExtensionInstallForcelist", null, null, C, null, "Примусово встановлене розширення — див. розділ «Браузери»");
            add(@"SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist", null, null, C, null, "Примусово встановлене розширення — див. розділ «Браузери»");

            // Tweaks: features, AI, telemetry, ads
            add(Pol + @"Windows\WindowsAI", "DisableAIDataAnalysis", "1", T, null, "Recall (знімки екрана для пошуку ШІ) вимкнено");
            add(Pol + @"Windows\WindowsAI", "AllowRecallEnablement", "0", T, null, "Recall заборонено вмикати");
            add(Pol + @"Windows\WindowsAI", "TurnOffSavingSnapshots", "1", T, null, "Знімки екрана для Recall не зберігаються");
            add(Pol + @"Windows\WindowsAI", "DisableClickToDo", "1", T, null, "Функцію ШІ «Click to Do» вимкнено");
            add(Pol + @"Windows\WindowsAI", "DisableSettingsAgent", "1", T, null, "Помічника ШІ в «Параметрах» вимкнено");
            add(Pol + @"Windows\WindowsCopilot", "TurnOffWindowsCopilot", "1", T, null, "Copilot вимкнено");
            add(Pol + @"Windows\Windows Search", "AllowCortana", "0", T, null, "Cortana вимкнено");
            add(Pol + @"Windows\Windows Search", "DisableWebSearch", "1", T, null, "Пошук в інтернеті з меню «Пуск» вимкнено");
            add(Pol + @"Windows\Windows Search", "ConnectedSearchUseWeb", "0", T, null, "Пошук в інтернеті з меню «Пуск» вимкнено");
            add(Pol + @"Windows\Windows Search", "AllowSearchToUseLocation", "0", T, null, "Пошук не використовує місцезнаходження");
            add(Pol + @"Windows\Explorer", "HideRecommendedSection", "1", T, null, "Розділ «Рекомендовані» в меню «Пуск» приховано");
            add(Pol + @"Windows\Explorer", "DisableSearchBoxSuggestions", "1", T, null, "Підказки в рядку пошуку вимкнено");
            add(Pol + @"Windows\Explorer", "DisableNotificationCenter", "1", T, null, "Центр сповіщень вимкнено");
            add(Pol + @"Windows\GameDVR", "AllowGameDVR", "0", T, null, "Запис ігор (Game DVR) вимкнено");
            add(Pol + @"Windows\DataCollection", "AllowTelemetry", "0|1", T, null, "Телеметрію Windows зменшено до мінімуму");
            add(Pol + @"Windows\AdvertisingInfo", "DisabledByGroupPolicy", "1", T, null, "Рекламний ідентифікатор вимкнено");
            add(Pol + @"Windows\CloudContent", "DisableWindowsConsumerFeatures", "1", T, null, "Автоматичне встановлення рекламованих програм вимкнено");
            add(Pol + @"Windows\CloudContent", "DisableSoftLanding", "1", T, null, "Поради й підказки Windows вимкнено");
            add(Pol + @"Windows\CloudContent", "DisableCloudOptimizedContent", "1", T, null, "Рекламний вміст Windows вимкнено");
            add(Pol + @"Windows\CloudContent", "DisableWindowsSpotlightFeatures", "1", T, null, "Windows: цікаве (Spotlight) вимкнено");
            add(Pol + @"Windows\OneDrive", "DisableFileSyncNGSC", "1", T, null, "OneDrive вимкнено");
            add(Pol + @"Windows\System", "EnableActivityFeed", "0", T, null, "Журнал дій користувача вимкнено");
            add(Pol + @"Windows\System", "PublishUserActivities", "0", T, null, "Журнал дій користувача не ведеться");
            add(Pol + @"Windows\System", "UploadUserActivities", "0", T, null, "Журнал дій не надсилається в Microsoft");
            add(Pol + @"Windows\System", "AllowClipboardHistory", "0", T, null, "Журнал буфера обміну вимкнено");
            add(Pol + @"Windows\Windows Feeds", "EnableFeeds", "0", T, null, "Віджет «Новини й інтереси» вимкнено");
            add(Pol + "Dsh", "AllowNewsAndInterests", "0", T, null, "Віджети вимкнено");
            add(Pol + @"Windows\Windows Chat", "ChatIcon", "3", T, null, "Значок чату Teams на панелі завдань приховано");
            add(Pol + @"Windows\PowerShell", "EnableScripts", "1", T, null, "Політику запуску скриптів PowerShell задано політикою");
            add(Cvp + "System", "PromptOnSecureDesktop", "0", T, null, "Запит UAC з'являється без затемнення екрана");

            return d.ToArray();
        }

        private static string ProfileName(string profile)
        {
            switch (profile)
            {
                case "DomainProfile": return "доменна мережа";
                case "StandardProfile": return "приватна мережа";
                default: return "загальнодоступна мережа";
            }
        }

        public static PolicyGroup Group(string id)
        {
            return Groups.FirstOrDefault(g => g.Id == id);
        }

        /// <summary>Interprets the "entries" list of the policies section, in the same order.</summary>
        public static List<PolicyItem> Classify(IEnumerable<object> entries)
        {
            var result = new List<PolicyItem>();
            foreach (var e in entries)
            {
                var item = new PolicyItem
                {
                    Key = Facts.Str(e, "key") ?? "",
                    Name = Facts.Str(e, "name") ?? "",
                    Value = Facts.Str(e, "value") ?? "",
                };
                var rel = Relative(item.Key);
                if (item.Name.Length == 0 && item.Value.Length == 0) item.Kind = PolicyKind.Empty;
                else
                {
                    var def = Defs.FirstOrDefault(x => string.Equals(x.Path, rel, StringComparison.OrdinalIgnoreCase)
                        && (x.Name == null || string.Equals(x.Name, item.Name, StringComparison.OrdinalIgnoreCase)));
                    if (def == null)
                        item.Kind = rel.StartsWith(Cvp, StringComparison.OrdinalIgnoreCase) ? PolicyKind.Standard : PolicyKind.Unknown;
                    else if (def.Values == null ? item.Value.Trim().Length > 0 : def.Values.Contains(item.Value.Trim()))
                    {
                        item.Kind = def.Kind;
                        item.Group = def.Kind == PolicyKind.Problem ? def.Group : null;
                        item.Meaning = def.Meaning;
                    }
                    else
                    {
                        item.Kind = PolicyKind.Default;
                        item.Meaning = "Звичайне значення, на безпеку не впливає";
                    }
                }
                result.Add(item);
            }
            return result;
        }

        /// <summary>"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\..." → "SOFTWARE\Policies\...".</summary>
        private static string Relative(string key)
        {
            var i = key.IndexOf('\\');
            return i >= 0 ? key.Substring(i + 1) : key;
        }

        /// <summary>Row for a findings evidence table.</summary>
        public static Dictionary<string, object> Row(PolicyItem i)
        {
            return new Dictionary<string, object>
            {
                { "що означає", i.Meaning },
                { "параметр", i.Name },
                { "значення", i.Value },
                { "розділ реєстру", i.Key },
            };
        }
    }
}
