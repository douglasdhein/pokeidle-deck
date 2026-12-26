using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class HuntRankerTests
{
    [Fact]
    public void RepeatedHuntsUseTotalTimeAndKeepTheFirstLabel()
    {
        var result = Assert.Single(HuntRanker.Rank([
            new(" Forest ", 10, 300, 100, 1),
            new("forest", 35, 150, -25, 2)
        ], HuntGoal.Experience));

        Assert.Equal(new HuntResult("Forest", 45, 600, 100, 4, 100, 2), result);
    }

    [Fact]
    public void RepeatedRunsOnTheSameMapUseTotalTimeAndTheHighestRisk()
    {
        HuntSample[] samples =
        [
            new(" Forest ", 10, 300, 100, 0, " East ", 80, 12.5m, 1),
            new("forest", 35, 150, -25, 0, "east", 40, 2, 2),
            new("Forest", 60, 900, 50, 1, "West", 50, 0, 0)
        ];

        var all = HuntRanker.Rank(samples, HuntGoal.Experience);
        Assert.Equal(["West", "East"], all.Select(result => result.Map));
        var east = Assert.Single(HuntRanker.Rank(samples, HuntGoal.Experience, deathFreeOnly: true));
        Assert.Equal(new HuntResult("Forest", 45, 600, 100, 0, 100, 2, "East", 160, 12.5m, 4), east);
    }

    [Fact]
    public void MapFilterDistinguishesUnspecifiedMapsAndScoresOnlyMatchingHunts()
    {
        HuntSample[] samples =
        [
            new("Bay", 60, 100, 0, null),
            new("Bay", 60, 40, 0, null, " North "),
            new("Cave", 60, 20, 0, null, "north")
        ];

        var all = HuntRanker.Rank(samples, HuntGoal.Experience);
        Assert.Equal([100m, 40m, 20m], all.Select(result => result.Score));
        var north = HuntRanker.Rank(samples, HuntGoal.Experience, map: " NORTH ");
        Assert.Equal([100m, 50m], north.Select(result => result.Score));
        var unspecified = Assert.Single(HuntRanker.Rank(samples, HuntGoal.Experience, map: ""));
        Assert.Equal("", unspecified.Map);
        Assert.Empty(HuntRanker.Rank(samples, HuntGoal.Experience, map: "South"));
    }

    [Fact]
    public void ShinyRanksByHourlyRateAndIncludesKnownZeros()
    {
        HuntSample[] samples =
        [
            new("Slow", 60, 100, 10, null, Shinies: 1),
            new("Fast", 15, 10, 1, null, Shinies: 0.5m),
            new("Zero", 60, 10, 10, null, Shinies: 0),
            new("Unknown", 60, 1000, 1000, null, Kills: 1000, Risk: 0)
        ];

        var results = HuntRanker.Rank(samples, HuntGoal.Shiny);
        Assert.Equal(["Fast", "Slow", "Zero"], results.Select(r => r.Hunt));
        Assert.Equal([100m, 50m, 0m], results.Select(r => r.Score));
        Assert.Equal(0, Assert.Single(HuntRanker.Rank([samples[2]], HuntGoal.Shiny)).Score);
        Assert.Empty(HuntRanker.Rank([samples[3]], HuntGoal.Shiny));
        Assert.Equal("Unknown", HuntRanker.Rank(samples, HuntGoal.Balanced)[0].Hunt);
    }

    [Fact]
    public void MissingMetricsPropagateIndependentlyAcrossRuns()
    {
        HuntSample[] samples =
        [
            new("A", 30, 1, 1, 0, Kills: 100, Risk: 10),
            new("A", 30, 1, 1, 0, Kills: 200, Risk: 20, Shinies: 10),
            new("B", 30, 1, 1, 0, Shinies: 1),
            new("B", 30, 1, 1, 0, Kills: 10, Risk: 0, Shinies: 1)
        ];

        var all = HuntRanker.Rank(samples, HuntGoal.Gold, deathFreeOnly: true);
        Assert.Equal(new HuntResult("A", 60, 2, 2, 0, 100, 2, KillsPerHour: 300, Risk: 20), all[0]);
        var shiny = Assert.Single(HuntRanker.Rank(samples, HuntGoal.Shiny));
        Assert.Equal(new HuntResult("B", 60, 2, 2, 0, 100, 2, ShiniesPerHour: 2), shiny);
    }

    [Fact]
    public void BalancedGivesEqualWeightToRatesWithDifferentUnits()
    {
        HuntSample[] samples =
        [
            new("A", 60, 10_000, -20, 0),
            new("B", 30, 3_000, 45, 0),
            new("C", 60, 0, 100, 0)
        ];

        var balanced = HuntRanker.Rank(samples, HuntGoal.Balanced);
        Assert.Equal(["B", "C", "A"], balanced.Select(result => result.Hunt));
        Assert.Equal([75m, 50m, 50m], balanced.Select(result => result.Score));
        Assert.Equal("A", HuntRanker.Rank(samples, HuntGoal.Experience)[0].Hunt);
        Assert.Equal("C", HuntRanker.Rank(samples, HuntGoal.Gold)[0].Hunt);
    }

    [Fact]
    public void DeathFreeRequiresKnownZeroInEveryRunBeforeScoring()
    {
        HuntSample[] samples =
        [
            new("Safe", 60, 10, 100, 0),
            new("Unknown", 20, 40, 300, 0),
            new("Unknown", 20, 40, 300, null),
            new("Risky", 20, 80, 150, 0),
            new("Risky", 20, 80, 150, 1)
        ];

        var all = HuntRanker.Rank(samples, HuntGoal.Balanced);
        Assert.Null(all.Single(result => result.Hunt == "Unknown").DeathsPerHour);
        Assert.Equal(1.5m, all.Single(result => result.Hunt == "Risky").DeathsPerHour);
        var safe = Assert.Single(HuntRanker.Rank(samples, HuntGoal.Balanced, deathFreeOnly: true));
        Assert.Equal(new HuntResult("Safe", 60, 10, 100, 0, 100, 1), safe);
    }

    [Fact]
    public void GoldRanksLossesByHourlyRateEvenWithZeroPoints()
    {
        var results = HuntRanker.Rank([
            new("Slow", 60, 80, -20, 0),
            new("Fast", 15, 10, -3, 0)
        ], HuntGoal.Gold);

        Assert.Equal([-12m, -20m], results.Select(result => result.GoldPerHour));
        Assert.All(results, result => Assert.Equal(0, result.Score));
    }

    [Theory]
    [InlineData(10, -10, 5, -1)]
    [InlineData(0, 10, 0, 5)]
    public void BalancedUsesOnlyMetricsWithAPositiveBest(int xp, int gold, int otherXp, int otherGold)
    {
        var results = HuntRanker.Rank([
            new("A", 60, xp, gold, null),
            new("B", 60, otherXp, otherGold, null)
        ], HuntGoal.Balanced);

        Assert.Equal([100m, 50m], results.Select(result => result.Score));
    }

    [Fact]
    public void BalancedDistinguishesEqualDurationLossesFromBreakingEvenWhenGoldIsActive()
    {
        var results = HuntRanker.Rank([
            new("A", 60, 100, -10, 0),
            new("B", 60, 100, -5, 0),
            new("C", 60, 100, 0, 0),
            new("D", 60, 100, 5, 0)
        ], HuntGoal.Balanced);

        Assert.Equal(["D", "C", "B", "A"], results.Select(result => result.Hunt));
        Assert.Equal([100m, 50m, 50m, 50m], results.Select(result => result.Score));
    }

    [Fact]
    public void TiesPreferLongerObservationsThenCaseInsensitiveName()
    {
        var results = HuntRanker.Rank([
            new("Bay", 10, 0, 0, null),
            new("Zoo", 30, 0, -5, null),
            new("arch", 10, 0, 0, null)
        ], HuntGoal.Balanced);

        Assert.Equal(["Zoo", "arch", "Bay"], results.Select(result => result.Hunt));
        Assert.All(results, result => Assert.Equal(0, result.Score));
    }

    [Fact]
    public void NoEligibleSamplesGiveNoRecommendation()
    {
        Assert.Empty(HuntRanker.Rank([], HuntGoal.Gold));
        Assert.Empty(HuntRanker.Rank([new("A", 1, 1, 1, null)], HuntGoal.Gold, deathFreeOnly: true));
        Assert.Throws<ArgumentNullException>(() => HuntRanker.Rank(null!, HuntGoal.Gold));
        Assert.Throws<ArgumentOutOfRangeException>(() => HuntRanker.Rank([], (HuntGoal)99));
    }

    [Fact]
    public void InvalidSamplesAreRejectedBeforeGroupingOrFiltering()
    {
        var valid = new HuntSample("A", 0.5m, 1, 1, 0);
        HuntSample[] invalid =
        [
            null!, valid with { Hunt = null! }, valid with { Hunt = " " }, valid with { Hunt = "A\nB" },
            valid with { Hunt = new string('A', HuntRanker.MaxHuntLength + 1) },
            valid with { Map = null! }, valid with { Map = "North\u001FSouth" },
            valid with { Map = new string('A', HuntRanker.MaxMapLength + 1) },
            valid with { Kills = -1 }, valid with { Kills = HuntRanker.MaxTotal + 1 },
            valid with { Risk = -0.1m }, valid with { Risk = 100.1m },
            valid with { Shinies = -1 }, valid with { Shinies = HuntRanker.MaxTotal + 1 },
            new("A", 1e-28m, 0, 0, 0, Kills: 1), new("A", 1e-28m, 0, 0, 0, Shinies: 1),
            valid with { Minutes = 0 }, valid with { Minutes = -1 },
            valid with { Minutes = HuntRanker.MaxMinutes + 1 }, valid with { Minutes = 1e-28m },
            valid with { Experience = -1 }, valid with { Experience = HuntRanker.MaxTotal + 1 },
            valid with { Gold = -HuntRanker.MaxTotal - 1 }, valid with { Gold = HuntRanker.MaxTotal + 1 },
            valid with { Deaths = -1 }, valid with { Deaths = HuntRanker.MaxDeaths + 1 }
        ];

        foreach (var sample in invalid)
        {
            Assert.False(HuntRanker.IsValid(sample));
            Assert.Throws<ArgumentException>(() => HuntRanker.Rank([valid, sample], HuntGoal.Experience, true));
            Assert.Throws<ArgumentException>(() => HuntRanker.Rank([sample], HuntGoal.Shiny, map: "Other"));
        }
    }

    [Fact]
    public void LimitsAreInclusiveAndLargeRepresentableRatesCanBeScored()
    {
        var sample = new HuntSample(new string('A', HuntRanker.MaxHuntLength), HuntRanker.MaxMinutes,
            HuntRanker.MaxTotal, -HuntRanker.MaxTotal, HuntRanker.MaxDeaths,
            new string('B', HuntRanker.MaxMapLength), HuntRanker.MaxTotal, 100, HuntRanker.MaxTotal);
        Assert.True(HuntRanker.IsValid(sample));
        Assert.True(HuntRanker.IsValid(sample with { Gold = HuntRanker.MaxTotal }));

        var result = Assert.Single(HuntRanker.Rank([new("A", 1e-27m, 1, 0, 0)], HuntGoal.Experience));
        Assert.Equal(6e28m, result.ExperiencePerHour);
        Assert.Equal(100, result.Score);
    }
}
