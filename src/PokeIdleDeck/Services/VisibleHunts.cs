using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PokeIdleDeck.Services;

internal sealed record VisibleHunt(string Hunt, string Map, int Level, decimal? Experience, decimal? Gold,
    decimal? Kills = null, decimal? Risk = null, decimal? Shinies = null, bool Unlocked = true);

internal sealed record HuntSnapshot(string Pokemon, int Level, int TrainerLevel, int Total, IReadOnlyList<VisibleHunt> Hunts);

internal static partial class VisibleHunts
{
    private sealed record Reading(string Hunt, string Map, int Level, string? XP, string? Gold);
    private static readonly Lazy<string> Reader = new(() =>
    {
        using var stream = typeof(VisibleHunts).Assembly.GetManifestResourceStream("PokeIdleDeck.VisibleHunts.js")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    // The additional origin check runs in the document that actually executes the
    // request, including when navigation races a dispatcher tick.
    internal static string Script { get; } =
        "location.origin === 'https://pokeidle.io' && /^\\/app\\/?$/.test(location.pathname) ? " + Reader.Value + " : []";
    internal static string PanelReader => Reader.Value;

    internal static bool IsGame(string? address) => NavigationPolicy.Allows(address) &&
        new Uri(address!).AbsolutePath is "/app" or "/app/";

    [GeneratedRegex(@"\A\p{L}[\p{L}\p{M}0-9 .'’♀♂:()!-]{0,63}\z")]
    internal static partial Regex NamePattern();

    internal static IReadOnlyList<VisibleHunt> Parse(string? json)
    {
        if (json is not {Length: > 2 and <= 32768}) return [];
        try
        {
            var rows = JsonSerializer.Deserialize<Reading?[]>(json);
            if (rows is not { Length: > 0 and <= 97 }) return [];
            var result = new List<VisibleHunt>();
            foreach (var row in rows)
            {
                if (row is null || row.Hunt == null || row.Map == null || row.Level is < 1 or > 10_000_000 ||
                    !NamePattern().IsMatch(row.Hunt) || row.Map is { Length: > 0 } &&
                    (row.Map.Length > HuntRanker.MaxMapLength || !row.Map.All(char.IsAsciiLetter))) continue;
                var xp = HuntRate.Parse(row.XP);
                var gold = HuntRate.Parse(row.Gold);
                if (xp == null || gold == null) xp = gold = null;
                result.Add(new(row.Hunt.Trim(), row.Map, row.Level, xp, gold));
            }
            return result;
        }
        catch (JsonException) { return []; }
    }
}
