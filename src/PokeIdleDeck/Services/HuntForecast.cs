namespace PokeIdleDeck.Services;

// A deterministic, single-target estimate. All inputs are already projected and validated.
// The game's one-hit pace includes travel and spawn waits. Charge only extra combat time.
internal static class HuntForecast
{
    private const double HourMs = 3_600_000;
    private const double CounterIntervalMs = 1_400;
    private const int Fights = 32;
    private const int MaxHits = 128;

    internal static VisibleHunt Estimate(HuntTarget target, HuntProjection context)
    {
        var row = new VisibleHunt(target.Hunt, target.Map, target.Level, null, null,
            Unlocked: context.TrainerLevel >= target.Level);
        if (target.Kills <= 0 || target.Opponents.Length == 0) return row;

        var baseCycle = HourMs / target.Kills;
        var attackInterval = Math.Max(400, 900 - 10 * context.SpeedIv);
        double weight = 0, extraTime = 0, incoming = 0, eligible = 0;
        bool unknownEligibility = false;
        foreach (var opponent in target.Opponents)
        {
            var fight = Simulate(opponent, context, baseCycle, attackInterval);
            // Never promote a hunt when a required matchup is immune, too long to
            // estimate, or can exhaust a full health bar without intervening heals.
            if (fight is null) return row;
            if (fight.Value.DamageTaken >= context.MaxHp) return row with { Risk = 100 };
            extraTime += opponent.Weight * fight.Value.ExtraMs;
            incoming += opponent.Weight * fight.Value.DamageTaken;
            weight += opponent.Weight;
            if (opponent.Eligible == true) eligible += opponent.Weight;
            if (opponent.Eligible is null) unknownEligibility = true;
        }

        // Average cycle lengths, not kill rates. A slower opponent occupies more time.
        var scale = baseCycle / (baseCycle + extraTime / weight);
        var kills = target.Kills * scale;
        var risk = Math.Round((decimal)(100 * (incoming / weight) / context.MaxHp), 2);
        if (risk >= 100) return row with { Risk = 100 };
        decimal? shiny = null;
        // One throw per eligible kill. No capture success probability or lure bonus.
        if (target.Map.Equals("Outland", StringComparison.OrdinalIgnoreCase) ||
            (!unknownEligibility && eligible == 0))
            shiny = 0;
        else if (!unknownEligibility && context.ShinyChance is double chance)
            shiny = Math.Round((decimal)(kills * chance * (eligible / weight)), 9);

        return row with
        {
            Experience = Math.Round((decimal)(target.Experience * scale), 2),
            Gold = Math.Round((decimal)(target.Gold * scale), 2),
            Kills = Math.Round((decimal)kills, 2),
            Risk = risk,
            Shinies = shiny
        };
    }

    // Run each species separately, keeping move cooldowns between consecutive fights.
    // Each fight starts at full HP. Risk models damage exposure, not death probability.
    private static (double ExtraMs, double DamageTaken)? Simulate(HuntOpponent opponent,
        HuntProjection context, double baseCycle, double attackInterval)
    {
        var ready = new double[context.Cooldowns.Length];
        double now = 0, extra = 0, taken = 0;
        for (int i = 0; i < Fights; i++)
        {
            var start = now;
            var hp = opponent.Health;
            double cost = 0;
            for (int hit = 0; hp > 0; hit++)
            {
                if (hit == MaxHits) return null;
                // Choose the strongest ready move. If none is ready, jump to the
                // earliest usable move instead of polling the clock in small steps.
                int best = -1;
                double next = double.PositiveInfinity, damage = 0;
                for (int move = 0; move < ready.Length; move++)
                {
                    var power = opponent.Damage[move];
                    if (power <= 0) continue;
                    var at = Math.Max(now, ready[move]);
                    if (at > next || at == next && power <= damage) continue;
                    best = move;
                    next = at;
                    damage = power;
                }
                if (best < 0) return null;
                now = next;
                cost = (1 + Math.Floor((now - start) / CounterIntervalMs)) * opponent.Incoming;
                if (cost >= context.MaxHp) return (now - start, context.MaxHp);
                ready[best] = now + context.Cooldowns[best];
                hp -= damage;
                if (hp > 0) now += attackInterval;
            }

            taken += cost;
            extra += now - start + Math.Max(0, attackInterval - baseCycle);
            now += Math.Max(baseCycle, attackInterval);
        }
        return (extra / Fights, taken / Fights);
    }
}
