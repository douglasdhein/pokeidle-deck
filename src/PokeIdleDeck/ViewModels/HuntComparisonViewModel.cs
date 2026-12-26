using System.Globalization;
using PokeIdleDeck.Models;
using PokeIdleDeck.Services;

namespace PokeIdleDeck.ViewModels;

internal sealed class HuntComparisonViewModel : Observable
{
    private const int MaxLiveHunts = 1500;
    private Dictionary<string, VisibleHunt> _visible = new(StringComparer.OrdinalIgnoreCase);
    private HuntSnapshot? _snapshot;
    private IReadOnlyList<HuntRow> _liveRows = [];
    private bool _onlyUnlocked = true;
    private readonly Action _changed;
    private HuntGoal _goal;
    private bool _deathFree, _batch, _showEntries;
    private string _error = "";
    private string? _selectedMap;
    private string _map = "", _kills = "", _risk = "", _shinies = "";
    private string _hunt = "", _minutes = "", _experience = "", _coins = "", _deaths = "", _paste = "";

    internal HuntComparisonViewModel(bool hourly, HuntSample[] samples, Action changed, bool live = false)
    {
        IsLive = live;
        Hourly = live || hourly;
        Samples = live ? [] : samples;
        _changed = changed;
        Refresh();
    }

    internal IReadOnlyList<HuntSample> Samples { get; private set; }
    public IReadOnlyList<HuntResult> Ranking { get; private set; } = [];
    public bool IsLive { get; }
    public bool HasSnapshot => _snapshot != null;
    public bool PreviewOnly => IsLive && !HasSnapshot;
    public bool ShowMetrics => !PreviewOnly;
    public bool ShowXP => !HasSnapshot || !ByShiny;
    public bool ShowShiny => !IsLive || HasSnapshot && ByShiny;
    public string ActivePokemon => _snapshot?.Pokemon ?? (HasEntries ? "Map previews" : "Active Pokémon");
    public string ActiveLevels => _snapshot is { } s ? $"Lv. {s.Level}  ·  Trainer Lv. {s.TrainerLevel}" : "Read only";
    public bool OnlyUnlocked
    {
        get => _onlyUnlocked;
        set { if (IsLive && Set(ref _onlyUnlocked, value)) Refresh(); }
    }
    public string RiskHint => IsLive
        ? "Estimated incoming damage per fight as a percentage of max HP, capped at 100%. This does not estimate the chance of death."
        : "Highest risk entered for this hunt. A dash means at least one value is missing.";
    public string ShinyHint => IsLive
        ? "Base shiny chances per hour assuming one attempt per eligible kill, before boosts. This does not count catches."
        : "Rank by shiny encounters per hour. Excludes unknown rates.";
    public string LiveSummary { get; private set; } = "";
    public bool Hourly { get; }
    public bool Observed => !Hourly;
    public string Hunt { get => _hunt; set => Set(ref _hunt, value); }
    public string Map { get => _map; set => Set(ref _map, value); }
    public string Kills { get => _kills; set => Set(ref _kills, value); }
    public string Risk { get => _risk; set => Set(ref _risk, value); }
    public string Shinies { get => _shinies; set => Set(ref _shinies, value); }
    public string Minutes { get => _minutes; set => Set(ref _minutes, value); }
    public string Experience { get => _experience; set => Set(ref _experience, value); }
    public string Coins { get => _coins; set => Set(ref _coins, value); }
    public string Deaths { get => _deaths; set => Set(ref _deaths, value); }
    public string Paste { get => _paste; set => Set(ref _paste, value); }
    public string Error { get => _error; private set => Set(ref _error, value); }
    public string XPLabel => Hourly ? "XP / h" : "Total XP";
    public string CoinsLabel => Hourly ? "Gold / h" : "Total gold";
    public string KillsLabel => Hourly ? "Kills / h" : "Kills";
    public string ShinyLabel => Hourly ? "Shiny / h or 1/N" : "Shinies";
    public string Format => Hourly ? "Hunt;Map;XP/h;Gold/h;Kills/h;Risk;Shiny/h"
        : "Hunt;Map;Minutes;XP;Gold;Kills;Risk;Shinies;Deaths";
    public string SourceHint => Hourly
        ? "Enter shiny encounters per hour or a per-kill chance of 1/N with kills per hour. A new estimate replaces the same hunt on the same map."
        : "Enter totals for one run. Repeats on the same map are combined by time. Leave unknown counts blank.";
    public string AddLabel => Batch ? "Add rows" : Hourly ? "Add estimate" : "Add run";
    public bool Batch
    {
        get => _batch;
        set
        {
            if (!Set(ref _batch, value)) return;
            Error = "";
            Notify(nameof(AddLabel));
        }
    }

    public bool DeathFree
    {
        get => _deathFree;
        set { if (Observed && Set(ref _deathFree, value)) Refresh(); }
    }

    public HuntGoal Goal
    {
        get => _goal;
        set
        {
            if (!Set(ref _goal, value)) return;
            Notify(nameof(ByExperience));
            Notify(nameof(ByCoins));
            Notify(nameof(Balanced));
            Notify(nameof(ByShiny));
            Refresh();
        }
    }
    public bool ByExperience => Goal == HuntGoal.Experience;
    public bool ByCoins => Goal == HuntGoal.Gold;
    public bool Balanced => Goal == HuntGoal.Balanced;

    public bool ByShiny => Goal == HuntGoal.Shiny;
    public string? SelectedMap
    {
        get => _selectedMap;
        set { if (Set(ref _selectedMap, value)) Refresh(); }
    }

    public IReadOnlyList<HuntMap> Maps { get; private set; } = [];
    public IReadOnlyList<string> MapSuggestions { get; } = ["Kanto", "Outland", "Johto", "Hoenn", "Sinnoh"];
    public bool ShowEntries
    {
        get => _showEntries;
        set
        {
            if (IsLive || !Set(ref _showEntries, value)) return;
            Notify(nameof(SwitchLabel));
            Notify(nameof(Rows));
            Notify(nameof(Empty));
            Notify(nameof(XPColumn));
            Notify(nameof(CoinColumn));
            Notify(nameof(KillColumn));
            Notify(nameof(ShinyColumn));
        }
    }

    public string SwitchLabel => ShowEntries ? "Show ranking" : $"Entries ({Samples.Count})";
    public bool HasEntries => IsLive ? _visible.Count > 0 : Samples.Count > 0;
    public bool Empty => IsLive ? _liveRows.Count == 0 : !ShowEntries && Ranking.Count == 0;
    public string XPColumn => ShowEntries ? XPLabel : "XP / h";
    public string CoinColumn => ShowEntries ? CoinsLabel : "Gold / h";
    public string KillColumn => ShowEntries ? KillsLabel : "Kills / h";
    public string ShinyColumn => ShowEntries && Observed ? "Shinies" : "Shiny / h";
    private decimal Metric(HuntResult result) => Goal switch
    {
        HuntGoal.Experience => result.ExperiencePerHour,
        HuntGoal.Gold => result.GoldPerHour,
        HuntGoal.Shiny => result.ShiniesPerHour!.Value,
        _ => result.Score
    };
    private bool Tied => Ranking.Count >= 2 && Metric(Ranking[0]) == Metric(Ranking[1]);
    public HuntResult? Leader => Tied ? null : Ranking.FirstOrDefault();
    public string LeaderMap => Leader is { } leader && HasSnapshot &&
        !_visible[LiveKey(leader.Hunt, leader.Map)].Unlocked ? $"{leader.Map} · Locked" : Leader?.Map ?? "";
    public string Title => Ranking.Count switch
    {
        0 when HasSnapshot && Empty => "No matching hunts",
        0 when HasSnapshot && ByShiny => "No eligible shiny targets",
        0 when HasSnapshot => "No suitable hunt found",
        0 when IsLive && ByShiny => "Shiny rates unavailable",
        0 when IsLive => HasEntries ? "Waiting for rates" : "No hunts seen yet",
        0 when HasEntries => "No matching hunts",
        0 => "Compare your hunts",
        _ when Tied => "Tied for first",
        _ => Ranking[0].Hunt
    };

    public string Description
    {
        get
        {
            if (Ranking.Count == 0)
            {
                if (HasSnapshot && Empty) return OnlyUnlocked && _visible.Count != 0
                    ? "Turn off Unlocked only to include higher-level hunts."
                    : "No eligible hunts were found for this Pokémon.";
                if (HasSnapshot && ByShiny) return "Choose another map or objective. A dash indicates an unknown shiny rate.";
                if (HasSnapshot) return "These fights are lethal or could not be estimated. Try a different map.";
                if (IsLive && ByShiny) return "Live previews do not show shiny rates. Choose XP, gold or balanced to compare hunts.";
                if (IsLive) return HasEntries
                    ? "Hover over a hunt in the game to show its hourly XP and gold estimates."
                    : "Keep the game in focus to check for hunts. Map previews are also supported.";
                if (!HasEntries) return "Add a Pokémon and its rates to start a local comparison.";
                if (DeathFree && ByShiny) return "Shiny ranking requires a shiny count and zero deaths recorded in every run with this filter.";
                if (DeathFree) return "Check that all runs have zero deaths recorded, or turn off the filter.";
                return "Add shiny data for this map or choose another objective.";
            }
            var unit = ByExperience ? "XP/h" : ByCoins ? "gold/h" : ByShiny ? (HasSnapshot ? "base shiny chances/h" : "shiny/h") : "points";
            var best = Metric(Ranking[0]);
            var lead = Ranking.Count == 1 ? "Only eligible hunt"
                : Tied ? $"{Ranking.Count(r => Metric(r) == best)} hunts share the lead"
                : $"{Number(best - Metric(Ranking[1]))} {unit} ahead of second";
            var basis = Hourly ? "Estimated" : "Measured";
            return $"{basis} · {Number(best)} {unit} · {lead}";
        }
    }

    private bool InMap(string map) => SelectedMap == null || map.Equals(SelectedMap, StringComparison.OrdinalIgnoreCase);
    public IReadOnlyList<HuntRow> Rows => IsLive ? _liveRows : ShowEntries
        ? Samples.Where(s => InMap(s.Map)).Select((s, i) => Row(i, s.Hunt, s.Map, s.Experience,
            s.Gold, s.Kills, s.Risk, s.Shinies, s.Minutes, s.Deaths, s)).Reverse().ToArray()
        : Ranking.Select((r, i) => Row(i, r.Hunt, r.Map, r.ExperiencePerHour, r.GoldPerHour,
            r.KillsPerHour, r.Risk, r.ShiniesPerHour, r.Minutes, r.DeathsPerHour, null)).ToArray();

    private HuntRow Row(int index, string hunt, string map, decimal xp, decimal gold, decimal? kills,
        decimal? risk, decimal? shinies, decimal minutes, decimal? deaths, HuntSample? sample)
    {
        var detail = MapLabel(map);
        if (Observed)
        {
            var unit = sample == null ? "deaths/h" : deaths == 1 ? "death" : "deaths";
            detail += $"  ·  {Number(minutes)} min  ·  {Optional(deaths)} {unit}";
        }
        return new(index + 1, hunt, detail, Number(xp), Number(gold), Optional(kills),
            risk.HasValue ? Number(risk.Value) + "%" : "—", Optional(shinies), sample,
            index == 0 && !Tied && !ShowEntries, ByExperience, ByCoins, ByShiny);
    }

    private static string MapLabel(string map) => map.Length > 0 ? map : "Unspecified map";
    private static string LiveKey(string hunt, string map) => $"{hunt}\u001F{map}";

    // A calculation is complete for one Pokémon and must never merge with a previous setup.
    internal void ReplaceLive(HuntSnapshot snapshot)
    {
        if (!IsLive) return;
        if (_snapshot is { } previous && previous.Pokemon == snapshot.Pokemon &&
            previous.Level == snapshot.Level && previous.TrainerLevel == snapshot.TrainerLevel &&
            previous.Total == snapshot.Total && previous.Hunts.SequenceEqual(snapshot.Hunts)) return;

        var next = new Dictionary<string, VisibleHunt>(StringComparer.OrdinalIgnoreCase);
        foreach (var hunt in snapshot.Hunts) next[LiveKey(hunt.Hunt, hunt.Map)] = hunt;
        _visible = next;
        _snapshot = snapshot with { Hunts = snapshot.Hunts.ToArray() };
        Refresh();
    }

    // The map preview has no shiny estimates, so it cannot keep a hidden shiny goal selected.
    private void RefreshPreview()
    {
        if (ByShiny) Goal = HuntGoal.Experience;
        else Refresh();
    }

    internal void UpdateLive(IReadOnlyList<VisibleHunt> items)
    {
        if (!IsLive || items.Count == 0) return;
        var updated = HasSnapshot;
        if (HasSnapshot)
        {
            _snapshot = null;
            _visible.Clear();
        }
        foreach (var item in items)
        {
            if (item.Experience.HasValue != item.Gold.HasValue) continue;
            var key = LiveKey(item.Hunt, item.Map);
            var next = item;
            if (_visible.TryGetValue(key, out var previous))
            {
                // A list without a preview must not erase the last visible rate pair.
                var level = item.Level > 0 ? item.Level : previous.Level;
                var xp = item.Experience ?? previous.Experience;
                var gold = item.Gold ?? previous.Gold;
                if (level == previous.Level && xp == previous.Experience && gold == previous.Gold) continue;
                next = previous with { Level = level, Experience = xp, Gold = gold };
            }
            else if (_visible.Count >= MaxLiveHunts) continue;
            _visible[key] = next;
            updated = true;
        }
        if (updated) RefreshPreview();
    }

    internal void ResetLive()
    {
        if (!IsLive || !HasSnapshot && _visible.Count == 0) return;
        _snapshot = null;
        _visible.Clear();
        RefreshPreview();
    }

    private IReadOnlyList<HuntRow> LiveRows(IEnumerable<VisibleHunt> eligible)
    {
        HuntRow Display(VisibleHunt item, int? rank)
        {
            var detail = MapLabel(item.Map);
            if (item.Level > 0) detail += $" · Lv. {item.Level}";
            if (!item.Unlocked) detail = "Locked · " + detail;
            return new(rank, item.Hunt, detail, Optional(item.Experience), Optional(item.Gold),
                Optional(item.Kills), item.Risk is { } risk ? Number(risk) + "%" : "—", Optional(item.Shinies),
                null, rank == 1 && !Tied, ByExperience, ByCoins, ByShiny);
        }

        var ranked = Ranking.Select((r, i) => Display(_visible[LiveKey(r.Hunt, r.Map)], i + 1));
        var unranked = eligible.Where(h => InMap(h.Map) &&
            (h.Experience is null || h.Gold is null || ByShiny && h.Shinies is null or 0));
        return [.. ranked, .. unranked.Select(h => Display(h, null))];
    }

    private static string Optional(decimal? value) => value is decimal number ? Number(number) : "—";
    private static string Number(decimal value)
    {
        var magnitude = Math.Abs(value);
        var (scale, suffix) = magnitude switch
        {
            >= 1_000_000_000m => (1_000_000_000m, "B"),
            >= 1_000_000m => (1_000_000m, "M"),
            >= 1_000m => (1_000m, "K"),
            _ => (1m, "")
        };
        if (magnitude is > 0 and < .000001m) return value.ToString("0.##E+0", CultureInfo.InvariantCulture);
        return (value / scale).ToString(magnitude < 1 ? "0.######" : "0.###", CultureInfo.InvariantCulture) + suffix;
    }

    internal bool Submit()
    {
        if (IsLive) return false;
        IReadOnlyList<HuntSample> additions;
        if (Batch)
        {
            if (!HuntInput.TryParse(Paste, Hourly, out additions, out var error)) return Reject(error);
        }
        else
        {
            if (!HuntInput.TryCreate(Hunt, Minutes, Experience, Coins, Deaths, Hourly, out var sample, out var error,
                Map, Kills, Risk, Shinies))
                return Reject(error);
            additions = [sample];
        }

        var next = Samples.ToList();
        if (Hourly)
        {
            var names = additions.Select(HuntRanker.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (names.Count != additions.Count) return Reject("Use one estimate per hunt and map in each batch.");
            next.RemoveAll(s => names.Contains(HuntRanker.Key(s)));
        }
        if (next.Count + additions.Count > HuntStore.MaxRows)
            return Reject($"Keep up to {HuntStore.MaxRows} entries in this list.");
        next.AddRange(additions);
        if (Batch) Paste = "";
        else Hunt = Minutes = Experience = Coins = Deaths = Kills = Risk = Shinies = "";
        if (!additions.Any(a => InMap(a.Map))) _selectedMap = null;
        ShowEntries = false;
        Replace(next);
        return true;
    }

    private bool Reject(string error)
    {
        Error = error;
        return false;
    }

    internal void Remove(HuntSample sample)
    {
        var remaining = Samples.Where(s => !ReferenceEquals(s, sample)).ToList();
        Replace(remaining);
    }

    internal void Clear() => Replace([]);

    private void Replace(List<HuntSample> samples)
    {
        if (IsLive) return;
        Samples = samples;
        Error = "";
        if (samples.Count == 0) ShowEntries = false;
        _changed();
        Refresh();
    }

    private void Refresh()
    {
        // Keep live estimates separate from the editable, saveable samples.
        var eligible = _visible.Values.Where(h => !OnlyUnlocked || h.Unlocked).ToArray();
        var samples = IsLive ? eligible
            .Where(h => h.Experience.HasValue && h.Gold.HasValue && (!ByShiny || h.Shinies > 0))
            .Select(h => new HuntSample(h.Hunt, 60, h.Experience!.Value, h.Gold!.Value, null, h.Map,
                h.Kills, h.Risk, h.Shinies))
            .ToArray() : Samples;
        var maps = (IsLive ? eligible.Select(h => h.Map) : Samples.Select(s => s.Map))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var all = HuntRanker.Rank(samples, Goal, DeathFree);
        if (!maps.Any(InMap)) _selectedMap = null;
        Ranking = SelectedMap == null ? all : HuntRanker.Rank(samples, Goal, DeathFree, SelectedMap);

        HuntMap Option(string? map, HuntResult? best) => new(map, map switch
        {
            null => "All maps",
            "" => "Unspecified",
            _ => map
        }, best == null ? "—" : Number(Metric(best)), string.Equals(map, SelectedMap, StringComparison.OrdinalIgnoreCase));

        // Compare each map's leader on the same scale as the all-maps ranking.
        Maps = [Option(null, all.FirstOrDefault()), .. maps.Select(map => Option(map,
            all.FirstOrDefault(r => r.Map.Equals(map, StringComparison.OrdinalIgnoreCase))))];
        if (IsLive)
        {
            var noun = _visible.Count == 1 ? "hunt" : "hunts";
            _liveRows = LiveRows(eligible);
            LiveSummary = _snapshot is { } snapshot
                ? $"{Ranking.Count} ranked · {snapshot.Total} hunts total · Local estimates"
                : $"{_visible.Count} {noun} seen · {samples.Count} with rates · Session only";
            Notify(nameof(LiveSummary));
            Notify(nameof(HasSnapshot));
            Notify(nameof(PreviewOnly));
            Notify(nameof(ShowMetrics));
            Notify(nameof(ShowXP));
            Notify(nameof(ShowShiny));
            Notify(nameof(ActivePokemon));
            Notify(nameof(ActiveLevels));
        }
        Notify(nameof(Maps));
        Notify(nameof(SelectedMap));
        Notify(nameof(Ranking));
        Notify(nameof(Leader));
        Notify(nameof(LeaderMap));
        Notify(nameof(Title));
        Notify(nameof(Description));
        Notify(nameof(Rows));
        Notify(nameof(HasEntries));
        Notify(nameof(Empty));
        Notify(nameof(SwitchLabel));
    }
}

internal sealed record HuntMap(string? Map, string Label, string Best, bool Selected);
internal sealed record HuntRow(int? Index, string Hunt, string Detail, string XP, string Coins,
    string Kills, string Risk, string Shiny, HuntSample? Sample, bool First, bool ByXP, bool ByGold, bool ByShiny);
