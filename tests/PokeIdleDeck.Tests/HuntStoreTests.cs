using System.IO;
using System.Text.Json;
using PokeIdleDeck.Models;
using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class HuntStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("pokeidle-deck-hunts-");
    private HuntStore Store => new(_directory.FullName);
    private string Hunts => Path.Combine(_directory.FullName, "Hunts");
    private string FirstFile => Path.Combine(Hunts, "Slot-1.json");

    public void Dispose() => _directory.Delete(recursive: true);

    [Theory]
    [InlineData(0)]
    [InlineData(Preferences.SlotCount + 1)]
    public void EveryOperationRejectsUnknownSlots(int slot)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Store.Load(slot));
        Assert.Throws<ArgumentOutOfRangeException>(() => Store.Save(slot, [new("Test", [], [])]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Store.Delete(slot));
        Assert.Empty(_directory.GetFileSystemInfos());
    }

    [Fact]
    public void OnlyExplicitSavesCreateFilesAndForgettingOneSlotPreservesTheOthers()
    {
        Assert.Null(Store.Load(1));
        Store.Delete(1);
        Assert.Empty(_directory.GetFileSystemInfos());

        var estimate = new HuntSample("Forest", 60, 100.5m, -3, null);
        HuntSample[] runs = [new("Forest", 0.01m, 1, 0, null), new("FOREST", 25, 3, -2.25m, 0)];
        Store.Save(1, [new(@"..\Slot-4", [estimate], runs), new("Second", [estimate], [])]);
        Assert.Equal(FirstFile, Assert.Single(Directory.GetFiles(Hunts)));
        Assert.Null(Store.Load(4));
        var loaded = Store.Load(1)!;
        Assert.Equal([@"..\Slot-4", "Second"], loaded.Select(setup => setup.Name));
        Assert.Equal(estimate, Assert.Single(loaded[0].Estimates));
        Assert.Equal(runs, loaded[0].Runs);
        Assert.Empty(loaded[1].Runs);

        Store.Save(4, [new("Other", [], [])]);
        Store.Delete(1);
        Store.Delete(1);
        Assert.False(File.Exists(FirstFile));
        Assert.Null(Store.Load(1));
        Assert.Equal("Other", Assert.Single(Store.Load(4)!).Name);
    }

    [Fact]
    public void VersionOneLoadsWithUnknownMetricsAndUpgradesOnlyOnExplicitSave()
    {
        const string json = """
            {"Version":1,"Setups":[{
              "Name":"Old",
              "Estimates":[{"Hunt":"Bay","Minutes":60,"Experience":25,"Gold":5,"Deaths":null}],
              "Runs":[{"Hunt":"Bay","Minutes":10,"Experience":4,"Gold":-1,"Deaths":0}]
            }]}
            """;
        Directory.CreateDirectory(Hunts);
        File.WriteAllText(FirstFile, json);
        var setup = Assert.Single(Store.Load(1)!);
        Assert.Equal(json, File.ReadAllText(FirstFile));
        var estimate = Assert.Single(setup.Estimates);
        Assert.Equal(new HuntSample("Bay", 60, 25, 5, null), estimate);
        Assert.Equal(new HuntSample("Bay", 10, 4, -1, 0), Assert.Single(setup.Runs));

        var other = estimate with { Map = "East", Kills = 1.5m, Risk = 0, Shinies = 0.025m };
        var run = new HuntSample("bay", 10, 0, 0, null, "East", 0, 1.2m, 0);
        Store.Save(1, [new(setup.Name, [estimate, other], [.. setup.Runs, run])]);
        using var saved = JsonDocument.Parse(File.ReadAllBytes(FirstFile));
        Assert.Equal(2, saved.RootElement.GetProperty("Version").GetInt32());
        var loaded = Assert.Single(Store.Load(1)!);
        Assert.Equal(new[] { estimate, other }, loaded.Estimates);
        Assert.Equal(new[] { setup.Runs[0], run }, loaded.Runs);
    }

    [Fact]
    public void ReplacementIsAtomicAndCleansUpAfterFileSharingErrors()
    {
        Store.Save(1, [new("First", [], [])]);
        using (File.Open(FirstFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => Store.Load(1));
            var failure = Record.Exception(() => Store.Save(1, [new("Blocked", [], [])]));
            Assert.True(failure is IOException or UnauthorizedAccessException);
        }
        Assert.Equal(FirstFile, Assert.Single(Directory.GetFiles(Hunts)));
        Assert.Equal("First", Assert.Single(Store.Load(1)!).Name);

        Store.Save(1, [new("Replacement", [], [])]);
        Assert.Equal("Replacement", Assert.Single(Store.Load(1)!).Name);
        Assert.Equal(FirstFile, Assert.Single(Directory.GetFiles(Hunts)));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"Version":0,"Setups":[{"Name":"A","Estimates":[],"Runs":[]}]}""")]
    [InlineData("""{"Version":3,"Setups":[{"Name":"A","Estimates":[],"Runs":[]}]}""")]
    [InlineData("""{"Version":1,"Version":1,"Setups":[{"Name":"A","Estimates":[],"Runs":[]}]}""")]
    [InlineData("""{"Version":1,"Setups":[{"Name":"A","Estimates":[],"Runs":[]}],"Other":1}""")]
    [InlineData("""{"Version":1,"Setups":[{"Name":"A","Estimates":[],"Runs":[{"Hunt":"X","Minutes":5}]}]}""")]
    [InlineData("""{"Version":1,"Setups":[{"Name":"A","Estimates":[],"Runs":[{"Hunt":"X","Minutes":5,"Experience":1,"Gold":2,"Deaths":0,"Map":"North"}]}]}""")]
    public void UnreadableSnapshotsArePreservedUntilExplicitlyForgotten(string json)
    {
        Directory.CreateDirectory(Hunts);
        File.WriteAllText(FirstFile, json);
        Assert.ThrowsAny<JsonException>(() => Store.Load(1));
        Assert.Equal(json, File.ReadAllText(FirstFile));
        Store.Delete(1);
        Assert.Null(Store.Load(1));
    }

    [Fact]
    public void ValidJsonLargerThanEightMiBIsRejected()
    {
        Store.Save(1, [new("Test", [], [])]);
        File.AppendAllText(FirstFile, new string(' ', 8 * 1024 * 1024));
        Assert.ThrowsAny<JsonException>(() => Store.Load(1));
    }

    [Fact]
    public void BothSourcesCanReachTheirLimitsInEverySetup()
    {
        var rows = Enumerable.Range(1, HuntStore.MaxRows)
            .Select(i => new HuntSample(i.ToString().PadLeft(HuntRanker.MaxHuntLength, '界'),
                60, HuntRanker.MaxTotal, -HuntRanker.MaxTotal, null,
                new string('界', HuntRanker.MaxMapLength), HuntRanker.MaxTotal, 100, HuntRanker.MaxTotal)).ToArray();
        var setups = Enumerable.Range(1, HuntStore.MaxSetups)
            .Select(i => new HuntSetup(i.ToString().PadLeft(HuntStore.MaxNameLength, '界'), rows, rows)).ToArray();
        Store.Save(1, setups);
        var loaded = Store.Load(1)!;
        Assert.Equal(HuntStore.MaxSetups, loaded.Length);
        Assert.Equal(rows, loaded[^1].Estimates);
        Assert.Equal(rows, loaded[^1].Runs);
    }

    [Fact]
    public void SaveAndLoadEnforceTheSameSetupAndSampleRules()
    {
        var setup = new HuntSetup("Test", [], []);
        var sample = new HuntSample("Forest", 60, 10, 15, null);
        var tooMany = Enumerable.Range(1, HuntStore.MaxRows + 1)
            .Select(i => sample with { Hunt = $"Hunt {i}" }).ToArray();
        HuntSetup[][] invalid =
        [
            null!, [], [null!], [setup, setup with { Name = "TEST" }],
            Enumerable.Range(1, HuntStore.MaxSetups + 1).Select(i => new HuntSetup($"Setup {i}", [], [])).ToArray(),
            [new(null!, [], [])], [new("", [], [])], [new(" A ", [], [])], [new("A\nB", [], [])],
            [new(new string('A', HuntStore.MaxNameLength + 1), [], [])],
            [new("A", null!, [])], [new("A", [], null!)], [new("A", [null!], [])], [new("A", [], [null!])],
            [new("A", tooMany, [])], [new("A", [], tooMany)],
            [new("A", [sample, sample with { Hunt = "forest" }], [])],
            [new("A", [sample with { Map = "Hill" }, sample with { Map = "HILL", Hunt = "forest" }], [])],
            [new("A", [sample with { Minutes = 59 }], [])],
            [new("A", [sample with { Deaths = 0 }], [])],
            [new("A", [sample with { Hunt = "Forest " }], [])],
            [new("A", [sample with { Experience = -1 }], [])],
            [new("A", [sample with { Map = null! }], [])],
            [new("A", [sample with { Map = "North " }], [])],
            [new("A", [sample with { Map = "North\tEast" }], [])],
            [new("A", [sample with { Map = new string('x', HuntRanker.MaxMapLength + 1) }], [])],
            [new("A", [sample with { Kills = -1 }], [])],
            [new("A", [sample with { Shinies = HuntRanker.MaxTotal + 1 }], [])],
            [new("A", [sample with { Risk = 100.01m }], [])],
            [new("A", [], [sample with { Risk = -1 }])],
            [new("A", [], [sample with { Kills = 0.1m }])],
            [new("A", [], [sample with { Shinies = 0.5m }])],
            [new("A", [], [sample with { Minutes = 0.009m }])],
            [new("A", [], [sample with { Deaths = -1 }])],
            [new("A", [], [sample with { Hunt = " Forest" }])]
        ];

        Store.Save(1, [setup]);
        foreach (var setups in invalid)
        {
            Assert.ThrowsAny<JsonException>(() => Store.Save(1, setups));
            var json = JsonSerializer.Serialize(new { Version = 2, Setups = setups });
            File.WriteAllText(Path.Combine(Hunts, "Slot-2.json"), json);
            Assert.ThrowsAny<JsonException>(() => Store.Load(2));
        }
        Assert.Equal(setup.Name, Assert.Single(Store.Load(1)!).Name);
    }
}
