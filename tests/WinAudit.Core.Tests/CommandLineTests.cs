using System.Linq;
using WinAudit.Core;
using Xunit;

public class CommandLineTests
{
    [Fact]
    public void Cli_QuickAndReports()
    {
        var a = CommandLine.Parse(new[] { "/scan:quick", "/report:client,tech", "/out:C:\\x y" });
        Assert.True(a.IsCli);
        Assert.Null(a.Error);
        Assert.Equal(SectionCatalog.QuickIds, a.Options.Sections.OrderBy(SectionCatalog.IndexOf));
        Assert.True(a.ClientReport);
        Assert.True(a.TechReport);
        Assert.Equal("C:\\x y", a.OutDir);
        Assert.False(a.Options.SearchPendingUpdates);
    }

    [Fact]
    public void Cli_AllAndIds()
    {
        Assert.Equal(11, CommandLine.Parse(new[] { "/scan:all" }).Options.Sections.Count);
        var a = CommandLine.Parse(new[] { "/SCAN:network,License", "/report:tech", "/updates:search" });
        Assert.Equal(new[] { "license", "network" }, a.Options.Sections.OrderBy(SectionCatalog.IndexOf));
        Assert.False(a.ClientReport);
        Assert.True(a.TechReport);
        Assert.True(a.Options.SearchPendingUpdates);
    }

    [Fact]
    public void Cli_Defaults_AllSectionsBothReports()
    {
        var a = CommandLine.Parse(new[] { "/out:x" });
        Assert.True(a.IsCli);
        Assert.Equal(11, a.Options.Sections.Count);
        Assert.True(a.ClientReport && a.TechReport);
    }

    [Fact]
    public void Cli_UnknownSection_Error() => Assert.Contains("foo", CommandLine.Parse(new[] { "/scan:license,foo" }).Error);

    [Fact]
    public void Cli_UnknownArgument_Error() => Assert.NotNull(CommandLine.Parse(new[] { "/bogus" }).Error);

    [Fact]
    public void Cli_UnknownReport_Error() => Assert.NotNull(CommandLine.Parse(new[] { "/report:pdf" }).Error);

    [Fact]
    public void Cli_NoArgs_NotCli()
    {
        Assert.False(CommandLine.Parse(new string[0]).IsCli);
        Assert.False(CommandLine.Parse(null).IsCli);
    }
}
