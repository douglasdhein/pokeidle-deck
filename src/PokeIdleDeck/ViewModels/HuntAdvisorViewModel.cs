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
        Accounts = deck.Accounts;
        _selected = Accounts[deck.Settings.LastActive - 1];
    }

    public AccountViewModel[] Accounts { get; }
    public AccountViewModel Selected
    {
        get => _selected;
        set
        {
            if (value != null && Set(ref _selected, value)) Notify(nameof(Slot));
        }
    }

    public HuntSlotViewModel Slot => _slots[Selected.Slot - 1] ??= new(Selected.Slot, _store) { Live = Selected.IsOpen };

    internal void ResetLive(int slot) => _slots[slot - 1]?.LiveComparison.ResetLive();
}

internal sealed class HuntSlotViewModel : Observable
{
    private readonly HuntStore _store;
    private readonly int _slot;
    private HuntSetupViewModel _selected;
    private bool _saved, _unreadable;
    private string _status;
    private bool _live;
    private string _liveStatus = "Open the map to see hunts.";
    public string LiveStatus { get => _liveStatus; internal set => Set(ref _liveStatus, value); }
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
        _status = _unreadable ? "Could not read the saved slot. Its file has been preserved."
            : _saved ? "Loaded the saved comparisons for this slot." : "In memory until you exit the deck. Save this slot to keep it.";
        if (Setups.Count == 0) Setups.Add(new(new("Current setup", [], []), Changed));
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
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool CanSave => !_unreadable;
    public bool CanForget => _saved || _unreadable;
    public bool CanRemove => Setups.Count > 1;

    private void Changed()
    {
        if (!_unreadable)
            Status = _saved ? "Unsaved changes in this slot." : "In memory until you exit the deck. Save this slot to keep it.";
    }

    internal string? NameSetup(string name, bool create)
    {
        name = name.Trim();
        if (name.Length is 0 or > HuntStore.MaxNameLength || name.Any(char.IsControl))
            return $"Enter a name of 1 to {HuntStore.MaxNameLength} characters.";
        if (Setups.Any(s => (create || s != Selected) && s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return "That setup already exists in this slot.";
        if (create)
        {
            if (Setups.Count >= HuntStore.MaxSetups) return $"Keep up to {HuntStore.MaxSetups} setups in this slot.";
            var setup = new HuntSetupViewModel(new(name, [], []), Changed);
            UpdateSetups([..Setups, setup], setup);
        }
        else Selected.Name = name;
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
            Status = "All setups in this slot saved locally. Draft fields stay in memory.";
        }
        catch (Exception ex) when (IsStorageError(ex)) { Status = "Save failed. Your changes are still in memory."; }
    }

    internal void Forget()
    {
        try
        {
            _store.Delete(_slot);
            _unreadable = _saved = false;
            Notify(nameof(CanSave));
            Notify(nameof(CanForget));
            Status = "Saved file deleted. Comparisons remain in memory until exit.";
        }
        catch (Exception ex) when (IsStorageError(ex)) { Status = "Could not delete the saved file."; }
    }
}

internal sealed class HuntSetupViewModel : Observable
{
    private string _name;
    private bool _hourly;
    internal HuntSetupViewModel(HuntSetup data, Action changed)
    {
        _name = data.Name;
        _hourly = data.Estimates.Length != 0 || data.Runs.Length == 0;
        Estimates = new(true, data.Estimates, changed);
        Runs = new(false, data.Runs, changed);
    }

    public string Name { get => _name; internal set => Set(ref _name, value); }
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

    internal HuntSetup Snapshot() => new(Name, Estimates.Samples.ToArray(), Runs.Samples.ToArray());
}
