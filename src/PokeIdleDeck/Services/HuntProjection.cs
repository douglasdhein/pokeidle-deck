using System.Text.Json;

namespace PokeIdleDeck.Services;

// Only the projected hunt data crosses the browser boundary. Never deserialize a player or a game state.
internal sealed record HuntProjection(string Pokemon, int Level, int TrainerLevel, int Total, double MaxHp,
    double SpeedIv, double? ShinyChance, double[] Cooldowns, HuntTarget[] Targets)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { RespectRequiredConstructorParameters = true };
    private const int MaxTargets = 1500;
    private const double MaxStat = 1e15;

    internal static HuntSnapshot? Parse(string? json)
    {
        if (json is not { Length: > 2 and <= 4_000_000 }) return null;
        try
        {
            var data = JsonSerializer.Deserialize<HuntProjection>(json, JsonOptions);
            if (data is null || !ValidName(data.Pokemon) || !ValidLevel(data.Level) || !ValidLevel(data.TrainerLevel)
                || data.MaxHp is < 1 or > MaxStat || data.SpeedIv is < 0 or > 100
                || data.ShinyChance is < 0 or > 1 || data.Total is < 1 or > MaxTargets
                || data.Cooldowns is not { Length: > 0 and <= 64 }
                || data.Cooldowns.Any(cd => cd is < 0 or > 3_600_000)
                || data.Targets is not { Length: > 0 } || data.Targets.Length > data.Total) return null;

            var remainingMoves = 100_000;
            var hunts = new List<VisibleHunt>(data.Targets.Length);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var target in data.Targets)
            {
                if (target is null || !ValidName(target.Hunt) || !ValidLevel(target.Level) ||
                    target.Map is not { Length: > 0 and <= HuntRanker.MaxMapLength } || !target.Map.All(char.IsAsciiLetter) ||
                    target.Experience is < 0 or > MaxStat || target.Gold is < 0 or > MaxStat ||
                    target.Kills is < 1 or > 10000 || target.Opponents is not { Length: > 0 and <= 32 } ||
                    target.Opponents.Any(mob => mob is null || mob.Weight is < 1 or > 1_000_000 ||
                        mob.Health is <= 0 or > MaxStat || mob.Incoming is < 0 or > MaxStat ||
                        mob.Damage == null || mob.Damage.Length != data.Cooldowns.Length ||
                        mob.Damage.Any(d => d is < 0 or > MaxStat))) continue;

                remainingMoves -= target.Opponents.Length * data.Cooldowns.Length;
                if (remainingMoves < 0) return null;
                var label = target.Hunt;
                var sequence = 1;
                while (!names.Add($"{target.Map}/{label}"))
                    label = $"{target.Hunt} ({++sequence})";
                hunts.Add(HuntForecast.Estimate(target with { Hunt = label }, data));
            }
            return hunts.Count == 0 ? null : new(data.Pokemon, data.Level, data.TrainerLevel, data.Total, hunts);
        }
        catch (JsonException) { return null; }
    }

    private static bool ValidLevel(int value) => value is > 0 and <= 10_000_000;
    private static bool ValidName(string? value) => value is { Length: > 0 and <= 64 }
        && value == value.Trim() && VisibleHunts.NamePattern().IsMatch(value);
}

internal sealed record HuntTarget(string Hunt, string Map, int Level, double Experience, double Gold,
    double Kills, HuntOpponent[] Opponents);
internal sealed record HuntOpponent(double Weight, double Health, double Incoming, bool? Eligible, double[] Damage);
