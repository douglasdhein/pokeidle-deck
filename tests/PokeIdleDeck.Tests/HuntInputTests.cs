using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class HuntInputTests
{
    [Fact]
    public void ObservationsAcceptSpreadsheetRowsAndKeepUnknownDeathsDistinctFromZero()
    {
        const string text = "  Bay ; 1,5 ; 2.25k ; -0,5K \r\n\r\n" +
            "Pass\t30\t1M\t2b\t\nPass;15;2m;0;0\rBay;5;3;4;2";

        Assert.True(HuntInput.TryParse(text, false, out var rows, out var error), error);
        Assert.Empty(error);
        Assert.Equal([
            new HuntSample("Bay", 1.5m, 2250, -500, null),
            new HuntSample("Pass", 30, 1_000_000, 2_000_000_000, null),
            new HuntSample("Pass", 15, 2_000_000, 0, 0),
            new HuntSample("Bay", 5, 3, 4, 2)
        ], rows);
        Assert.All(rows, row => Assert.True(HuntRanker.IsValid(row)));
    }

    [Fact]
    public void HourlyEstimatesIgnoreDurationAndDeathsAndPreserveTheRates()
    {
        Assert.True(HuntInput.TryCreate(" Ridge ", "n/a", "1,25 B", "-1.5", "0", true,
            out var sample, out var error), error);
        Assert.Equal(new HuntSample("Ridge", 60, 1_250_000_000, -1.5m, null), sample);
        Assert.True(HuntInput.TryParse("Ridge\t1.25b\t-1,5", true, out var rows, out error), error);
        Assert.Equal(sample, Assert.Single(rows));
    }

    [Fact]
    public void HourlyEstimatesCanMixLegacyRowsAndOptionalMetrics()
    {
        const string text = "Bay;10;20\nBay; North ;30;40;1,25k; 3,5 % ;0.025\n" +
            "Hill\tSouth\t10\t-5\t2.5\t0\t0\nPark;;2;4;;;";
        Assert.True(HuntInput.TryParse(text, true, out var rows, out var error), error);
        Assert.Equal([
            new HuntSample("Bay", 60, 10, 20, null),
            new HuntSample("Bay", 60, 30, 40, null, "North", 1250, 3.5m, 0.025m),
            new HuntSample("Hill", 60, 10, -5, null, "South", 2.5m, 0, 0),
            new HuntSample("Park", 60, 2, 4, null)
        ], rows);
        Assert.All(rows, row => Assert.True(HuntRanker.IsValid(row)));
    }

    [Fact]
    public void ExplicitOddsUseOnlyTheSuppliedHourlyKills()
    {
        Assert.True(HuntInput.TryCreate("Park", "", "10", "20", "", true, out var sample, out var error,
            kills: "1,25k", shinies: " 1 / 5000 "), error);
        Assert.Equal(0.25m, sample.Shinies);
        Assert.True(HuntInput.TryParse(
            "Park;;10;20;1.25K;;1/5000\nBay;;5;6;0;;1/1\nHill;;5;6;1000;;\nPass;;5;6;;;0.2",
            true, out var rows, out error), error);
        Assert.Equal(sample, rows[0]);
        Assert.Equal(0m, rows[1].Shinies);
        Assert.Null(rows[2].Shinies);
        Assert.Equal(0.2m, rows[3].Shinies);
    }

    [Theory]
    [InlineData("", "1/5000")]
    [InlineData("100", "1/")]
    [InlineData("100", "1/0")]
    [InlineData("100", "1/-1")]
    [InlineData("100", "1/1.5")]
    [InlineData("100", "1/1000000000000001")]
    [InlineData("100", "2/5000")]
    [InlineData("100", "1/2/3")]
    public void InvalidOddsRejectTheEntireBatch(string kills, string odds)
    {
        Assert.False(HuntInput.TryParse($"Bay;1;2\nPark;;5;6;{kills};;{odds}", true, out var rows, out var error));
        Assert.Empty(rows);
        Assert.Contains("Shiny/h", error);
    }

    [Fact]
    public void ObservedTotalsKeepBlankMetricsUnknownRegardlessOfDeaths()
    {
        const string text = "Bay; North ;30;10;20;1.25M;100%;1;0\n" +
            "Bay\tSouth\t15\t5\t10\t0\t\t0\t2\nHill;;10;5;4;;;\nPark;1;2;3;0";
        Assert.True(HuntInput.TryParse(text, false, out var rows, out var error), error);
        Assert.Equal([
            new HuntSample("Bay", 30, 10, 20, 0, "North", 1_250_000, 100, 1),
            new HuntSample("Bay", 15, 5, 10, 2, "South", 0, null, 0),
            new HuntSample("Hill", 10, 5, 4, null),
            new HuntSample("Park", 1, 2, 3, 0)
        ], rows);
        Assert.All(rows, row => Assert.True(HuntRanker.IsValid(row)));
    }

    [Theory]
    [InlineData("Park;1;2", "Minutes")]
    [InlineData("Park;1;2;3;0;1", "Deaths")]
    [InlineData(" ;1;2;3", "hunt name")]
    [InlineData("Park;0;2;3", "Minutes")]
    [InlineData("Park;0.009;2;3", "Minutes")]
    [InlineData("Park;100001;2;3", "Minutes")]
    [InlineData("Park;1k;2;3", "Minutes")]
    [InlineData("Park;1;;3", "XP")]
    [InlineData("Park;1;-2;3", "XP")]
    [InlineData("Park;1;1e6;3", "XP")]
    [InlineData("Park;1;1,234.56;3", "XP")]
    [InlineData("Park;1;1 000;3", "XP")]
    [InlineData("Park;1;1000001b;3", "XP")]
    [InlineData("Park;1;2;79228162514264337593543950335B", "Gold")]
    [InlineData("Park;1;2;-1000000000000001", "Gold")]
    [InlineData("Park;1;2;3kk", "Gold")]
    [InlineData("Park;1;2;3;-1", "Deaths")]
    [InlineData("Park;1;2;3;1.0", "Deaths")]
    [InlineData("Park;1;2;3;1k", "Deaths")]
    [InlineData("Park;1;2;3;1000001", "Deaths")]
    [InlineData("Park;1;2;3;0\0", "control")]
    [InlineData("Park;East;1;2;3;4;5", "Shinies")]
    [InlineData("Park;East;1;2;3;4;5;6;7;8", "Deaths")]
    [InlineData("Park;East;1;2;3;4;5;6;1.1", "Deaths")]
    [InlineData("Park;East;1;2;3;0.1;5;1", "Kills")]
    [InlineData("Park;East;1;2;3;0.0001K;5;1", "Kills")]
    [InlineData("Park;East;1;2;3;4;5;1,1", "Shinies")]
    [InlineData("Park;East;1;2;3;4;5;1/1", "Shinies")]
    [InlineData("Park;East;1;2;3;4;-1%;1", "Risk")]
    [InlineData("Park;East;1;2;3;4;100.1;1", "Risk")]
    [InlineData("Park;East;1;2;3;4;%;1", "Risk")]
    [InlineData("Park;East;1;2;3;4;1%%;1", "Risk")]
    [InlineData("Park;East;1;2;3;4;0.01K;1", "Risk")]
    public void BadObservationsReportPhysicalLineAndRejectTheWholePaste(string badRow, string field)
    {
        Assert.False(HuntInput.TryParse($"Bay;1;2;3\r\n\r\n{badRow}\nHill;4;5;6", false,
            out var rows, out var error));
        Assert.Empty(rows);
        Assert.StartsWith("Line 3", error);
        Assert.Contains(field, error);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    [InlineData("Hunt;XP/h;Gold/h")]
    [InlineData("Park;2;3;4")]
    [InlineData("Park;East;2;3;4")]
    [InlineData("Park;East;2;3;4;5")]
    [InlineData("Park;East;2;3;4;5;6;7")]
    [InlineData("Park;2;")]
    [InlineData("Park;East;2;;4;5;6")]
    [InlineData("Park;East;2;3;-1;5;6")]
    [InlineData("Park;East;2;3;1000001B;5;6")]
    [InlineData("Park;East;2;3;4;5;-1")]
    [InlineData("Park;East;2;3;4;5;1000000000000001")]
    public void InvalidHourlyRowsAreRejected(string text)
    {
        Assert.False(HuntInput.TryParse(text, true, out var rows, out var error));
        Assert.Empty(rows);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void ManualFieldsUseTheSameLimitsAsPastedValues()
    {
        string name = new('A', HuntRanker.MaxHuntLength);
        string map = new('B', HuntRanker.MaxMapLength);
        Assert.True(HuntInput.TryCreate(name, "100000", "1000000b", "-1000000b", "1000000", false,
            out var sample, out var error, $" {map} ", "1000000B", "100%", "1000000000000000"), error);
        Assert.Equal(new HuntSample(name, HuntRanker.MaxMinutes, HuntRanker.MaxTotal,
            -HuntRanker.MaxTotal, HuntRanker.MaxDeaths, map, HuntRanker.MaxTotal, 100, HuntRanker.MaxTotal), sample);
        Assert.True(HuntInput.TryCreate(name, "0.01", "0", "0", " ", false, out _, out _));
        Assert.False(HuntInput.TryCreate(name + "A", "1", "0", "0", "", false, out _, out _));
        Assert.False(HuntInput.TryCreate("\tBay", "1", "0", "0", "", false, out _, out _));
        Assert.False(HuntInput.TryCreate("Bay", "1", "0\n", "0", "", false, out _, out _));
        Assert.False(HuntInput.TryCreate(name, "", "0", "0", "", true, out _, out _, map + "B"));
        Assert.False(HuntInput.TryCreate(name, "", "0", "0", "", true, out _, out _, "X\tY"));
        Assert.False(HuntInput.TryCreate(name, "", "0", "0", "", true, out _, out _, risk: "1%\n"));
        Assert.False(HuntInput.TryCreate(name, "", "0", "0", "", true, out _, out _,
            shinies: new string(' ', HuntInput.MaxTextLength)));
    }

    [Fact]
    public void RowAndCharacterLimitsAreInclusive()
    {
        var text = string.Join('\n', Enumerable.Repeat("Bay;1;2", HuntInput.MaxRows));
        Assert.True(HuntInput.TryParse(text, true, out var rows, out var error), error);
        Assert.Equal(HuntInput.MaxRows, rows.Count);
        Assert.False(HuntInput.TryParse(text + "\nBay;1;2", true, out rows, out error));
        Assert.Empty(rows);
        Assert.StartsWith($"Line {HuntInput.MaxRows + 1}", error);

        text = "Bay;1;2".PadRight(HuntInput.MaxTextLength);
        Assert.True(HuntInput.TryParse(text, true, out _, out _));
        Assert.False(HuntInput.TryParse(text + " ", true, out rows, out error));
        Assert.Empty(rows);
        Assert.NotEmpty(error);
    }
}
