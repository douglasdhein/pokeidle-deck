using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Tests;

public sealed class CalculatedHuntListTests
{
    private static HuntComparisonViewModel Live() =>
        new(true, [], () => Assert.Fail("A live calculation must not change manual entries."), live: true);

    private static HuntSnapshot Example() => new("Starter", 345, 210, 4,
    [
        new("North", "Kanto", 10, 800, 100, 90, 9, .005m),
        new("South", "Kanto", 20, 600, 700, 80, 6, .01m),
        new("North", "Johto", 25, 450, 350, 110, 3, null),
        new("East", "Hoenn", 500, 900, 800, 95, 11, .004m, Unlocked: false)
    ]);

    [Fact]
    public void LiveRankingUsesTheActivePokemonAndUnlockedHuntsAcrossMaps()
    {
        var list = Live();
        list.ReplaceLive(Example());
        Assert.True(list.HasSnapshot);
        Assert.True(list.OnlyUnlocked);
        Assert.True(list.ShowMetrics);
        Assert.Equal("Starter", list.ActivePokemon);
        Assert.Contains("345", list.ActiveLevels);
        Assert.Contains("210", list.ActiveLevels);
        Assert.Equal(HuntGoal.Experience, list.Goal);
        Assert.Equal("Kanto", list.LeaderMap);
        Assert.Equal(["North", "South", "North"], list.Rows.Select(row => row.Hunt));
        Assert.Equal(["800", "800", "450"], list.Maps.Select(map => map.Best));
        Assert.Equal("90", list.Rows[0].Kills);
        Assert.Equal("9%", list.Rows[0].Risk);
        Assert.Equal("0.005", list.Rows[0].Shiny);
        Assert.Empty(list.Samples);
        Assert.All(list.Rows, row => Assert.Null(row.Sample));

        list.Goal = HuntGoal.Gold;
        Assert.Equal("South", list.Title);
        list.Goal = HuntGoal.Balanced;
        Assert.Equal("South", list.Title);
        list.SelectedMap = "Johto";
        Assert.Equal("North", list.Title);
        Assert.Equal("Johto", list.LeaderMap);
        Assert.Equal("110", Assert.Single(list.Rows).Kills);

        list.SelectedMap = null;
        list.OnlyUnlocked = false;
        Assert.Equal("East", list.Title);
        Assert.Contains("Locked", list.LeaderMap);
        Assert.Contains("Locked", list.Rows[0].Detail);
        list.SelectedMap = "Hoenn";
        list.OnlyUnlocked = true;
        Assert.Null(list.SelectedMap);
        Assert.Equal("South", list.Title);
    }

    [Fact]
    public void ShinyChancesReplaceTheXpColumnAndMissingValuesRemainUnranked()
    {
        var list = Live();
        list.ReplaceLive(Example());
        list.Goal = HuntGoal.Shiny;
        Assert.False(list.ShowXP);
        Assert.True(list.ShowShiny);
        Assert.Equal("South", list.Title);
        Assert.Contains("base shiny chances", list.Description);
        Assert.Equal(["0.01", "0.005", "—"], list.Rows.Select(row => row.Shiny));
        Assert.Null(list.Rows[^1].Index);
        list.SelectedMap = "Johto";
        Assert.Null(list.Leader);
        Assert.Single(list.Rows);
        list.Goal = HuntGoal.Experience;
        Assert.True(list.ShowXP);
        Assert.False(list.ShowShiny);
    }

    [Fact]
    public void SwitchingSetupsAndFallingBackNeverMixesResults()
    {
        var list = Live();
        list.UpdateLive([new("Preview", "Kanto", 1, 5000, 5)]);
        list.ReplaceLive(Example());
        Assert.Equal("North", list.Title);
        list.ReplaceLive(new("Second", 13, 10, 1, [new("West", "Kanto", 1, 27, 12)]));
        Assert.Equal("Second", list.ActivePokemon);
        Assert.Equal("West", Assert.Single(list.Rows).Hunt);
        list.UpdateLive([new("Preview", "Kanto", 1, 50, 5)]);
        Assert.True(list.PreviewOnly);
        Assert.False(list.ShowMetrics);
        Assert.Equal("Preview", Assert.Single(list.Rows).Hunt);
        list.ReplaceLive(new("Third", 14, 10, 0, []));
        Assert.True(list.Empty);
        Assert.Null(list.Leader);
        list.ResetLive();
        Assert.False(list.HasSnapshot);
        Assert.NotEqual("Third", list.ActivePokemon);
    }

    [Fact]
    public void RepeatedCatalogReadsPreserveRowsWhileChangedRatesReplaceThem()
    {
        var list = Live();
        var hunts = Enumerable.Range(1, 1049)
            .Select(i => new VisibleHunt($"Area {i}", "Kanto", i, i, 1)).ToArray();
        var input = new HuntSnapshot("Starter", 300, 100, hunts.Length, hunts);
        list.ReplaceLive(input);
        var previous = list.Rows;
        Assert.Equal(1049, previous.Count);
        var notifications = new List<string?>();
        list.PropertyChanged += (_, change) => notifications.Add(change.PropertyName);
        list.ReplaceLive(input with { Hunts = hunts.Select(hunt => hunt with { }).ToArray() });
        Assert.Empty(notifications);
        Assert.Same(previous, list.Rows);
        hunts[0] = hunts[0] with { Experience = 1500 };
        list.ReplaceLive(input);
        Assert.Contains(nameof(list.Rows), notifications);
        Assert.Equal("Area 1", list.Title);
        Assert.Equal(1049, list.Rows.Count);
    }

    [Fact]
    public void NoRecommendationForAnIneligibleShinyMap()
    {
        var list = Live();
        list.ReplaceLive(new("Starter", 345, 210, 1, [new("East", "Outland", 150, 1, 1, 10, 2, 0)]));
        list.Goal = HuntGoal.Shiny;
        Assert.Null(list.Leader);
        var row = Assert.Single(list.Rows);
        Assert.Equal("0", row.Shiny);
        Assert.Null(row.Index);
    }

    [Fact]
    public void ManualComparisonsIgnoreSnapshots()
    {
        var manual = new HuntComparisonViewModel(true, [new("Manual", 60, 5, 1, null)], () => { });
        manual.ReplaceLive(Example());
        Assert.False(manual.HasSnapshot);
        Assert.True(manual.ShowXP);
        Assert.True(manual.ShowShiny);
        Assert.Equal("Manual", Assert.Single(manual.Rows).Hunt);
    }
}
