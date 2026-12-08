using System.Collections.Generic;
using System.Globalization;
using WinAudit.Core;
using Xunit;

public class JsonTests
{
    [Fact]
    public void Parse_Object_PreservesTypes()
    {
        var o = (Dictionary<string, object>)Json.Parse("{\"a\":1,\"b\":2.5,\"c\":true,\"d\":null,\"e\":[\"x\"],\"f\":\"\\u0410\\n\"}");
        Assert.Equal(1L, o["a"]);
        Assert.Equal(2.5, o["b"]);
        Assert.Equal(true, o["c"]);
        Assert.Null(o["d"]);
        Assert.Equal("x", ((List<object>)o["e"])[0]);
        Assert.Equal("А\n", o["f"]);
    }

    [Fact]
    public void Parse_PreservesKeyOrder()
    {
        var o = (Dictionary<string, object>)Json.Parse("{\"z\":1,\"a\":2,\"m\":3}");
        Assert.Equal(new[] { "z", "a", "m" }, o.Keys);
    }

    [Fact]
    public void Serialize_EscapesControlAndQuotes() =>
        Assert.Equal("{\"s\":\"a\\\"b\\\\c\\n\\u0001\"}", Json.Serialize(new Dictionary<string, object> { { "s", "a\"b\\c\n\u0001" } }));

    [Fact]
    public void RoundTrip_UkrainianText() =>
        Assert.Equal("Звіт", ((Dictionary<string, object>)Json.Parse(Json.Serialize(new Dictionary<string, object> { { "t", "Звіт" } })))["t"]);

    [Fact]
    public void Serialize_DoubleUsesInvariantCulture()
    {
        var prev = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("uk-UA");
            Assert.Equal("[1.5]", Json.Serialize(new List<object> { 1.5 }));
        }
        finally { CultureInfo.CurrentCulture = prev; }
    }

    [Fact]
    public void Serialize_DateTimeIso() =>
        Assert.Equal("[\"2026-12-04T15:30:00\"]", Json.Serialize(new List<object> { new System.DateTime(2026, 12, 4, 15, 30, 0) }));

    [Fact]
    public void Parse_SurrogatePair() =>
        Assert.Equal("😀", Json.Parse("\"\\ud83d\\ude00\""));

    [Fact]
    public void Parse_InvalidJson_ThrowsFormatException() =>
        Assert.Throws<System.FormatException>(() => Json.Parse("{\"a\":"));

    [Fact]
    public void Parse_TrailingGarbage_ThrowsFormatException() =>
        Assert.Throws<System.FormatException>(() => Json.Parse("{} x"));

    [Fact]
    public void Serialize_Indented_RoundTrips()
    {
        var s = Json.Serialize(new Dictionary<string, object> { { "a", new List<object> { 1, "b" } } }, indented: true);
        Assert.Contains("\n", s);
        var o = (Dictionary<string, object>)Json.Parse(s);
        Assert.Equal(1L, ((List<object>)o["a"])[0]);
    }
}
