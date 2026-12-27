using System.Text.Json;

namespace PokeIdleDeck.Services;

internal static class VoteReader
{
    private const string VoteButton = """
        (() => {
            const button = document.getElementById('btn-votar');
            return button?.getClientRects().length && getComputedStyle(button).visibility === 'visible'
                ? button.onclick : null;
        })()
        """;

    // The game's own request stores a duration and the time it was received.
    // Only a bounded remaining duration crosses into the host. No account data,
    // clicks, game API calls or new requests are involved.
    private const string Project = $$"""
        function remainingVoteSeconds() {
            if (!({{GameModuleReader.PageCheck}})) return null;
            const button = document.getElementById('btn-votar');
            if (!button?.getClientRects().length || getComputedStyle(button).visibility !== 'visible') return null;
            const vote = this.object?.voto;
            const panel = vote?.painel;
            if (!panel) return null;
            if (panel.ativo === false || panel.ativo === 0) return -1;
            if (panel.ativo !== true && panel.ativo !== 1) return null;
            const updated = vote.pedidoEm;
            const wait = panel.esperaMs;
            const now = Date.now();
            if (!Number.isSafeInteger(updated) || updated <= 0 || updated > now ||
                !Number.isFinite(wait) || wait > 86400000) return null;
            return Math.max(0, Math.ceil((updated + wait - now) / 1000));
        }
        """;

    internal static async Task<VoteReading?> ReadAsync(Func<string, string, Task<string>> call, Func<bool> current,
        Func<string, Task<string>>? readPanel = null)
    {
        var value = await new GameModuleReader().ReadAsync(call, current, VoteButton, Project);
        if (!current()) return null;
        if (value is { ValueKind: JsonValueKind.Number } result) return VoteReading.Parse(result.GetRawText());
        if (readPanel == null) return null;
        var json = await readPanel(Script);
        return current() ? VoteReading.Parse(json) : null;
    }

    // Only inspect the vote status element. Never return text, links or player data.
    internal const string Script = $$"""
        (() => {
            if (!({{GameModuleReader.PageCheck}})) return null;
            const visible = el => el?.getClientRects().length > 0 && getComputedStyle(el).visibility === 'visible';
            const panel = document.querySelector('#vt-corpo.vt-modal');
            if (!visible(panel)) {
                const button = document.querySelector('#btn-votar');
                if (!visible(button)) return null;
                return button.classList.contains('tem-voto') ? 0 : 'closed';
            }
            const status = panel.querySelector('.vt-estado');
            if (!visible(status) || panel.querySelector('.vt-desligado')) return null;
            if (status.classList.contains('pronto')) return 0;
            if (!status.classList.contains('esperando')) return null;
            const text = status.textContent.trim();
            if (text.length > 100) return null;
            const match = /(?:^|\s)(?:(\d{1,2})h\s*([0-5]?\d)m|([0-5]?\d)m\s*([0-5]?\d)s|([0-5]?\d)s|1d\s*0h)$/i.exec(text);
            if (!match) return null;
            const [, hours, minutes, mins, seconds, secs] = match;
            if (/1d/i.test(match[0])) return 86400;
            const total = (hours || 0) * 3600 + (minutes || mins || 0) * 60 + Number(seconds || secs || 0);
            return total > 0 && total <= 86400 ? total : null;
        })()
        """;
}
