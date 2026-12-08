using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using WinAudit.Core;
using Xunit;

public class ReportTests
{
    static ScanResult OwnerScanEvaluated()
    {
        var s = TestScan.Load("owner-pc.json");
        RulesEngine.Evaluate(s, new DateTime(2026, 12, 4));
        return s;
    }

    static ReportContext Ctx(string client = "Іваненко", string comment = null, string service = "КомпСервіс", string phone = "+380 00 000 0000",
                             bool anonymize = false, string logo = null) =>
        new ReportContext
        {
            ClientName = client,
            TechComment = comment,
            AppVersion = "0.1.0",
            AnonymizeMachine = anonymize,
            Settings = new AppSettings { ServiceName = service, TechnicianName = "Юрій", Phone = phone, Email = "a@b.c", Website = "example.com",
                                         LogoBase64 = logo ?? "", LogoMime = logo != null ? "image/png" : "" }
        };

    [Fact]
    public void ClientReport_OwnerPc_ShowsCriticalRatingAndContacts()
    {
        var html = ClientReportBuilder.Build(OwnerScanEvaluated(), Ctx());
        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("<html lang=\"uk\">", html);
        Assert.Contains("<meta charset=\"utf-8\">", html);
        Assert.Contains("class=\"rating critical\"", html);
        Assert.Contains("Критично", html);
        Assert.DoesNotContain("КомпСервіс", html);
        Assert.DoesNotContain("+380 00 000 0000", html);
        Assert.Contains("Що потребує уваги", html);
        Assert.Contains("Що в порядку", html);
        Assert.Contains("Чим загрожує", html);
        Assert.Contains("Що робити", html);
        Assert.Contains("04.12.2026 14:27", html);
        Assert.Contains("DESKTOP-OWNER", html);
        Assert.Contains("Звіт не гарантує відсутності шкідливих програм.", html);
        Assert.Contains("@media print", html);
        Assert.Matches(new Regex("Знайдено \\d+ критичн\\S* проблем\\S* і \\d+ попереджен"), html);
    }

    [Fact]
    public void ClientReport_CriticalCardsBeforeWarnings()
    {
        var html = ClientReportBuilder.Build(OwnerScanEvaluated(), Ctx());
        Assert.True(html.IndexOf("card critical", StringComparison.Ordinal) < html.IndexOf("card warning", StringComparison.Ordinal));
    }

    [Fact]
    public void Reports_IgnoreLegacyClientNameAndComment()
    {
        var c = Ctx(client: "<script>alert(1)</script>", comment: "коментар");
        foreach (var html in new[] { ClientReportBuilder.Build(OwnerScanEvaluated(), c), TechReportBuilder.Build(OwnerScanEvaluated(), c) })
        {
            Assert.DoesNotContain("alert(1)", html);
            Assert.DoesNotContain("коментар", html);
        }
    }

    [Fact]
    public void ClientReport_ExcludesInfoAndTechnicalDetail()
    {
        var scan = OwnerScanEvaluated();
        var html = ClientReportBuilder.Build(scan, Ctx());
        var info = scan.Sections.SelectMany(s => s.Findings).First(f => f.Id == "net.llmnr");
        Assert.DoesNotContain(info.Client.Title, html);
        Assert.DoesNotContain("net.llmnr", html);
        foreach (var f in scan.Sections.SelectMany(s => s.Findings))
            Assert.DoesNotContain(Html.Encode(f.Tech.Detail), html);
    }

    [Fact]
    public void ClientReport_FailedSectionListedAsNotChecked()
    {
        var scan = OwnerScanEvaluated();
        scan.Sections.Add(SectionResult.Failed("browsers", "Браузери", "Перевищено час очікування", 60000));
        scan.Sections.Remove(scan.Sections.First(s => s.Section == "browsers" && s.Ok));
        var html = ClientReportBuilder.Build(scan, Ctx());
        Assert.Contains("Не вдалося перевірити", html);
        Assert.Matches(new Regex("Не вдалося перевірити[\\s\\S]*Браузери"), html);
    }

    [Fact]
    public void ClientReport_GoodRating()
    {
        var scan = TestScan.Of("{\"section\":\"firewall\",\"data\":{\"profiles\":[{\"name\":\"Public\",\"enabled\":true,\"defaultInbound\":\"Block\"}],\"thirdPartyFirewalls\":[],\"inboundAllowRules\":[]}}");
        RulesEngine.Evaluate(scan, new DateTime(2026, 12, 4));
        var html = ClientReportBuilder.Build(scan, Ctx());
        Assert.Contains("class=\"rating good\"", html);
        Assert.Contains("Добре", html);
        Assert.DoesNotContain("Що потребує уваги", html);
    }

    [Fact]
    public void Reports_HaveNoExternalResources()
    {
        var scan = OwnerScanEvaluated();
        foreach (var h in new[] { ClientReportBuilder.Build(scan, Ctx(logo: "iVBORw0KGgo=")), TechReportBuilder.Build(scan, Ctx()) })
        {
            Assert.DoesNotContain("<script src", h);
            Assert.DoesNotContain("<link", h);
            Assert.DoesNotMatch(new Regex("url\\(\\s*['\"]?http"), h);
        }
    }

    [Fact]
    public void Reports_IgnoreLegacyServiceBranding()
    {
        var html = ClientReportBuilder.Build(OwnerScanEvaluated(), Ctx(logo: "iVBORw0KGgo="));
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("Юрій", html);
    }

    [Fact]
    public void Reports_AnonymizeMachineName()
    {
        var scan = OwnerScanEvaluated();
        foreach (var h in new[] { ClientReportBuilder.Build(scan, Ctx(anonymize: true)), TechReportBuilder.Build(scan, Ctx(anonymize: true)) })
        {
            Assert.DoesNotContain("DESKTOP-OWNER", h);
            Assert.Contains("ПК-****", h);
        }
    }

    [Fact]
    public void TechReport_ContainsIdsDetailsAndRawTables()
    {
        var tech = TechReportBuilder.Build(OwnerScanEvaluated(), Ctx());
        Assert.Contains("net.db.exposed", tech);
        Assert.Contains("net.llmnr", tech);
        Assert.Contains("<details", tech);
        Assert.Contains("<summary>Всі дані розділу</summary>", tech);
        Assert.DoesNotContain("Сирі", tech);
        Assert.Contains("redis-server", tech);
        Assert.Contains("listeners", tech);
        Assert.Contains("0.1.0", tech);
        Assert.Contains("class=\"rating critical\"", tech);
    }

    [Fact]
    public void TechReport_EncodesValuesFromSystem()
    {
        var scan = OwnerScanEvaluated().With("software", "programs", "[{\"name\":\"<b>x</b>\",\"version\":\"1\",\"publisher\":\"p\",\"installDate\":null}]");
        RulesEngine.Evaluate(scan, new DateTime(2026, 12, 4));
        var tech = TechReportBuilder.Build(scan, Ctx());
        Assert.DoesNotContain("<b>x</b>", tech);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", tech);
    }

    [Fact]
    public void TechReport_ShowsSectionErrors()
    {
        var scan = OwnerScanEvaluated();
        scan.Sections.Add(SectionResult.Failed("policies", "Політики реєстру", "Cmdlet <X> not found", 5));
        var tech = TechReportBuilder.Build(scan, Ctx());
        Assert.Contains("Cmdlet &lt;X&gt; not found", tech);
    }

    [Fact]
    public void Reports_FooterNamesWinAuditAndVersion()
    {
        var scan = OwnerScanEvaluated();
        foreach (var h in new[] { ClientReportBuilder.Build(scan, Ctx()), TechReportBuilder.Build(scan, Ctx()) })
            Assert.Contains("Створено WinAudit 0.1.0", h);
    }

    [Fact]
    public void Html_Encode()
    {
        Assert.Equal("&lt;a href=&quot;x&quot;&gt;&amp;&#39;", Html.Encode("<a href=\"x\">&'"));
        Assert.Equal("", Html.Encode(null));
    }

    [Fact]
    [Trait("Category", "Samples")]
    public void WriteSamples()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "samples");
        Directory.CreateDirectory(dir);
        var scan = OwnerScanEvaluated();
        File.WriteAllText(Path.Combine(dir, "client.html"), ClientReportBuilder.Build(scan, Ctx(comment: "Рекомендую замінити Office.\nПовторна перевірка через місяць.")));
        File.WriteAllText(Path.Combine(dir, "tech.html"), TechReportBuilder.Build(scan, Ctx()));
    }

    static string TechWithPolicies(string entries)
    {
        var s = TestScan.Load("owner-pc.json").With("policies", "entries", entries);
        RulesEngine.Evaluate(s, new DateTime(2026, 12, 4));
        return TechReportBuilder.Build(s, Ctx());
    }

    [Fact]
    public void TechReport_Policies_OtherPoliciesBlockExplainsKnownAndUnknown()
    {
        var tech = TechWithPolicies("[" +
            "{\"key\":\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Policies\\\\Microsoft\\\\TPM\",\"name\":\"OSManagedAuthLevel\",\"value\":\"5\"}," +
            "{\"key\":\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Microsoft\\\\Windows\\\\CurrentVersion\\\\Policies\\\\System\",\"name\":\"EnableLUA\",\"value\":\"0\"}," +
            "{\"key\":\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Microsoft\\\\Windows\\\\CurrentVersion\\\\Policies\\\\System\",\"name\":\"EnableCursorSuppression\",\"value\":\"1\"}," +
            "{\"key\":\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Policies\\\\Microsoft\\\\MSDeploy\\\\3\",\"name\":\"\",\"value\":\"\"}]");
        var start = tech.IndexOf("<summary>Інші політики (2)</summary>", StringComparison.Ordinal);
        Assert.True(start > 0, "other-policies block with 2 rows");
        var block = tech.Substring(start, tech.IndexOf("</details>", start, StringComparison.Ordinal) - start);
        Assert.Contains("OSManagedAuthLevel", block);
        Assert.Contains("невідома програмі політика", block);
        Assert.Contains("UAC вимкнено — див. розділ «Облікові записи»", block);
        Assert.DoesNotContain("EnableCursorSuppression", block);
        Assert.DoesNotContain("MSDeploy", block);
    }

    [Fact]
    public void TechReport_Policies_NoOtherBlockWhenAllExplainedByFindings()
    {
        var tech = TechWithPolicies("[{\"key\":\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Policies\\\\Microsoft\\\\Windows\\\\GameDVR\",\"name\":\"AllowGameDVR\",\"value\":\"0\"}]");
        Assert.Contains("Запис ігор (Game DVR) вимкнено", tech);
        Assert.DoesNotContain("Інші політики", tech);
    }

    [Fact]
    public void TechReport_RawData_HasExplanation() =>
        Assert.Contains("Усе, що зібрала перевірка, без обробки", TechReportBuilder.Build(OwnerScanEvaluated(), Ctx()));

    [Fact]
    public void TechReport_ShortValueColumnsDoNotWrap()
    {
        var tech = TechReportBuilder.Build(OwnerScanEvaluated(), Ctx());
        Assert.Contains("<th class=\"nw\">installDate</th>", tech);
        Assert.Contains("<td class=\"nw\">2025-08-03</td>", tech);
        Assert.Contains("<th class=\"nw\">version</th>", tech);
        Assert.Contains("<th>name</th>", tech);
        Assert.Contains(".nw{white-space:nowrap", tech);
    }

    static RemediationPack Pack(params string[] idAndGuide)
    {
        var key = SecretBox.NewKey();
        var d = new System.Collections.Generic.Dictionary<string, string>();
        for (int i = 0; i < idAndGuide.Length; i += 2) d[idAndGuide[i]] = idAndGuide[i + 1];
        return RemediationPack.Open(RemediationPack.Build(d, key), key);
    }

    static ReportContext Pro(RemediationPack guides = null) =>
        new ReportContext { AppVersion = "0.2.0", IsPro = true, LicensedTo = "Іваненко Юрій", Guides = guides ?? RemediationPack.Empty };

    static ReportContext Lite() => new ReportContext { AppVersion = "0.2.0" };

    [Fact]
    public void Short_Title() =>
        Assert.Contains("<h1>Короткий звіт про безпеку комп&#39;ютера</h1>", ClientReportBuilder.Build(OwnerScanEvaluated(), Lite()));

    [Fact]
    public void Short_Lite_HasTeaserWithContacts()
    {
        var html = ClientReportBuilder.Build(OwnerScanEvaluated(), Lite());
        Assert.Contains("Як виправити ці проблеми?", html);
        Assert.Contains("У WinAudit Pro — детальний звіт з покроковими інструкціями до кожної проблеми.", html);
        Assert.Contains(ProductInfo.PurchaseContacts, html);
        Assert.DoesNotContain("Покрокові інструкції «Як виправити» — у детальному звіті.", html);
    }

    [Fact]
    public void Short_Lite_NoProblems_NoTeaser()
    {
        var scan = TestScan.Of("{\"section\":\"firewall\",\"data\":{\"profiles\":[],\"thirdPartyFirewalls\":[],\"inboundAllowRules\":[]}}");
        RulesEngine.Evaluate(scan, new DateTime(2026, 12, 4));
        Assert.DoesNotContain(scan.Sections.SelectMany(x => x.Findings), f => f.Severity == Severity.Critical || f.Severity == Severity.Warning);
        Assert.DoesNotContain("Як виправити ці проблеми?", ClientReportBuilder.Build(scan, Lite()));
    }

    [Fact]
    public void Short_Pro_HasNoteNotTeaser()
    {
        var html = ClientReportBuilder.Build(OwnerScanEvaluated(), Pro());
        Assert.Contains("Покрокові інструкції «Як виправити» — у детальному звіті.", html);
        Assert.DoesNotContain("Як виправити ці проблеми?", html);
    }

    [Fact]
    public void Detailed_Title() =>
        Assert.Contains("<h1>Детальний звіт про безпеку комп&#39;ютера</h1>", TechReportBuilder.Build(OwnerScanEvaluated(), Pro()));

    [Fact]
    public void Detailed_GuideRenderedUnderFinding()
    {
        var scan = OwnerScanEvaluated();
        var id = scan.Sections.SelectMany(s => s.Findings).First(f => f.Severity == Severity.Critical).Id;
        var html = TechReportBuilder.Build(scan, Pro(Pack(id, "## Перед початком\n1. Створіть точку відновлення.")));
        var card = html.IndexOf("<code class=\"muted\">" + id + "</code>", StringComparison.Ordinal);
        Assert.True(card > 0);
        var fix = html.IndexOf("<details class=\"fix\" open><summary>Як виправити</summary>", card, StringComparison.Ordinal);
        var next = html.IndexOf("<article", card, StringComparison.Ordinal);
        Assert.True(fix > card && (next < 0 || fix < next), "fix block inside the finding card");
        Assert.Contains("<h4>Перед початком</h4>", html);
        Assert.Contains("function copyCmd", html);
    }

    [Fact]
    public void Detailed_NoGuide_ShowsMissingNote() =>
        Assert.Contains("Інструкцій для цієї знахідки ще немає.", TechReportBuilder.Build(OwnerScanEvaluated(), Pro()));

    [Fact]
    public void Detailed_Footer_Licensee() =>
        Assert.Contains("Ліцензія: Іваненко Юрій", TechReportBuilder.Build(OwnerScanEvaluated(), Pro()));

    [Fact]
    public void Reports_NoClientOrMasterWording()
    {
        var scan = OwnerScanEvaluated();
        foreach (var html in new[] { ClientReportBuilder.Build(scan, Ctx()), TechReportBuilder.Build(scan, Ctx()) })
        {
            Assert.DoesNotContain("майстр", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Клієнт:", html);
            Assert.DoesNotContain("для клієнта", html, StringComparison.OrdinalIgnoreCase);
        }
    }
}
