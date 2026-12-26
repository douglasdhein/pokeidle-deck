// Called on the active card's module scope in the focused game document.
// Read only combat inputs. No event dispatch, state changes, storage or I/O.
function projectHunts() {
    if (!(/*GAME_PAGE*/) || !document.querySelector('#p-ativo #ativo-card.ativo-card:not(.vazio)')) return null;
    const game = this.object;
    const state = game?.estado;
    const player = state?.eu;
    if (player?.activeId == null || !Array.isArray(player.pokemons) || !Array.isArray(state.hunts) ||
        !state.hunts.length || state.hunts.length > 1500 || !state.especies?.size ||
        !state.tabelaTipos || typeof game.analisarHunt !== 'function' ||
        typeof game.melhorEfetividadeContra !== 'function' || typeof game.ctxHuntAnalyser !== 'function') return null;

    const active = player.pokemons.find(p => p.id === player.activeId);
    if (!active || !active.stats || !active.level || !player.level) return null;
    const species = state.especies.get(active.speciesId);
    if (!species) return null;
    const types = species => [species.type1, species.type2].filter(Boolean);
    const ownTypes = active.tipos?.length ? active.tipos : types(species);
    const speedIv = Number(active.ivs?.speed);
    if (!ownTypes.length || !Number.isFinite(speedIv)) return null;
    const moves = game.golpesDoAtivo(active).filter(m => m.power > 0 && m.type);
    if (moves.length >= 64) return null;

    // Neutral fallback when all learned moves are cooling down. Its secondary type
    // is used only if the first would do no damage.
    const tackle = { power: 30, type: ownTypes[0], category: 'PHYSICAL', cooldownMs: Math.max(400, 2000 - 10 * speedIv) };
    moves.push(tackle);

    const context = game.ctxHuntAnalyser();
    const day = player.diaSazonal?.tipo;
    const amplification = Number(state.ampliacaoHunt);
    const hpScale = Number(state.multHpSelvagem);
    const damageScale = Number(state.multDanoSelvagem);
    if (!(amplification >= 1 && hpScale > 0 && damageScale > 0)) return null;
    const bonus = (type, defending) => {
        const factor = game.melhorEfetividadeContra([type], defending[0], defending[1] ?? null, state.tabelaTipos);
        return factor > 1 ? 1 + (factor - 1) * amplification : factor < 1 ? factor / amplification : 1;
    };

    function hit(move, level, attack, defense, attacking, defending) {
        const special = move.category === 'SPECIAL';
        const ratio = special ? attack.spAtk / defense.spDef : attack.atk / defense.def;
        const power = (level * 0.4 + 2) * move.power * ratio / 50 + 2;
        const affinity = attacking.includes(move.type) ? 1.5 : 1;
        let effectiveness = bonus(move.type, defending);
        if (move === tackle && effectiveness === 0 && attacking[1]) effectiveness = bonus(attacking[1], defending);
        const seasonal = (attacking.includes(day) ? 2 : 1) / (defending.includes(day) ? 4 : 1);
        return Math.round(power * affinity * effectiveness * 0.925 * seasonal);
    }

    function opponent(entry, level, map) {
        const foe = state.especies.get(entry.pokeId);
        if (!foe) return null;
        const foeTypes = types(foe);
        if (!foeTypes.length) return null;
        // Use mean wild IV (16.5) rather than rolling a different opponent each refresh.
        const stat = base => Math.max(1, Math.round((Number(base) + 33) * level / 100));
        const wild = { atk: stat(foe.baseAtk), spAtk: stat(foe.baseSpAtk),
                       def: stat(foe.baseDef), spDef: stat(foe.baseSpDef) };
        const damage = moves.map(m => hit(m, active.level, active.stats, wild, ownTypes, foeTypes));
        const counters = (foe.attacks ?? []).filter(m => m.type && m.power > 0 && (m.learnLevel ?? 1) <= level);
        if (!counters.length) counters.push({ type: foeTypes[0], power: 30, category: 'PHYSICAL' });
        const incoming = counters.reduce((sum, move) =>
            sum + hit(move, level, wild, active.stats, foeTypes, ownTypes), 0) / counters.length;
        const eligible = map === 'Outland' ? false :
            typeof game.temFormaShinyFicha === 'function' ? !!game.temFormaShinyFicha(foe) : null;
        return {
            Weight: Number(entry.pontos), Health: Math.max(24, stat(foe.baseHp) * 12) * hpScale,
            Incoming: Math.round(incoming * damageScale), Eligible: eligible, Damage: damage
        };
    }

    const targets = [];
    for (const h of state.hunts) {
        if (!h?.nome || !h.nivel || !h.especies?.length || h.especies.length > 32) continue;
        try {
            // Let the game's own map calculator apply the current reward multipliers.
            const base = game.analisarHunt(h, context);
            const region = game.regiaoOnlineDaHunt?.(h) || h.regiao || game.regiaoDaHuntPrey?.(h);
            if (!region) continue;
            const map = region.charAt(0).toUpperCase() + region.slice(1).toLowerCase();
            const opponents = h.especies.filter(e => e.pontos > 0).map(e => opponent(e, h.nivel, map));
            if (!opponents.length || opponents.some(o => !o || !Number.isFinite(o.Health) ||
                !Number.isFinite(o.Incoming) || !o.Damage.every(Number.isFinite))) continue;
            targets.push({
                Hunt: h.nome.trim(), Map: map, Level: Number(h.nivel),
                Experience: base.xpPokemonH, Gold: base.goldH, Kills: base.killsH, Opponents: opponents
            });
        } catch { /* Incompatible target. Total still reports full catalogue size. */ }
    }

    return {
        Pokemon: (active.nome || species.name || '').trim(), Level: Number(active.level),
        TrainerLevel: Number(player.level), MaxHp: Number(active.maxHp), SpeedIv: speedIv,
        ShinyChance: state.chanceShiny > 0 ? state.chanceShiny : null, Total: state.hunts.length,
        Cooldowns: moves.map(m => Number(m.cooldownMs)), Targets: targets
    };
}
