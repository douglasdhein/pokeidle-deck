using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;

namespace PokeIdleDeck.Services;

internal static class HuntInput
{
    internal const int MaxRows = 200;
    internal const int MaxTextLength = 32_000;
    internal const decimal MinMinutes = 0.01m;

    internal static bool TryParse(
        string text, bool hourly, out IReadOnlyList<HuntSample> samples, out string error)
    {
        samples = [];
        if (text.Length > MaxTextLength)
        {
            error = Ui.Choose($"Informe até {MaxTextLength} caracteres.", $"Enter at most {MaxTextLength} characters.");
            return false;
        }

        var rows = new List<HuntSample>();
        using var reader = new StringReader(text);
        int lineNumber = 0;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (line.Trim(' ', '\t').Length == 0)
                continue;
            if (rows.Count == MaxRows)
            {
                error = Ui.Choose($"A linha {lineNumber} excede o limite de {MaxRows} registros.",
                    $"Line {lineNumber} exceeds the limit of {MaxRows} rows.");
                return false;
            }

            var fields = line.Split(line.Contains('\t') ? '\t' : ';');
            if (hourly ? fields.Length is not (3 or 7) : fields.Length is not (4 or 5 or 8 or 9))
            {
                var format = hourly
                    ? Ui.Choose("Caça;XP/h;Ouro/h ou Caça;Mapa;XP/h;Ouro/h;Abates/h;Risco;Shiny/h",
                        "Hunt;XP/h;Gold/h or Hunt;Map;XP/h;Gold/h;Kills/h;Risk;Shiny/h")
                    : Ui.Choose("Caça;Minutos;XP;Ouro[;Mortes] ou Caça;Mapa;Minutos;XP;Ouro;Abates;Risco;Shinies[;Mortes]",
                        "Hunt;Minutes;XP;Gold[;Deaths] or Hunt;Map;Minutes;XP;Gold;Kills;Risk;Shinies[;Deaths]");
                error = Ui.Choose($"Na linha {lineNumber}, use o formato {format}. Tabulações também separam campos.",
                    $"Line {lineNumber} must follow {format}. Tabs also work as separators.");
                return false;
            }

            bool extended = fields.Length >= 7;
            int xpIndex = (hourly ? 1 : 2) + (extended ? 1 : 0);
            if (!TryCreate(fields[0], hourly ? "" : fields[xpIndex - 1], fields[xpIndex], fields[xpIndex + 1],
                fields.Length is 5 or 9 ? fields[^1] : "", hourly, out var sample, out var reason,
                map: extended ? fields[1] : "", kills: extended ? fields[xpIndex + 2] : "",
                risk: extended ? fields[xpIndex + 3] : "", shinies: extended ? fields[xpIndex + 4] : ""))
            {
                error = $"{Ui.Choose("Linha", "Line")} {lineNumber} — {reason}";
                return false;
            }
            rows.Add(sample);
        }

        if (rows.Count == 0)
        {
            error = Ui.Choose("Informe pelo menos uma caça.", "Enter at least one hunt.");
            return false;
        }

        samples = rows;
        error = "";
        return true;
    }

    internal static bool TryCreate(
        string hunt, string minutes, string experience, string gold, string deaths, bool hourly,
        [MaybeNullWhen(false)] out HuntSample sample, out string error,
        string map = "", string kills = "", string risk = "", string shinies = "")
    {
        sample = null;
        string[] fields = [hunt, map, hourly ? "" : minutes, experience, gold, kills, risk, shinies, hourly ? "" : deaths];
        if (fields.Sum(field => (long)field.Length) > MaxTextLength || fields.Any(field => field.Any(char.IsControl)))
        {
            error = Ui.Choose($"Use até {MaxTextLength} caracteres, sem caracteres de controle.",
                $"Use at most {MaxTextLength} characters and no control characters.");
            return false;
        }

        hunt = hunt.Trim();
        if (hunt.Length is 0 or > HuntRanker.MaxHuntLength)
        {
            error = Ui.Choose($"Informe o nome da caça com 1 a {HuntRanker.MaxHuntLength} caracteres.",
                $"Enter a hunt name of 1 to {HuntRanker.MaxHuntLength} characters.");
            return false;
        }
        map = map.Trim();
        if (map.Length > HuntRanker.MaxMapLength)
        {
            error = Ui.Choose($"O nome do mapa pode ter até {HuntRanker.MaxMapLength} caracteres.",
                $"Map must be at most {HuntRanker.MaxMapLength} characters.");
            return false;
        }

        // An hourly estimate already represents one hour and carries no observed death count.
        decimal duration = 60m;
        if (!hourly && (!TryNumber(minutes, false, out duration) || duration is < MinMinutes or > HuntRanker.MaxMinutes))
        {
            var minimum = MinMinutes.ToString(Ui.Culture);
            error = Ui.Choose($"Informe uma duração de {minimum} a {HuntRanker.MaxMinutes} minutos.",
                $"Minutes must be between {minimum} and {HuntRanker.MaxMinutes}.");
            return false;
        }
        if (!TryNumber(experience, true, out var xp) || xp < 0)
        {
            error = Ui.Choose($"Informe um valor de XP entre 0 e {HuntRanker.MaxTotal}.",
                $"XP must be a number between 0 and {HuntRanker.MaxTotal}.");
            return false;
        }
        if (!TryNumber(gold, true, out var goldAmount))
        {
            error = Ui.Choose($"Informe um valor de ouro entre {-HuntRanker.MaxTotal} e {HuntRanker.MaxTotal}.",
                $"Gold must be a number between {-HuntRanker.MaxTotal} and {HuntRanker.MaxTotal}.");
            return false;
        }

        if (!TryCount(kills, hourly, allowSuffix: true, out var killCount))
        {
            error = CountError(hourly ? Ui.Choose("Abates/h", "Kills/h") : Ui.Choose("Abates", "Kills"), hourly);
            return false;
        }

        decimal? riskPercent = null;
        if (!string.IsNullOrWhiteSpace(risk))
        {
            risk = risk.TrimEnd();
            if (risk.EndsWith('%')) risk = risk[..^1];
            if (!TryNumber(risk, false, out var percent) || percent is < 0 or > 100)
            {
                error = Ui.Choose("Deixe Risco em branco ou informe uma porcentagem de 0 a 100.",
                    "Leave Risk blank or enter a percentage from 0 to 100.");
                return false;
            }
            riskPercent = percent;
        }

        decimal? shinyCount;
        if (hourly && shinies.Contains('/'))
        {
            var odds = shinies.Split('/', 2, StringSplitOptions.TrimEntries);
            if (killCount is null || odds[0] != "1" ||
                !decimal.TryParse(odds[1], NumberStyles.None, CultureInfo.InvariantCulture, out var denominator) ||
                denominator is <= 0 or > HuntRanker.MaxTotal)
            {
                error = Ui.Choose($"Para calcular Shiny/h, preencha Abates/h e use 1/N com N inteiro de 1 a {HuntRanker.MaxTotal}.",
                    $"For Shiny/h odds, enter Kills/h and use 1/N with a whole N from 1 to {HuntRanker.MaxTotal}.");
                return false;
            }
            shinyCount = killCount / denominator;
        }
        else if (!TryCount(shinies, hourly, allowSuffix: false, out shinyCount))
        {
            error = CountError(hourly ? "Shiny/h" : "Shinies", hourly);
            return false;
        }

        int? deathCount = null;
        if (!hourly && !string.IsNullOrWhiteSpace(deaths))
        {
            if (!int.TryParse(deaths.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int count)
                || count > HuntRanker.MaxDeaths)
            {
                error = Ui.Choose($"Deixe Mortes em branco ou informe um número inteiro de 0 a {HuntRanker.MaxDeaths}.",
                    $"Leave Deaths blank or enter a whole number from 0 to {HuntRanker.MaxDeaths}.");
                return false;
            }
            deathCount = count;
        }

        sample = new HuntSample(hunt, duration, xp, goldAmount, deathCount, map, killCount, riskPercent, shinyCount);
        error = "";
        return true;
    }

    private static bool TryCount(string text, bool hourly, bool allowSuffix, out decimal? count)
    {
        count = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!TryNumber(text, allowSuffix, out var value) || value < 0 || (!hourly && value % 1 != 0))
            return false;
        count = value;
        return true;
    }

    private static string CountError(string field, bool hourly) =>
        Ui.Choose($"Deixe {field} em branco ou informe um {(hourly ? "número" : "número inteiro")} de 0 a {HuntRanker.MaxTotal}.",
            $"Leave {field} blank or enter a {(hourly ? "number" : "whole number")} from 0 to {HuntRanker.MaxTotal}.");

    private static bool TryNumber(string text, bool allowSuffix, out decimal value)
    {
        text = text.Trim();
        decimal multiplier = 1;
        if (allowSuffix && text.Length > 0)
        {
            multiplier = text[^1] switch
            {
                'k' or 'K' => 1_000m,
                'm' or 'M' => 1_000_000m,
                'b' or 'B' => 1_000_000_000m,
                _ => 1m
            };
            if (multiplier != 1)
                text = text[..^1].TrimEnd();
        }

        const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (!decimal.TryParse(text.Replace(',', '.'), styles, CultureInfo.InvariantCulture, out value) ||
            Math.Abs(value) > HuntRanker.MaxTotal / multiplier)
            return false;
        value *= multiplier;
        return true;
    }
}
