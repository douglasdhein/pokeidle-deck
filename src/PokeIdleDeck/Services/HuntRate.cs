using System.Globalization;
using System.Text.RegularExpressions;

namespace PokeIdleDeck.Services;

internal static partial class HuntRate
{
    // Match one complete value. Decimal.TryParse alone accepts malformed thousands groups.
    [GeneratedRegex(@"\A(?:[≈~] *)?(?:\+ *)?" +
        @"(?<number>[0-9]+(?:[.,][0-9]+)?|" +
        @"[1-9][0-9]{0,2}(?:\.[0-9]{3})+(?:,[0-9]+)?|" +
        @"[1-9][0-9]{0,2}(?:,[0-9]{3})+(?:\.[0-9]+)?|" +
        @"[1-9][0-9]{0,2}(?: [0-9]{3})+(?:[.,][0-9]+)?)" +
        @" *(?<unit>[a-zA-Z]*)\z")]
    private static partial Regex Token();

    internal static decimal? Parse(string? text)
    {
        if (text is null or { Length: > 64 }) return null;
        var match = Token().Match(text.Trim().Replace('\u00A0', ' ').Replace('\u202F', ' '));
        if (!match.Success) return null;

        decimal multiplier = match.Groups["unit"].Value.ToLowerInvariant() switch
        {
            "" => 1m,
            "k" or "mil" => 1_000m,
            "m" or "mi" => 1_000_000m,
            "b" or "bi" => 1_000_000_000m,
            "t" or "tri" => 1_000_000_000_000m,
            _ => 0m
        };
        if (multiplier == 0) return null;

        var number = match.Groups["number"].Value;
        int first = number.AsSpan().IndexOfAny('.', ',', ' ');
        // A lone separator in 1.234 denotes thousands, but 0.123 and 1.234M are fractional.
        if (first >= 0 && (number[first] == ' ' || number.AsSpan(first + 1).ContainsAny('.', ',') ||
            multiplier == 1 && first <= 3 && number[0] != '0' && number.Length - first == 4))
            number = number.Replace(number[first].ToString(), "");

        // Reject excess precision before decimal parsing can silently round a tiny rate to zero.
        if (number.TrimStart('0').Count(char.IsAsciiDigit) > 28 ||
            !decimal.TryParse(number.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value) || value > HuntRanker.MaxTotal / multiplier)
            return null;
        return value * multiplier;
    }
}
