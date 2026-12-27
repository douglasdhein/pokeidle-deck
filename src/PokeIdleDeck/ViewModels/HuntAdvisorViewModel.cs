using System.IO;
using System.Text.Json;
using PokeIdleDeck.Models;
using PokeIdleDeck.Services;

namespace PokeIdleDeck.ViewModels;

// Only the manual setups participate in JSON snapshots.
internal sealed class HuntAdvisorViewModel : Observable
{
    private readonly HuntStore _store;
    private readonly HuntSlotViewModel?[] _slots = new HuntSlotViewModel[Preferences.SlotCount];
    private AccountViewModel _selected;

    internal HuntAdvisorViewModel(DeckViewModel deck, HuntStore store)
    {
        _store = store;
        _selected = deck.Accounts[deck.Settings.LastActive - 1];
    }

    public AccountViewModel Selected
    {
        get => _selected;
        internal set
        {
            if (value != null && Set(ref _selected, value)) Notify(nameof(Slot));
        }
    }

    public HuntSlotViewModel Slot => _slots[Selected.Slot - 1] ??= new(Selected.Slot, _store) { Live = Selected.IsOpen };

    internal void ResetLive(int slot) => _slots[slot - 1]?.LiveComparison.ResetLive();

    internal void RefreshLanguage()
    {
        foreach (var slot in _slots) slot?.RefreshLanguage();
    }
}

internal sealed class HuntSlotViewModel : Observable
{
    private readonly HuntStore _store;
    private readonly int _slot;
    private HuntSetupViewModel _selected;
    private bool _saved, _unreadable;
    private Func<string> _status;
    private bool _live;
    private Func<string> _liveStatus = () => Ui.Choose("Abra o mapa para ver as caças.", "Open the map to see hunts.");
    public string LiveStatus => _liveStatus();
    internal void SetLiveStatus(Func<string> text) => Set(ref _liveStatus, text, nameof(LiveStatus));
    public bool Live
    {
        get => _live;
        set
        {
            if (!Set(ref _live, value)) return;
            Notify(nameof(Manual));
            Notify(nameof(Comparison));
            Notify(nameof(EstimateSelected));
            Notify(nameof(RunSelected));
        }
    }
    public bool Manual => !Live;
    public bool EstimateSelected => Manual && Selected.Hourly;
    public bool RunSelected => Manual && Selected.Observed;
    public HuntComparisonViewModel LiveComparison { get; } = new(true, [], () => { }, live: true);
    public HuntComparisonViewModel Comparison => Live ? LiveComparison : Selected.Comparison;

    internal HuntSlotViewModel(int slot, HuntStore store)
    {
        _slot = slot;
        _store = store;
        try
        {
            if (store.Load(slot) is { } saved)
            {
                Setups = saved.Select(data => new HuntSetupViewModel(data, Changed)).ToList();
                _saved = true;
            }
        }
        catch (Exception ex) when (IsStorageError(ex)) { _unreadable = true; }
        _status = _unreadable
            ? () => Ui.Choose("Falha ao ler os dados deste perfil. O arquivo foi preservado.",
                "Could not read the saved slot. Its file has been preserved.")
            : _saved ? () => Ui.Choose("Comparações deste perfil carregadas.", "Loaded the saved comparisons for this slot.")
            : InMemory;
        if (Setups.Count == 0) Setups.Add(new(new(HuntSetupViewModel.DefaultName, [], []), Changed));
        _selected = Setups[0];
        _selected.PropertyChanged += SourceChanged;
    }

    private static bool IsStorageError(Exception ex) => ex is IOException or UnauthorizedAccessException or JsonException;
    public List<HuntSetupViewModel> Setups { get; private set; } = [];
    public HuntSetupViewModel Selected
    {
        get => _selected;
        set
        {
            if (value == null || value == _selected) return;
            _selected.PropertyChanged -= SourceChanged;
            _selected = value;
            _selected.PropertyChanged += SourceChanged;
            Notify();
            NotifySource();
        }
    }
    private void SourceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HuntSetupViewModel.Hourly)) NotifySource();
    }

    private void NotifySource()
    {
        Notify(nameof(Comparison));
        Notify(nameof(EstimateSelected));
        Notify(nameof(RunSelected));
    }
    public string Status => _status();
    private static string InMemory() => Ui.Choose("Salve este perfil para manter os dados ao sair do deck.",
        "In memory until you exit the deck. Save this slot to keep it.");
    private void SetStatus(Func<string> text) => Set(ref _status, text, nameof(Status));
    public bool CanSave => !_unreadable;
    public bool CanForget => _saved || _unreadable;
    public bool CanRemove => Setups.Count > 1;

    private void Changed()
    {
        if (!_unreadable)
            SetStatus(_saved ? () => Ui.Choose("Há alterações não salvas neste perfil.", "Unsaved changes in this slot.") : InMemory);
    }

    internal void RefreshLanguage()
    {
        Notify(nameof(Status));
        Notify(nameof(LiveStatus));
        LiveComparison.RefreshLanguage();
        foreach (var setup in Setups) setup.RefreshLanguage();
    }

    internal string? ValidateSetupName(string name, bool create)
    {
        name = name.Trim();
        if (name.Length is 0 or > HuntStore.MaxNameLength || name.Any(char.IsControl))
            return Ui.Choose($"Use um nome de 1 a {HuntStore.MaxNameLength} caracteres.",
                $"Enter a name of 1 to {HuntStore.MaxNameLength} characters.");
        if (Setups.Any(s => (create || s != Selected) && s.MatchesName(name)))
            return Ui.Choose("Já existe uma configuração com esse nome neste perfil.", "That setup already exists in this slot.");
        if (create && Setups.Count >= HuntStore.MaxSetups)
            return Ui.Choose($"Cada perfil aceita até {HuntStore.MaxSetups} configurações.",
                $"Keep up to {HuntStore.MaxSetups} setups in this slot.");
        return null;
    }

    internal string? NameSetup(string name, bool create)
    {
        if (ValidateSetupName(name, create) is { } error) return error;
        name = name.Trim();
        if (create)
        {
            var setup = new HuntSetupViewModel(new(name, [], []), Changed);
            UpdateSetups([..Setups, setup], setup);
        }
        else if (Selected.Name != name) Selected.Name = name;
        Changed();
        return null;
    }

    internal void RemoveSetup()
    {
        if (!CanRemove) return;
        var remaining = Setups.Where(s => s != Selected).ToList();
        UpdateSetups(remaining, remaining[0]);
        Changed();
    }

    private void UpdateSetups(List<HuntSetupViewModel> setups, HuntSetupViewModel selected)
    {
        Setups = setups;
        Selected = selected;
        Notify(nameof(Setups));
        Notify(nameof(Selected));
        Notify(nameof(CanRemove));
    }

    internal void Save()
    {
        if (!CanSave) return;
        try
        {
            // Make the last saved setup the default next time.
            _store.Save(_slot, Setups.OrderByDescending(s => s == Selected).Select(s => s.Snapshot()).ToArray());
            _saved = true;
            Notify(nameof(CanForget));
            SetStatus(() => Ui.Choose("Configurações salvas neste perfil. Rascunhos ficam na memória.",
                "All setups in this slot saved locally. Draft fields stay in memory."));
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            SetStatus(() => Ui.Choose("Falha ao salvar. As alterações continuam na memória.",
                "Save failed. Your changes are still in memory."));
        }
    }

    internal void Forget()
    {
        try
        {
            _store.Delete(_slot);
            _unreadable = _saved = false;
            Notify(nameof(CanSave));
            Notify(nameof(CanForget));
            SetStatus(() => Ui.Choose("Arquivo excluído. As comparações ficam na memória até você sair.",
                "Saved file deleted. Comparisons remain in memory until exit."));
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            SetStatus(() => Ui.Choose("Falha ao excluir o arquivo salvo.", "Could not delete the saved file."));
        }
    }
}

internal sealed class HuntSetupViewModel : Observable
{
    internal const string DefaultName = "Current setup";
    private const string PortugueseDefaultName = "Configuração atual";
    private string _name;
    private bool _hourly;
    internal HuntSetupViewModel(HuntSetup data, Action changed)
    {
        _name = data.Name;
        _hourly = data.Estimates.Length != 0 || data.Runs.Length == 0;
        Estimates = new(true, data.Estimates, changed);
        Runs = new(false, data.Runs, changed);
    }

    public string Name
    {
        get => _name == DefaultName ? Ui.Choose(PortugueseDefaultName, DefaultName) : _name;
        internal set => Set(ref _name, value);
    }
    internal bool MatchesName(string name) =>
        _name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
        (_name == DefaultName && name.Equals(PortugueseDefaultName, StringComparison.OrdinalIgnoreCase)) ||
        (name == DefaultName && _name.Equals(PortugueseDefaultName, StringComparison.OrdinalIgnoreCase));

    internal void RefreshLanguage()
    {
        Notify(nameof(Name));
        Estimates.RefreshLanguage();
        Runs.RefreshLanguage();
    }
    internal HuntComparisonViewModel Estimates { get; }
    internal HuntComparisonViewModel Runs { get; }
    public HuntComparisonViewModel Comparison => Hourly ? Estimates : Runs;
    public bool Hourly
    {
        get => _hourly;
        set
        {
            if (!Set(ref _hourly, value)) return;
            Notify(nameof(Observed));
            Notify(nameof(Comparison));
        }
    }
    public bool Observed { get => !Hourly; set => Hourly = !value; }

    // Keep the original label on disk, independent of the display language.
    internal HuntSetup Snapshot() => new(_name, Estimates.Samples.ToArray(), Runs.Samples.ToArray());
}
