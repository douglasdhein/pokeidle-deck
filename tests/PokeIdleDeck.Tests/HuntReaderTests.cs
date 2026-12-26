using System.Text.Json;
using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class HuntReaderTests
{
    private static readonly HuntOpponent Foe = new(2, 100, 50, true, [100]);
    private static readonly HuntTarget Target = new("Nidoran♀", "Kanto", 10, 5000, 800, 900, [Foe]);
    private static readonly HuntProjection Input = new("Abra", 25, 10, 1, 500, 21, .00004, [500], [Target]);

    [Fact]
    public void AcceptsACompleteCatalogueAndKeepsRepeatedAreasSeparate()
    {
        var areas = Enumerable.Range(1, 1049).Select(i => Target with
        {
            Hunt = i < 3 ? "Farfetch'd" : $"Area {i}",
            Level = i
        }).ToArray();
        var snapshot = Assert.IsType<HuntSnapshot>(HuntProjection.Parse(
            JsonSerializer.Serialize(Input with { Targets = areas, Total = areas.Length })));
        Assert.Equal("Abra", snapshot.Pokemon);
        Assert.Equal(1049, snapshot.Hunts.Count);
        Assert.Equal(10, snapshot.Hunts.Count(h => h.Unlocked));
        Assert.Equal("Farfetch'd (2)", snapshot.Hunts[1].Hunt);
        Assert.All(snapshot.Hunts, row => Assert.Equal(5000, row.Experience));
    }

    [Fact]
    public void MalformedRowsCannotBecomeRecommendations()
    {
        var items = new HuntTarget[]
        {
            Target, Target with { Hunt = "../outside" }, Target with { Map = "fake/map" },
            Target with { Kills = 0 }, Target with { Gold = double.MaxValue },
            Target with { Opponents = [Foe with { Damage = [] }] },
            Target with { Opponents = [Foe with { Incoming = -2 }] },
            Target with { Opponents = [Foe with { Health = 0 }] },
            Target with { Opponents = [Foe with { Weight = 0 }] }
        };
        var result = HuntProjection.Parse(JsonSerializer.Serialize(Input with { Targets = items, Total = items.Length }));
        Assert.NotNull(result);
        Assert.Equal(items.Length, result.Total);
        Assert.Equal("Nidoran♀", Assert.Single(result.Hunts).Hunt);
    }

    [Fact]
    public void RejectsIncompleteOrImplausibleProjections()
    {
        foreach (var bad in new[] { Input with { Pokemon = "" }, Input with { Level = -1 },
            Input with { Total = 1501 }, Input with { Total = 0 }, Input with { ShinyChance = 2 },
            Input with { SpeedIv = -1 }, Input with { MaxHp = 0 }, Input with { Cooldowns = [-1] },
            Input with { Cooldowns = new double[65] }, Input with { Targets = [] } })
            Assert.Null(HuntProjection.Parse(JsonSerializer.Serialize(bad)));
        foreach (var malformed in new[] { null, "null", "{}", "[", new string('x', 4_000_001) })
            Assert.Null(HuntProjection.Parse(malformed));
    }

    [Fact]
    public async Task NoAccessWhenSlotIsInactive()
    {
        Assert.Null(await HuntReader.ReadAsync((_, _) => throw new InvalidOperationException(), () => false));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task DiscardsInFlightSnapshotsAndAlwaysReleasesHandles(int changeAfter)
    {
        var requests = new List<string>();
        string? group = null;
        var current = true;
        Task<string> Call(string method, string json)
        {
            using var request = JsonDocument.Parse(json);
            var fields = request.RootElement;
            requests.Add(method);
            if (method == "Runtime.releaseObjectGroup")
            {
                Assert.NotNull(group);
                Assert.Equal(group, fields.GetProperty("objectGroup").GetString());
                return Task.FromResult("{}");
            }
            Assert.True(current);
            if (requests.Count == changeAfter) current = false;
            if (method == "Runtime.evaluate")
            {
                group = fields.GetProperty("objectGroup").GetString();
                Assert.Contains(HuntReader.PageCheck, fields.GetProperty("expression").GetString());
                return Task.FromResult("""{"result":{"type":"function","objectId":"card"}}""");
            }
            var id = fields.GetProperty("objectId").GetString();
            if (method == "Runtime.getProperties")
            {
                Assert.False(fields.GetProperty("generatePreview").GetBoolean());
                Assert.True(id is "card" or "scopes");
                return Task.FromResult(id == "card"
                    ? """{"internalProperties":[{"name":"[[Scopes]]","value":{"objectId":"scopes"}}]}"""
                    : """{"result":[{"value":{"objectId":"module","description":"Module"}}]}""");
            }
            Assert.Equal("Runtime.callFunctionOn", method);
            Assert.Equal("module", id);
            Assert.Contains(HuntReader.PageCheck, fields.GetProperty("functionDeclaration").GetString());
            return Task.FromResult(JsonSerializer.Serialize(new { result = new { value = Input } }));
        }
        Assert.Null(await HuntReader.ReadAsync(Call, () => current));
        Assert.Equal(changeAfter + 1, requests.Count);
        Assert.Equal("Runtime.releaseObjectGroup", requests[^1]);
    }
}
