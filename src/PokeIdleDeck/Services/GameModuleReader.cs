using System.Text.Json;

namespace PokeIdleDeck.Services;

// Use the module of a known control without invoking its handler. Read only scope
// metadata and the fixed projection supplied by the corresponding feature.
internal sealed class GameModuleReader
{
    internal enum Stage { Handler, Module, Data }
    internal Stage Progress { get; private set; }

    internal const string PageCheck = """
        window === window.top && document.visibilityState === 'visible' &&
        location.origin === 'https://pokeidle.io' && /^\/app\/?$/.test(location.pathname)
        """;

    internal async Task<JsonElement?> ReadAsync(Func<string, string, Task<string>> call, Func<bool> current,
        string handlerExpression, string projectionScript)
    {
        if (!current()) return null;
        var group = "deck-" + Guid.NewGuid().ToString("N");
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
                expression = $"({PageCheck}) ? {handlerExpression} : null",
                objectGroup = group, silent = true, generatePreview = false
            });
            if (!evaluation.TryGetProperty("result", out var handler) ||
                !handler.TryGetProperty("type", out var type) || type.GetString() != "function" ||
                !handler.TryGetProperty("objectId", out var functionId)) return null;

            Progress = Stage.Module;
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

            Progress = Stage.Data;
            var response = await Request("callFunctionOn", new
            {
                objectId = module, functionDeclaration = projectionScript,
                returnByValue = true, silent = true, generatePreview = false
            });
            if (response.TryGetProperty("exceptionDetails", out _) ||
                !response.TryGetProperty("result", out var result) ||
                !result.TryGetProperty("value", out var projection)) return null;

            return projection;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or OperationCanceledException
            or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
        finally
        {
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
