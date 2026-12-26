using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class HuntForecastTests
{
    private static readonly HuntOpponent Foe = new(1, 100, 20, true, [100]);
    private static readonly HuntTarget Area = new("Absol", "Hoenn", 500, 36_000, 9_000, 900, [Foe]);
    private static readonly HuntProjection Player = new("Charizard", 600, 500, 1, 200, 20,
        1d / 24_000, [500], [Area]);

    private static VisibleHunt Estimate(HuntOpponent foe, HuntProjection? player = null) =>
        HuntForecast.Estimate(Area with { Opponents = [foe] }, player ?? Player);

    [Fact]
    public void OneHitUsesNativeRatesAndTrainerDeterminesAvailability()
    {
        var result = Estimate(Foe);
        Assert.Equal(new VisibleHunt("Absol", "Hoenn", 500, 36_000, 9_000, 900, 10, .0375m), result);
        Assert.False(Estimate(Foe, Player with { TrainerLevel = 499 }).Unlocked);
        Assert.True(Estimate(Foe, Player with { Level = 400 }).Unlocked);
    }

    [Fact]
    public void FasterAttacksCanFinishBeforeTheNextCounter()
    {
        var resistant = Foe with { Damage = [40] };
        var threeHits = Estimate(resistant);
        // Three hits at 0, 700 and 1400 ms on top of the 4 s native cycle.
        Assert.Equal(666.67m, threeHits.Kills);
        Assert.Equal(20m, threeHits.Risk);
        Assert.Equal(26_666.67m, threeHits.Experience);
        Assert.Equal(6_666.67m, threeHits.Gold);
        var faster = Estimate(resistant, Player with { SpeedIv = 30 });
        Assert.Equal(692.31m, faster.Kills);
        Assert.Equal(10m, faster.Risk);
        Assert.True(faster.Experience < Estimate(resistant with { Damage = [120] }).Experience);
    }

    [Fact]
    public void ChoosesStrongestReadyMoveAndCarriesCooldownAcrossKills()
    {
        var foe = Foe with { Damage = [50, 120] };
        Assert.Equal(900m, Estimate(foe, Player with { Cooldowns = [500, 4000] }).Kills);
        // The stronger move is ready every other fight. Alternate 4 s and 4.7 s cycles.
        var limited = Player with { Cooldowns = [500, 8000] };
        Assert.Equal(827.59m, Estimate(foe, limited).Kills);
        Assert.Equal(Estimate(foe, limited), Estimate(foe, limited));
    }

    [Fact]
    public void WaitsForCooldownWhenOnlyOtherMoveIsIneffective()
    {
        var foe = Foe with { Damage = [0, 50] };
        var result = Estimate(foe, Player with { Cooldowns = [500, 2000] });
        Assert.Equal(600m, result.Kills);
        Assert.Equal(20m, result.Risk);
    }

    [Fact]
    public void WeightsCycleTimeDamageAndShinyEligibilityBySpawnPoints()
    {
        var mixed = Area with
        {
            Opponents = [Foe with { Weight = 3, Incoming = 0 },
                Foe with { Damage = [50], Eligible = false }]
        };
        var result = HuntForecast.Estimate(mixed, Player with { Cooldowns = [2000] });
        // Average cycle (3 * 4 + 1 * 6) / 4 = 4.5 s, three eligible in four.
        Assert.Equal(800m, result.Kills);
        Assert.Equal(5m, result.Risk);
        Assert.Equal(.025m, result.Shinies);
    }

    [Fact]
    public void DistinguishesUnknownShinyRateFromIneligibleHunts()
    {
        Assert.Null(Estimate(Foe, Player with { ShinyChance = null }).Shinies);
        Assert.Null(Estimate(Foe with { Eligible = null }).Shinies);
        Assert.Equal(0m, Estimate(Foe with { Eligible = false }).Shinies);
        Assert.Equal(0m, HuntForecast.Estimate(Area with { Map = "outland" }, Player).Shinies);
    }

    [Fact]
    public void KeepsImmuneAndUnresolvedHuntsInTheListWithoutRankingThem()
    {
        foreach (var foe in new[] { Foe with { Damage = [0] },
            Foe with { Damage = [1], Health = 129, Incoming = 0 } })
        {
            var result = Estimate(foe);
            Assert.Equal(Area.Hunt, result.Hunt);
            Assert.Null(result.Experience);
            Assert.Null(result.Gold);
            Assert.Null(result.Kills);
            Assert.Null(result.Risk);
            Assert.Null(result.Shinies);
        }
        Assert.Equal(0m, Estimate(Foe with { Incoming = 0 }).Risk);
    }

    [Fact]
    public void LethalMatchupsCannotWinEvenWithLargeRewards()
    {
        var lethal = Estimate(Foe with { Incoming = 100, Damage = [40] });
        Assert.Equal(100m, lethal.Risk);
        Assert.Null(lethal.Experience);
        Assert.Null(lethal.Gold);
        Assert.Null(lethal.Kills);
        Assert.Null(lethal.Shinies);
        var rareThreat = Area with { Opponents = [Foe, Foe with { Weight = .01, Incoming = 300 }] };
        Assert.Null(HuntForecast.Estimate(rareThreat, Player).Experience);
    }
}
