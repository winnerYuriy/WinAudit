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
        Assert.Contains("КомпСервіс", html);
        Assert.Contains("+380 00 000 0000", html);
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
    public void ClientReport_EscapesClientNameAndComment()
    {
        var html = ClientReportBuilder.Build(OwnerScanEvaluated(), Ctx(client: "<script>alert(1)</script>", comment: "a & b\nрядок 2"));
        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("a &amp; b<br>рядок 2", html);
        Assert.Contains("Коментар майстра", html);
    }

    [Fact]
    public void ClientReport_NoCommentSection_WhenEmpty() =>
        Assert.DoesNotContain("Коментар майстра", ClientReportBuilder.Build(OwnerScanEvaluated(), Ctx(comment: "  ")));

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
    public void ClientReport_LogoOnlyWhenSet()
    {
        var scan = OwnerScanEvaluated();
        Assert.Contains("<img src=\"data:image/png;base64,iVBORw0KGgo=\"", ClientReportBuilder.Build(scan, Ctx(logo: "iVBORw0KGgo=")));
        Assert.DoesNotContain("<img", ClientReportBuilder.Build(scan, Ctx()));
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
}
