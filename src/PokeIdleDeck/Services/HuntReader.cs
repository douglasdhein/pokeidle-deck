using System.IO;
using System.Text.Json;

namespace PokeIdleDeck.Services;

// In this client the hunt catalogue is module-local. Use a transient, in-process Runtime
// handle to the active card's module. No debugger, subscriptions, remote port or page hooks.
// Only inspect the handler and scope *list* metadata. Never enumerate a scope or the player.
internal static class HuntReader
{
    internal const string PageCheck = """
        window === window.top && document.visibilityState === 'visible' &&
        location.origin === 'https://pokeidle.io' && /^\/app\/?$/.test(location.pathname)
        """;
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
        Action<string>? onUnavailable = null)
    {
        if (!current()) return null;
        var reason = "Waiting for an active Pokémon in the focused game.";
        var complete = false;
        var group = "hunt-" + Guid.NewGuid().ToString("N");
        async Task<JsonElement> Request(string method, object options)
        {
            if (!current()) throw new OperationCanceledException();
            var json = await call("Runtime." + method, JsonSerializer.Serialize(options));
            if (!current()) throw new OperationCanceledException();
            if (json.Length > 4_100_000) throw new JsonException();
            return JsonSerializer.Deserialize<JsonElement>(json);
        }

        try
        {
            var evaluation = await Request("evaluate", new
            {
                expression = $"({PageCheck}) ? {Card} : null",
                objectGroup = group, silent = true, generatePreview = false
            });
            if (!evaluation.TryGetProperty("result", out var handler) ||
                !handler.TryGetProperty("type", out var type) || type.GetString() != "function" ||
                !handler.TryGetProperty("objectId", out var functionId)) return null;

            reason = "Active card detected. The game module is unavailable in this version.";
            var metadata = await Request("getProperties", new
            {
                objectId = functionId.GetString(), ownProperties = true, generatePreview = false
            });
            if (!metadata.TryGetProperty("internalProperties", out var internals)) return null;
            var scopes = Reference(internals, "name", "[[Scopes]]");
            if (scopes == null) return null;
            var list = await Request("getProperties", new
            {
                objectId = scopes, ownProperties = true, generatePreview = false
            });
            if (!list.TryGetProperty("result", out var entries)) return null;
            var module = Reference(entries, "description", "Module");
            if (module == null) return null;

            reason = "Active card detected. Waiting for hunt data and combat rules.";
            var response = await Request("callFunctionOn", new
            {
                objectId = module, functionDeclaration = Project,
                returnByValue = true, silent = true, generatePreview = false
            });
            if (response.TryGetProperty("exceptionDetails", out _) ||
                !response.TryGetProperty("result", out var result) ||
                !result.TryGetProperty("value", out var projection) ||
                projection.ValueKind != JsonValueKind.Object) return null;
            reason = "The hunt catalogue format is unsupported. No recommendation was calculated.";
            var raw = projection.GetRawText();
            var snapshot = await Task.Run(() => HuntProjection.Parse(raw));
            complete = snapshot != null;
            return current() ? snapshot : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or OperationCanceledException
            or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
        finally
        {
            if (!complete && current()) onUnavailable?.Invoke(reason);
            // Release even after a slot change, navigation or a malformed response.
            try { await call("Runtime.releaseObjectGroup", JsonSerializer.Serialize(new { objectGroup = group })); }
            catch (Exception e) when (e is InvalidOperationException or OperationCanceledException or ArgumentException
                or System.Runtime.InteropServices.COMException) { }
        }
    }

    private static string? Reference(JsonElement entries, string field, string expected)
    {
        foreach (var entry in entries.EnumerateArray())
        {
            if (!entry.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Object) continue;
            var source = field == "name" ? entry : value;
            if (source.TryGetProperty(field, out var key) && key.GetString() == expected &&
                value.TryGetProperty("objectId", out var id)) return id.GetString();
        }
        return null;
    }
}
