using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Tests;

internal static class GameHuntFixture
{
    // A synthetic ES module. No network, login, real account, map or hover event.
    // Deliberately include a non-active first team member, an inactive decoy and
    // an unrelated getter which must never be evaluated or serialized.
    internal const string Html = """
        <div id="p-ativo"><div class="ativo-card" id="ativo-card">Active</div></div>
        <script type="module">
          const card = document.querySelector('#ativo-card');
          const stats = { atk: 180, def: 400, spAtk: 280, spDef: 400 };
          const make = (id, nome, type) => ({
             id, nome, level: 110, speciesId: id, tipos: [type], maxHp: 2500, stats, ivs: { speed: 22 }
          });
          const eu = { level: 130, activeId: 2, pokemons: [make(1,'Arcanine','FIRE'),make(2,'Blastoise','WATER')] };
          const mon = (pokeId, type1) => ({
              pokeId, type1, baseAtk: 60, baseDef: 75, baseHp: 72, baseSpDef: 75, baseSpAtk: 60,
              attacks: [ { type: type1, category: 'PHYSICAL', power: 30, learnLevel: 1 } ]
          });
          const area = (nome, regiao, nivel, pokeId) => ({ nome, regiao, nivel, especies: [{ pokeId, pontos: 5 }] });
          const estado = {
             eu, chanceShiny: 1/24000, tabelaTipos: {}, ampliacaoHunt: 1.5, multHpSelvagem: 5, multDanoSelvagem: 1.8,
             especies: new Map([[1,mon(1,'FIRE')],[2,mon(2,'WATER')],[3,mon(3,'GRASS')]]),
             hunts: [area('Growlithe','kanto',100,1),area('Chikorita','johto',100,3),area('Grotle','sinnoh',1750,3)],
             get unrelated() { document.title = 'unexpected read'; throw Error(); }
          };
          const ctxHuntAnalyser = () => ({ especies: estado.especies });
          const analisarHunt = h => ({ xpPokemonH: h.nivel * 13000, goldH: h.regiao === 'kanto' ? 200 : 20000, killsH: 970 });
          const golpesDoAtivo = p => [{ type: p.tipos[0], power: 350, category: 'SPECIAL', cooldownMs: 1500 }];
          const melhorEfetividadeContra = ([attack], defending) => attack === 'WATER' && defending === 'FIRE' ||
               attack === 'FIRE' && defending === 'GRASS' ? 2 : 0.5;
          const regiaoOnlineDaHunt = h => h.regiao;
          const temFormaShinyFicha = () => true;
          function render() {
              const active = estado.eu.pokemons.find(p => p.id === estado.eu.activeId);
              card.onclick = () => { document.title = active.nome; };
          }
          // Keep synthetic bindings live even on optimizing V8 builds.
          window.changeFixture = () => { eu.activeId = 1; render(); };
          window.largeFixture = () => {
              estado.hunts = Array.from({length: 1049}, (_, i) => area('Target ' + i, 'kanto', i + 1, 3));
          };
          window.keepFixture = () => [ctxHuntAnalyser, analisarHunt, golpesDoAtivo, melhorEfetividadeContra,
                                     regiaoOnlineDaHunt, temFormaShinyFicha];
          render();
        </script>
        """;

    internal static async Task CheckAsync(CoreWebView2 core)
    {
        core.Settings.AreDevToolsEnabled = false;
        Assert.Null(await HuntReader.ReadAsync(core.CallDevToolsProtocolMethodAsync, () => true));
        // Only the disposable about:blank test substitutes the production origin gate.
        async Task<string> FixtureCall(string method, string payload)
        {
            Assert.Equal("about:blank", core.Source);
            var config = JsonNode.Parse(payload)!.AsObject();
            foreach (var field in new[] { "expression", "functionDeclaration" })
            {
                if (config[field] is not { } source) continue;
                var script = source.GetValue<string>();
                Assert.Contains(HuntReader.PageCheck, script);
                config[field] = script.Replace(HuntReader.PageCheck, "location.href === 'about:blank'");
            }
            return await core.CallDevToolsProtocolMethodAsync(method, config.ToJsonString());
        }
        var a = Assert.IsType<HuntSnapshot>(await HuntReader.ReadAsync(FixtureCall, () => true));
        Assert.Equal("Blastoise", a.Pokemon);
        Assert.Equal(3, a.Hunts.Count);
        Assert.False(a.Hunts[2].Unlocked);
        var model = new HuntComparisonViewModel(true, [], () => Assert.Fail(), live: true);
        model.ReplaceLive(a);
        Assert.Equal("Growlithe", model.Title);
        Assert.Equal(2, model.Rows.Count);
        Assert.True(model.Rows.All(row => row.Kills != "—" && row.Risk != "—"));
        await core.ExecuteScriptAsync("window.changeFixture()");
        var b = Assert.IsType<HuntSnapshot>(await HuntReader.ReadAsync(FixtureCall, () => true));
        Assert.Equal("Arcanine", b.Pokemon);
        model.ReplaceLive(b);
        Assert.Equal("Chikorita", model.Title);
        await core.ExecuteScriptAsync("window.largeFixture()");
        var large = Assert.IsType<HuntSnapshot>(await HuntReader.ReadAsync(FixtureCall, () => true));
        Assert.Equal(1049, large.Hunts.Count);
        Assert.Equal(130, large.Hunts.Count(row => row.Unlocked));
        Assert.Equal("\"\"", await core.ExecuteScriptAsync("document.title"));
        await core.ExecuteScriptAsync("document.getElementById('ativo-card').onclick = null");
        Assert.Null(await HuntReader.ReadAsync(FixtureCall, () => true));
    }
}
