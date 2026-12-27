using System.IO;
using System.Text.Json;

namespace PokeIdleDeck.Services;

internal enum HuntUnavailable { Loading, NoPokemon, MissingModule, WaitingForRules, Unsupported }

internal static class HuntReader
{
    internal const string PageCheck = GameModuleReader.PageCheck;
    private const string Card = """
        document.querySelector('#p-ativo #ativo-card.ativo-card:not(.vazio)')?.onclick
        """;
    private static readonly string Project = LoadProjection();

    private static string LoadProjection()
    {
        using var stream = typeof(HuntReader).Assembly.GetManifestResourceStream("PokeIdleDeck.HuntSnapshot.js")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("/*GAME_PAGE*/", PageCheck);
    }

    internal static async Task<HuntSnapshot?> ReadAsync(Func<string, string, Task<string>> call, Func<bool> current,
        Action<HuntUnavailable>? onUnavailable = null)
    {
        var reader = new GameModuleReader();
        var data = await reader.ReadAsync(call, current, Card, Project);
        if (!current()) return null;
        if (data is { ValueKind: JsonValueKind.Object } value)
        {
            var raw = value.GetRawText();
            var snapshot = await Task.Run(() => HuntProjection.Parse(raw));
            if (!current()) return null;
            if (snapshot == null) onUnavailable?.Invoke(HuntUnavailable.Unsupported);
            return snapshot;
        }
        onUnavailable?.Invoke(reader.Progress switch
        {
            GameModuleReader.Stage.Handler => HuntUnavailable.NoPokemon,
            GameModuleReader.Stage.Module => HuntUnavailable.MissingModule,
            _ => HuntUnavailable.WaitingForRules
        });
        return null;
    }
}
