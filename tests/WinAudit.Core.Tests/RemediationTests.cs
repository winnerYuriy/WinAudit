using System.Collections.Generic;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class RemediationTests
{
    static readonly byte[] Key = SecretBox.NewKey();
    static readonly Dictionary<string, string> Guides = new Dictionary<string, string>
    {
        { "uk/net.smb1", "## Що це означає\nSMB1 — старий протокол.\n\n## Перед початком\n1. Створіть точку відновлення.\n2. Закрийте програми." },
        { "en/net.smb1", "## What this means\nSMB1 is an old protocol." },
        { "uk/acc.uac.off", "## Як перевірити\n- Відкрийте Параметри" },
    };

    [Fact]
    public void Pack_RoundTrip()
    {
        var pack = RemediationPack.Open(RemediationPack.Build(Guides, Key), Key);
        Assert.Equal(3, pack.Count);
        Assert.Equal(Guides["uk/net.smb1"], pack.Get("uk", "net.smb1"));
    }

    [Fact]
    public void Get_PerLanguage_NoFallbackToTheOtherLanguage()
    {
        var pack = RemediationPack.Open(RemediationPack.Build(Guides, Key), Key);
        Assert.Equal(Guides["en/net.smb1"], pack.Get("en", "net.smb1"));
        Assert.Null(pack.Get("en", "acc.uac.off"));
        Assert.Equal(Guides["uk/acc.uac.off"], pack.Get("uk", "acc.uac.off"));
    }

    [Fact]
    public void Pack_WrongKey_Empty() =>
        Assert.Equal(0, RemediationPack.Open(RemediationPack.Build(Guides, Key), SecretBox.NewKey()).Count);

    [Fact]
    public void Pack_Truncated_Empty()
    {
        var box = RemediationPack.Build(Guides, Key);
        Assert.Equal(0, RemediationPack.Open(box.Take(box.Length / 2).ToArray(), Key).Count);
    }

    [Fact]
    public void Pack_Null_Empty()
    {
        Assert.Same(RemediationPack.Empty, RemediationPack.Open(null, Key));
        Assert.Same(RemediationPack.Empty, RemediationPack.Open(RemediationPack.Build(Guides, Key), null));
    }

    [Fact]
    public void Get_Unknown_Null() => Assert.Null(RemediationPack.Open(RemediationPack.Build(Guides, Key), Key).Get("uk", "nope"));

    [Fact]
    public void Markdown_HeadingsListsCode()
    {
        var html = GuideMarkdown.ToHtml("## Перед початком\n1. Створіть **точку** відновлення.\n2. Далі `cmd`.\n\n- пункт\n\n```powershell\nGet-SmbServerConfiguration\n```\nКінець.");
        Assert.Contains("<h4>Перед початком</h4>", html);
        Assert.Contains("<ol><li>Створіть <b>точку</b> відновлення.</li><li>Далі <code>cmd</code>.</li></ol>", html);
        Assert.Contains("<ul><li>пункт</li></ul>", html);
        Assert.Contains("<div class=\"cmd\"><button type=\"button\" class=\"copy\" onclick=\"copyCmd(this)\">Копіювати</button><pre>Get-SmbServerConfiguration</pre></div>", html);
        Assert.Contains("<p>Кінець.</p>", html);
    }

    [Fact]
    public void Markdown_EncodesHtml() =>
        Assert.Contains("&lt;script&gt;", GuideMarkdown.ToHtml("Текст <script>alert(1)</script>"));

    [Fact]
    public void Markdown_CodeKeepsDollarAndQuotes()
    {
        var html = GuideMarkdown.ToHtml("```powershell\n$x = 'a'\n**not bold**\n```");
        Assert.Contains("<pre>$x = &#39;a&#39;\n**not bold**</pre>", html.Replace("&apos;", "&#39;"));
    }
}
