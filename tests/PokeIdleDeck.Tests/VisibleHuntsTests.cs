using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class VisibleHuntsTests
{
    [Theory]
    [InlineData("https://pokeidle.io/app", true)]
    [InlineData("https://pokeidle.io/app/", true)]
    [InlineData("https://pokeidle.io/market", false)]
    [InlineData("https://pokeidle.io/app/sign-in", false)]
    [InlineData("https://pokeidle.io.example.com/app", false)]
    [InlineData("https://sub.pokeidle.io/app", false)]
    [InlineData("http://pokeidle.io/app", false)]
    [InlineData("about:blank", false)]
    [InlineData(null, false)]
    public void OnlyTheGameRouteCanBeSampled(string? uri, bool expected) =>
        Assert.Equal(expected, VisibleHunts.IsGame(uri));

    [Fact]
    public void PreviewRatesArePairedAndNeverGuessed()
    {
        var rows = VisibleHunts.Parse("""
            [{"Hunt":"Squirtle","Map":"Kanto","Level":20,"XP":"421.082","Gold":"253.829"},
             {"Hunt":"Caterpie","Map":"Kanto","Level":1,"XP":"0","Gold":"0"},
             {"Hunt":"Geodude","Map":"Kanto","Level":1,"XP":"23k","Gold":"—"},
             {"Hunt":"Oddish","Map":"Kanto","Level":1}]
            """);
        Assert.Equal(4, rows.Count);
        Assert.Equal(new VisibleHunt("Squirtle", "Kanto", 20, 421082, 253829), rows[0]);
        Assert.Equal(0, rows[1].Experience);
        Assert.Equal(0, rows[1].Gold);
        Assert.All(rows.Skip(2), item =>
        {
            Assert.Null(item.Experience);
            Assert.Null(item.Gold);
        });
    }

    [Fact]
    public void RejectMalformedOversizedOrUnrelatedPayloads()
    {
        foreach (var json in new[] { null, "null", "", "[null]", "{}", "{", "[42]", new string(' ', 32769),
            """[{"Hunt":"file:///x","Map":"","Level":1}]""",
            """[{"Hunt":"B","Map":"../","Level":1}]""",
            """[{"Hunt":"B","Map":"","Level":0}]""",
            """[{"Hunt":"B","Map":"","Level":2147483648}]""",
            "[" + string.Join(',', Enumerable.Repeat("""{"Hunt":"B","Map":"","Level":1}""", 98)) + "]" })
            Assert.Empty(VisibleHunts.Parse(json));
    }
}
