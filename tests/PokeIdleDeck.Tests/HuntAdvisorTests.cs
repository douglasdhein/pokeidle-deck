using System.IO;
using PokeIdleDeck.Models;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Tests;

public sealed class HuntAdvisorTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("pokeidle-deck-advisor-");
    private HuntStore Store => new(_root.FullName);
    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void DraftsAndResultsAreIsolatedAcrossModesSetupsAndSlots()
    {
        var deck = new DeckViewModel(new Preferences { LastActive = 3 });
        var advisor = new HuntAdvisorViewModel(deck, Store);
        var slot = advisor.Slot;
        Assert.Equal(3, advisor.Selected.Slot);
        var first = slot.Selected;
        first.Estimates.Batch = true;
        first.Estimates.Paste = "Bay;180;20\nHill;150;30";
        Assert.True(first.Estimates.Submit());
        first.Estimates.Paste = "unfinished";
        first.Hourly = false;
        Assert.Empty(first.Comparison.Samples);
        first.Comparison.Hunt = "Pond";
        Assert.Null(slot.NameSetup(" Second ", true));
        Assert.Equal("Second", slot.Selected.Name);
        Assert.Empty(slot.Selected.Comparison.Samples);
        Assert.Empty(slot.Selected.Comparison.Paste);
        advisor.Selected = deck.Accounts[0];
        Assert.Empty(advisor.Slot.Selected.Comparison.Samples);
        Assert.Single(advisor.Slot.Setups);
        Assert.Equal(3, deck.Settings.LastActive);
        advisor.Selected = deck.Accounts[2];
        Assert.Same(slot, advisor.Slot);
        slot.Selected = first;
        Assert.Equal("Pond", slot.Selected.Comparison.Hunt);
        first.Hourly = true;
        Assert.Equal("unfinished", first.Comparison.Paste);
        Assert.Equal("Bay", first.Comparison.Title);
        Assert.Empty(_root.GetFileSystemInfos());
        slot.Save();
        Assert.True(slot.CanForget);
        Assert.Null(Store.Load(1));
        var restored = new HuntSlotViewModel(3, Store);
        Assert.Equal(2, restored.Setups.Count);
        Assert.Equal("Bay", restored.Selected.Estimates.Title);
        Assert.Empty(restored.Selected.Estimates.Paste);
        Assert.Empty(restored.Selected.Runs.Hunt);
        restored.Forget();
        Assert.False(restored.CanForget);
        Assert.Null(Store.Load(3));
        Assert.Equal("Bay", restored.Selected.Estimates.Title);
    }

    [Fact]
    public void EstimatesReplaceOneAreaAndBadBatchesChangeNothing()
    {
        var list = new HuntSlotViewModel(1, Store).Selected.Estimates;
        list.Batch = true;
        list.Paste = "Bay;5;5\nPass;2;7";
        Assert.True(list.Submit());
        list.Paste = "BAY;0;2\nBay;1;4";
        Assert.False(list.Submit());
        Assert.NotEmpty(list.Error);
        Assert.Equal("Bay", list.Title);
        list.Paste = "BAY;0;2\nHill;NaN;0";
        Assert.False(list.Submit());
        Assert.Equal("Bay", list.Title);
        list.Batch = false;
        list.Hunt = " bay ";
        list.Experience = "1";
        list.Coins = "10";
        Assert.True(list.Submit());
        Assert.Empty(list.Error);
        Assert.Equal(2, list.Samples.Count);
        Assert.Equal("Pass", list.Title);
        list.Goal = HuntGoal.Gold;
        Assert.Equal("bay", list.Title);
        Assert.Contains("3 gold/h ahead", list.Description);
        list.DeathFree = true;
        Assert.False(list.DeathFree);
    }

    [Fact]
    public void MapLeadersFollowTheGoalAndEstimatesReplaceOnlyTheCorrectMap()
    {
        var slot = new HuntSlotViewModel(1, Store);
        var list = slot.Selected.Estimates;
        list.Batch = true;
        list.Paste = "Bay;North;1.2B;3M;500;6%;1/2000\nBay;South;2M;4M;700;2;0.4\nHill;North;80M;9M;600;1;";
        Assert.True(list.Submit());
        Assert.Equal(["All maps", "North", "South"], list.Maps.Select(m => m.Label));
        Assert.Equal(["1.2B", "1.2B", "2M"], list.Maps.Select(m => m.Best));
        Assert.Equal("North", list.LeaderMap);
        list.Goal = HuntGoal.Shiny;
        Assert.Equal("South", list.LeaderMap);
        Assert.Equal(["0.4", "0.25", "0.4"], list.Maps.Select(m => m.Best));
        list.SelectedMap = "north";
        var row = Assert.Single(list.Rows);
        Assert.Equal("0.25", row.Shiny);
        Assert.Equal("500", row.Kills);
        Assert.Equal("6%", row.Risk);
        Assert.Equal("North", Assert.Single(list.Maps, m => m.Selected).Label);
        list.Batch = false;
        list.Hunt = "bay";
        list.Map = "NORTH";
        list.Experience = "25";
        list.Coins = "80";
        list.Kills = "160";
        list.Risk = "4";
        list.Shinies = "1/1000";
        Assert.True(list.Submit());
        Assert.Equal(3, list.Samples.Count);
        Assert.Equal("0.16", Assert.Single(list.Rows).Shiny);
        list.SelectedMap = null;
        Assert.Equal("South", list.LeaderMap);
        slot.Save();
        var restored = new HuntSlotViewModel(1, Store).Selected.Estimates;
        Assert.Equal(list.Samples, restored.Samples);
    }

    [Fact]
    public void UnknownRatesStayDistinctFromZeroAndMissingShiniesRemainEditable()
    {
        var list = new HuntSlotViewModel(1, Store).Selected.Estimates;
        list.Batch = true;
        list.Paste = "Hill;5;1\nBay;North;6;2;0;0;0";
        Assert.True(list.Submit());
        var unknown = list.Rows.Single(row => row.Hunt == "Hill");
        Assert.Equal("—", unknown.Kills);
        Assert.Equal("—", unknown.Risk);
        Assert.Equal("—", unknown.Shiny);
        var known = list.Rows.Single(row => row.Hunt == "Bay");
        Assert.Equal("0", known.Shiny);
        Assert.Equal("0%", known.Risk);
        list.SelectedMap = "";
        list.Goal = HuntGoal.Shiny;
        Assert.True(list.Empty);
        Assert.Null(list.Leader);
        Assert.Contains("shiny", list.Description);
        list.ShowEntries = true;
        var entry = Assert.Single(list.Rows);
        list.Remove(entry.Sample!);
        Assert.Null(list.SelectedMap);
        Assert.Equal("Bay", list.Title);
    }

    [Fact]
    public void AThreeWayTieHasNoArbitraryWinner()
    {
        var list = new HuntSlotViewModel(1, Store).Selected.Estimates;
        list.Batch = true;
        list.Paste = "Park;40;1\nHill;40;2\nBay;40;3\nTrail;5;6";
        Assert.True(list.Submit());
        Assert.Equal("Tied for first", list.Title);
        Assert.Contains("3 hunts share the lead", list.Description);
        list.Goal = HuntGoal.Gold;
        Assert.Equal("Trail", list.Title);
    }

    [Fact]
    public void IdenticalRunsRemainIndividuallyRemovableAndFilterNeverHidesRawEntries()
    {
        var list = new HuntSlotViewModel(1, Store).Selected.Runs;
        list.Batch = true;
        list.Paste = "Park;30;8;10\nPark;30;8;10\nBay;50;2;1;0";
        Assert.True(list.Submit());
        Assert.Equal("Park", list.Title);
        list.DeathFree = true;
        Assert.Equal("Bay", list.Title);
        Assert.Contains("Only eligible hunt", list.Description);
        list.ShowEntries = true;
        Assert.Equal(3, list.Rows.Count);
        list.Remove(list.Rows[1].Sample!);
        Assert.Equal(2, list.Rows.Count);
        list.Remove(list.Rows[0].Sample!);
        Assert.Equal("No matching hunts", list.Title);
        Assert.Single(list.Rows);
        list.Clear();
        Assert.True(list.Empty);
        Assert.False(list.ShowEntries);
        Assert.Empty(list.Samples);
    }

    [Fact]
    public void CapacityIsCheckedAgainstExistingRowsBeforeChangingTheList()
    {
        var list = new HuntSlotViewModel(1, Store).Selected.Runs;
        list.Batch = true;
        list.Paste = string.Join('\n', Enumerable.Repeat("Pass;10;1;4", HuntStore.MaxRows));
        Assert.True(list.Submit());
        list.Paste = "Bay;10;4;6";
        Assert.False(list.Submit());
        Assert.Equal(HuntStore.MaxRows, Assert.Single(list.Ranking).Samples);
        Assert.NotEmpty(list.Paste);
    }

    [Fact]
    public void AFailedLoadCannotSilentlyOverwriteASavedComparison()
    {
        var dir = _root.CreateSubdirectory("Hunts");
        var file = Path.Combine(dir.FullName, "Slot-1.json");
        File.WriteAllText(file, "unknown format");
        var slot = new HuntSlotViewModel(1, Store);
        Assert.False(slot.CanSave);
        slot.Save();
        Assert.Equal("unknown format", File.ReadAllText(file));
        slot.Forget();
        Assert.True(slot.CanSave);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void SetupNamesAreUniqueAndTheLastSetupRemainsUsable()
    {
        var slot = new HuntSlotViewModel(1, Store);
        Assert.NotNull(slot.NameSetup("   ", true));
        Assert.NotNull(slot.NameSetup(new string('A', HuntStore.MaxNameLength + 1), true));
        Assert.Null(slot.NameSetup("First", false));
        Assert.NotNull(slot.NameSetup(" first", true));
        Assert.Null(slot.NameSetup("Second", true));
        Assert.NotNull(slot.NameSetup("FIRST", false));
        slot.RemoveSetup();
        slot.RemoveSetup();
        Assert.Equal("First", Assert.Single(slot.Setups).Name);
        Assert.Same(slot.Selected, slot.Setups[0]);
    }
}
