using System.IO;
using PokeIdleDeck.Models;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Tests;

public sealed class LiveHuntListTests
{
    private static HuntComparisonViewModel Live() =>
        new(true, [], () => Assert.Fail("Live hunts must not mark a setup as changed."), live: true);

    [Fact]
    public void OnlyKnownRatesAreRankedAndZeroIsAValidEstimate()
    {
        var list = Live();
        Assert.True(list.Empty);
        Assert.Contains("Map", list.Description);
        list.UpdateLive([new("Cave", "", 0, null, null)]);
        Assert.False(list.Empty);
        Assert.True(list.HasEntries);
        Assert.Empty(list.Ranking);
        Assert.Null(list.Leader);
        Assert.Contains("Hover", list.Description);

        list.UpdateLive([new("Bay", "Kanto", 20, 0, 0)]);
        Assert.Equal("Bay", Assert.Single(list.Ranking).Hunt);
        var rows = list.Rows;
        Assert.Equal(["Bay", "Cave"], rows.Select(r => r.Hunt));
        Assert.Equal(1, rows[0].Index);
        Assert.True(rows[0].First);
        Assert.Equal("Kanto · Lv. 20", rows[0].Detail);
        Assert.Equal("0", rows[0].XP);
        Assert.Equal("0", rows[0].Coins);
        Assert.Null(rows[1].Index);
        Assert.False(rows[1].First);
        Assert.Equal("Unspecified map", rows[1].Detail);
        Assert.Equal("—", rows[1].XP);
        Assert.Equal("—", rows[1].Coins);
        Assert.All(rows, row =>
        {
            Assert.Null(row.Sample);
            Assert.Equal("—", row.Kills);
            Assert.Equal("—", row.Risk);
            Assert.Equal("—", row.Shiny);
        });
        Assert.Equal("2 hunts seen · 1 with rates · Session only", list.LiveSummary);
    }

    [Fact]
    public void PreviewsReplaceTheSameHuntOnOneMapAndRepeatedListsDoNotRefreshTheView()
    {
        var list = Live();
        VisibleHunt[] names = [new("Bay", "North", 2, null, null), new("Bay", "South", 8, null, null)];
        list.UpdateLive(names);
        list.UpdateLive([new("BAY", "north", 2, 100, 5), new("Bay", "South", 8, 20, 10)]);
        var notifications = new List<string?>();
        list.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        list.UpdateLive(names);
        list.UpdateLive([new("bay", "NORTH", 2, 100, 5)]);
        list.UpdateLive([new("Bay", "North", 2, 500, null)]);
        list.UpdateLive([]);
        Assert.Empty(notifications);
        Assert.Equal("North", list.LeaderMap);

        list.UpdateLive([new("bay", "NORTH", 3, 10, 15)]);
        Assert.Contains(nameof(list.Rows), notifications);
        Assert.Equal([20m, 10m], list.Ranking.Select(r => r.ExperiencePerHour));
        Assert.Equal([10m, 15m], list.Ranking.Select(r => r.GoldPerHour));
        Assert.Equal("North · Lv. 3", list.Rows[1].Detail);
        list.Goal = HuntGoal.Gold;
        Assert.Equal("North", list.LeaderMap);
        list.Goal = HuntGoal.Balanced;
        Assert.Equal("South", list.LeaderMap);
    }

    [Fact]
    public void MapFiltersIncludeUnrankedHuntsAndPersistAcrossBatchesUntilReset()
    {
        var list = Live();
        list.UpdateLive([new("Bay", "North", 2, 100, 10), new("Park", "South", 3, null, null)]);
        Assert.Equal(["All maps", "North", "South"], list.Maps.Select(m => m.Label));
        Assert.Equal(["100", "100", "—"], list.Maps.Select(m => m.Best));
        list.SelectedMap = "south";
        list.UpdateLive([new("Cave", "North", 4, 200, 20)]);
        Assert.Equal("South", Assert.Single(list.Maps, m => m.Selected).Map);
        Assert.Equal("Park", Assert.Single(list.Rows).Hunt);
        Assert.False(list.Empty);
        Assert.Null(list.Leader);
        list.UpdateLive([new("Park", "South", 3, 10, 5)]);
        Assert.Equal("Park", list.Title);
        Assert.Equal(["200", "200", "10"], list.Maps.Select(m => m.Best));

        list.ResetLive();
        Assert.True(list.Empty);
        Assert.False(list.HasEntries);
        Assert.Null(list.SelectedMap);
        Assert.Empty(list.Ranking);
        Assert.Empty(list.Rows);
        Assert.Null(Assert.Single(list.Maps).Map);
        list.UpdateLive([new("Park", "South", 3, null, null)]);
        Assert.Equal("—", Assert.Single(list.Rows).XP);
    }

    [Fact]
    public void ShinyGoalKeepsKnownEstimatesVisibleWithoutSuggestingAWinner()
    {
        var list = Live();
        list.UpdateLive([new("Park", "South", 3, 10, 2), new("Hill", "South", 1, null, null)]);
        list.Goal = HuntGoal.Shiny;
        Assert.Empty(list.Ranking);
        Assert.Null(list.Leader);
        Assert.False(list.Empty);
        Assert.Contains("shiny", list.Description);
        Assert.All(list.Maps, map => Assert.Equal("—", map.Best));
        Assert.Equal(["10", "—"], list.Rows.Select(r => r.XP));
        Assert.All(list.Rows, row =>
        {
            Assert.Null(row.Index);
            Assert.False(row.First);
        });
    }

    [Fact]
    public void ReachingTheLimitStillAllowsPreviewsOfKnownHunts()
    {
        var list = Live();
        list.UpdateLive(Enumerable.Range(1, 1501)
            .Select(i => new VisibleHunt($"Area {i}", "North", i, null, null)).ToArray());
        list.UpdateLive([new("New area", "North", 1, 100, 10), new("Area 1500", "North", 1500, 10, 5)]);
        Assert.Equal(1500, list.Rows.Count);
        Assert.Equal("Area 1500", Assert.Single(list.Ranking).Hunt);
    }

    [Fact]
    public void LiveAndManualEditsCannotCrossBetweenSources()
    {
        var live = Live();
        live.UpdateLive([new("Bay", "North", 2, 100, 5)]);
        live.ShowEntries = true;
        live.Hunt = "Park";
        live.Experience = live.Coins = "1";
        Assert.False(live.Submit());
        live.Clear();
        Assert.False(live.ShowEntries);
        Assert.Empty(live.Samples);
        Assert.Equal("Bay", live.Title);
        live.ResetLive();

        var manual = new HuntComparisonViewModel(true, [new("Hill", 60, 5, 1, null)], () => { });
        manual.UpdateLive([new("Bay", "North", 2, 100, 5)]);
        manual.ResetLive();
        Assert.False(manual.IsLive);
        Assert.Equal("Hill", Assert.Single(manual.Rows).Hunt);
    }

    [Fact]
    public void EachSlotRetainsItsOwnLiveListAndSavingOnlyIncludesManualEntries()
    {
        var root = Directory.CreateTempSubdirectory("pokeidle-deck-live-hunts-");
        try
        {
            var store = new HuntStore(root.FullName);
            var deck = new DeckViewModel(new Preferences { LastActive = 1 });
            var advisor = new HuntAdvisorViewModel(deck, store);
            var first = advisor.Slot;
            first.Selected.Estimates.Batch = true;
            first.Selected.Estimates.Paste = "Hill;10;2";
            Assert.True(first.Selected.Estimates.Submit());
            first.Live = true;
            first.Comparison.UpdateLive([new("Bay", "North", 2, 100, 5)]);
            advisor.Selected = deck.Accounts[1];
            advisor.Slot.Live = true;
            Assert.True(advisor.Slot.Comparison.Empty);
            advisor.Slot.Comparison.UpdateLive([new("Cave", "South", 2, 60, 3)]);
            Assert.Equal("Bay", first.Comparison.Title);
            Assert.Empty(root.GetFileSystemInfos());
            first.Save();
            var setup = Assert.Single(store.Load(1)!);
            Assert.Equal("Hill", Assert.Single(setup.Estimates).Hunt);
            Assert.Empty(setup.Runs);
            Assert.True(new HuntSlotViewModel(1, store).LiveComparison.Empty);
            advisor.ResetLive(1);
            Assert.True(first.Comparison.Empty);
            Assert.Equal("Cave", advisor.Slot.Comparison.Title);
            first.Live = false;
            Assert.Equal("Hill", first.Comparison.Title);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
