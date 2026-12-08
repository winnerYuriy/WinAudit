using System.IO;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class StartChecksTests
{
    [Fact]
    public void EverySectionHasShortDescription()
    {
        foreach (var s in SectionCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Description), s.Id);
            Assert.True(s.Description.Length <= 200, s.Id + " description too long for a tooltip");
        }
        Assert.Equal(SectionCatalog.All.Count, SectionCatalog.All.Select(s => s.Description).Distinct().Count());
    }

    [Fact]
    public void ReportsFolder_EmptyMeansNextToProgram_Ok() =>
        Assert.Null(ReportsLocation.Problem(""));

    [Fact]
    public void ReportsFolder_Existing_Ok() =>
        Assert.Null(ReportsLocation.Problem(Path.GetTempPath()));

    [Fact]
    public void ReportsFolder_Missing_AsksForPath()
    {
        var missing = Path.Combine(Path.GetTempPath(), "no-such-" + System.Guid.NewGuid().ToString("N"));
        var msg = ReportsLocation.Problem(missing);
        Assert.StartsWith("Потрібно вказати шлях збереження звітів.", msg);
        Assert.Contains(missing, msg);
    }
}
