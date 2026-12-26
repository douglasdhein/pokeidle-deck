namespace PokeIdleDeck.Services;

internal enum HuntGoal { Experience, Gold, Balanced, Shiny }

internal sealed record HuntSample(
    string Hunt,
    decimal Minutes,
    decimal Experience,
    decimal Gold,
    int? Deaths,
    string Map = "",
    decimal? Kills = null,
    decimal? Risk = null,
    decimal? Shinies = null);

internal sealed record HuntResult(
    string Hunt,
    decimal Minutes,
    decimal ExperiencePerHour,
    decimal GoldPerHour,
    decimal? DeathsPerHour,
    decimal Score,
    int Samples,
    string Map = "",
    decimal? KillsPerHour = null,
    decimal? Risk = null,
    decimal? ShiniesPerHour = null);

internal static class HuntRanker
{
    internal const int MaxHuntLength = 80;
    internal const int MaxMapLength = 32;
    internal const decimal MaxMinutes = 100_000m;
    internal const decimal MaxTotal = 1_000_000_000_000_000m;
    internal const int MaxDeaths = 1_000_000;

    // Control characters cannot appear in either label. Compare keys with OrdinalIgnoreCase.
    internal static string Key(HuntSample sample) => $"{sample.Hunt.Trim()}\u001F{sample.Map.Trim()}";

    internal static bool IsValid(HuntSample? sample)
    {
        if (sample is null || string.IsNullOrWhiteSpace(sample.Hunt) ||
            sample.Hunt.Trim().Length > MaxHuntLength || sample.Hunt.Any(char.IsControl) ||
            sample.Map is null || sample.Map.Trim().Length > MaxMapLength || sample.Map.Any(char.IsControl) ||
            sample.Minutes is <= 0 or > MaxMinutes ||
            sample.Experience is < 0 or > MaxTotal ||
            sample.Gold is < -MaxTotal or > MaxTotal ||
            sample.Kills is < 0 or > MaxTotal ||
            sample.Risk is < 0 or > 100 ||
            sample.Shinies is < 0 or > MaxTotal ||
            sample.Deaths is < 0 or > MaxDeaths)
            return false;

        // A very small positive duration can still overflow a decimal hourly rate.
        var largest = Math.Max(Math.Max(sample.Experience, Math.Abs(sample.Gold)), sample.Deaths ?? 0);
        largest = Math.Max(largest, Math.Max(sample.Kills ?? 0, sample.Shinies ?? 0));
        return sample.Minutes >= 1 || 60 * largest <= decimal.MaxValue * sample.Minutes;
    }

    internal static IReadOnlyList<HuntResult> Rank(
        IEnumerable<HuntSample> samples, HuntGoal goal, bool deathFreeOnly = false, string? map = null)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (!Enum.IsDefined(goal))
            throw new ArgumentOutOfRangeException(nameof(goal));

        static string ValidatedKey(HuntSample sample) => IsValid(sample)
            ? Key(sample)
            : throw new ArgumentException("Invalid hunt sample.", nameof(samples));

        map = map?.Trim();
        var eligible = samples
            .GroupBy(ValidatedKey, StringComparer.OrdinalIgnoreCase)
            .Select(Summarize)
            .Where(result => map is null || result.Map.Equals(map, StringComparison.OrdinalIgnoreCase))
            .Where(result => !deathFreeOnly || result.DeathsPerHour == 0)
            .Where(result => goal != HuntGoal.Shiny || result.ShiniesPerHour.HasValue)
            .ToArray();
        if (eligible.Length == 0)
            return [];

        var bestExperience = eligible.Max(result => result.ExperiencePerHour);
        var bestGold = eligible.Max(result => result.GoldPerHour);
        var bestShinies = eligible.Max(result => result.ShiniesPerHour) ?? 0;
        var metrics = (bestExperience > 0 ? 1 : 0) + (bestGold > 0 ? 1 : 0);

        // Scores run from 0 to 100 relative to eligible leaders. Losses earn zero gold points.
        decimal Score(HuntResult result)
        {
            var experience = Percentage(result.ExperiencePerHour, bestExperience);
            var gold = Percentage(result.GoldPerHour, bestGold);
            return goal switch
            {
                HuntGoal.Experience => experience,
                HuntGoal.Gold => gold,
                HuntGoal.Shiny => Percentage(result.ShiniesPerHour!.Value, bestShinies),
                _ => metrics > 0 ? (experience + gold) / metrics : 0
            };
        }

        // Rank single goals by the measured rate so losses remain distinguishable at zero points.
        return eligible
            .Select(result => result with { Score = Score(result) })
            .OrderByDescending(result => goal switch
            {
                HuntGoal.Experience => result.ExperiencePerHour,
                HuntGoal.Gold => result.GoldPerHour,
                HuntGoal.Shiny => result.ShiniesPerHour!.Value,
                _ => result.Score
            })
            .ThenByDescending(result => result.Minutes)
            .ThenByDescending(result => goal == HuntGoal.Balanced && bestGold > 0
                ? Math.Min(0, result.GoldPerHour) : 0)
            .ThenBy(result => result.Hunt, StringComparer.OrdinalIgnoreCase)
            .ThenBy(result => result.Map, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static decimal Percentage(decimal value, decimal best) => value > 0 ? value / best * 100 : 0;

    private static HuntResult Summarize(IGrouping<string, HuntSample> group)
    {
        decimal minutes = 0, experience = 0, gold = 0;
        decimal? deaths = 0, kills = 0, risk = 0, shinies = 0;
        int count = 0;
        foreach (var sample in group)
        {
            minutes += sample.Minutes;
            experience += sample.Experience;
            gold += sample.Gold;
            // Each optional metric stays unknown if any run omitted it.
            deaths += sample.Deaths;
            kills += sample.Kills;
            shinies += sample.Shinies;
            risk = risk is { } previous && sample.Risk is { } current ? Math.Max(previous, current) : null;
            count++;
        }

        var first = group.First();
        return new HuntResult(first.Hunt.Trim(), minutes, experience * 60 / minutes, gold * 60 / minutes,
            deaths * 60 / minutes, 0, count, first.Map.Trim(), kills * 60 / minutes, risk, shinies * 60 / minutes);
    }
}
