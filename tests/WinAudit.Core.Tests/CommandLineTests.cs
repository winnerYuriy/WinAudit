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
        Assert.True(a.ShortReport);
        Assert.True(a.DetailedReport);
        Assert.Equal("C:\\x y", a.OutDir);
        Assert.False(a.Options.SearchPendingUpdates);
    }

    [Fact]
    public void Cli_AllAndIds()
    {
        Assert.Equal(11, CommandLine.Parse(new[] { "/scan:all" }).Options.Sections.Count);
        var a = CommandLine.Parse(new[] { "/SCAN:network,License", "/report:tech", "/updates:search" });
        Assert.Equal(new[] { "license", "network" }, a.Options.Sections.OrderBy(SectionCatalog.IndexOf));
        Assert.False(a.ShortReport);
        Assert.True(a.DetailedReport);
        Assert.True(a.Options.SearchPendingUpdates);
    }

    [Fact]
    public void Cli_Defaults_AllSectionsBothReports()
    {
        var a = CommandLine.Parse(new[] { "/out:x" });
        Assert.True(a.IsCli);
        Assert.Equal(11, a.Options.Sections.Count);
        Assert.True(a.ShortReport && a.DetailedReport);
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

    [Fact]
    public void Report_ShortFull()
    {
        var a = CommandLine.Parse(new[] { "/report:short" });
        Assert.True(a.ShortReport);
        Assert.False(a.DetailedReport);
        Assert.True(a.ReportGiven);
        Assert.True(CommandLine.Parse(new[] { "/report:short,full" }).DetailedReport);
    }

    [Fact]
    public void Report_ClientTechAliases()
    {
        var a = CommandLine.Parse(new[] { "/report:client,tech" });
        Assert.Null(a.Error);
        Assert.True(a.ShortReport && a.DetailedReport);
    }

    [Fact]
    public void Report_NotGiven_FlagFalse()
    {
        var a = CommandLine.Parse(new[] { "/scan:quick" });
        Assert.False(a.ReportGiven);
        Assert.True(a.ShortReport && a.DetailedReport);
    }

    [Fact]
    public void MachineCode_Flag()
    {
        var a = CommandLine.Parse(new[] { "/machinecode" });
        Assert.True(a.IsCli);
        Assert.True(a.PrintMachineCode);
        Assert.Null(a.Error);
    }

    [Fact]
    public void Usage_MentionsShortFullAndMachineCode()
    {
        Assert.Contains("/report:short,full", CommandLine.Usage);
        Assert.Contains("/machinecode", CommandLine.Usage);
    }
}
