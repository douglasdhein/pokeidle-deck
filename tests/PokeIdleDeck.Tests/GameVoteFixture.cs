using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

internal static class GameVoteFixture
{
    // No vote modal is present and the only vote data is scoped to this module.
    internal const string Html = """
        <button id="btn-votar">Vote</button>
        <script type="module">
            const voto = {
                painel: {
                    ativo: true, esperaMs: 6000000,
                    get unrelated() { document.title = 'unexpected read'; throw Error(); }
                },
                pedidoEm: Date.now() - 360000
            };
            const button = document.getElementById('btn-votar');
            button.onclick = () => { document.title = 'unexpected click'; };
            window.voteFixture = (active, wait, age) => {
                voto.painel.ativo = active;
                voto.painel.esperaMs = wait;
                voto.pedidoEm = Date.now() - age;
            };
        </script>
        """;

    internal static async Task CheckAsync(CoreWebView2 core)
    {
        Assert.Null(await VoteReader.ReadAsync(core.CallDevToolsProtocolMethodAsync, () => true));
        async Task<string> FixtureCall(string method, string payload)
        {
            Assert.Equal("about:blank", core.Source);
            var options = JsonNode.Parse(payload)!.AsObject();
            foreach (var field in new[] { "expression", "functionDeclaration" })
            {
                if (options[field] is not { } source) continue;
                var code = source.GetValue<string>();
                Assert.Contains(GameModuleReader.PageCheck, code);
                options[field] = code.Replace(GameModuleReader.PageCheck, "location.href === 'about:blank'");
            }
            return await core.CallDevToolsProtocolMethodAsync(method, options.ToJsonString());
        }
        Task<VoteReading?> Read() => VoteReader.ReadAsync(FixtureCall, () => true);
        Assert.InRange((await Read())?.Seconds ?? -1, 5630, 5640);
        await core.ExecuteScriptAsync("voteFixture(true, 1000, 2000)");
        Assert.Equal(0, (await Read())?.Seconds);
        await core.ExecuteScriptAsync("voteFixture(true, 43200000, 0)");
        Assert.InRange((await Read())?.Seconds ?? -1, 43190, 43200);
        await core.ExecuteScriptAsync("voteFixture(false, 0, 0)");
        Assert.Null(await Read());
        await core.ExecuteScriptAsync("voteFixture(true, 9999999999, 0)");
        Assert.Null(await Read());
        Assert.Equal("\"\"", await core.ExecuteScriptAsync("document.title"));
        await core.ExecuteScriptAsync("document.getElementById('btn-votar').onclick = null");
        Assert.Null(await Read());
    }
}
