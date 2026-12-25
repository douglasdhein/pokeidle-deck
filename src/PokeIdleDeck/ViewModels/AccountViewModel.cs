using PokeIdleDeck.Models;

namespace PokeIdleDeck.ViewModels;

public enum AccountState { Closed, Starting, Loading, Ready, Failed, Clearing }

public sealed class AccountViewModel : Observable
{
    private readonly Preferences _preferences;
    private AccountState _state;
    private bool _selected;
    private string _notice = "";

    public AccountViewModel(int slot, Preferences preferences)
    {
        Slot = slot;
        _preferences = preferences;
        Options = preferences.Accounts[slot - 1];
        Options.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Options.Name)) Notify(nameof(DisplayName));
            if (e.PropertyName == nameof(Options.Zoom)) Notify(nameof(Zoom));
            if (e.PropertyName is nameof(Options.Volume) or nameof(Options.Muted)) Notify(nameof(Silent));
        };
        preferences.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Preferences.DefaultZoom) && Options.Zoom is null) Notify(nameof(Zoom));
            if (e.PropertyName == nameof(Preferences.MuteAll)) Notify(nameof(Silent));
        };
    }

    public int Slot { get; }
    public AccountPreferences Options { get; }
    public string DisplayName => string.IsNullOrWhiteSpace(Options.Name) ? $"Account {Slot}" : Options.Name.Trim();
    public int Zoom => Options.Zoom ?? _preferences.DefaultZoom;
    public bool Silent => Options.Muted || _preferences.MuteAll || Options.Volume == 0;
    public bool IsSelected { get => _selected; set => Set(ref _selected, value); }
    public bool IsOpen => State is not (AccountState.Closed or AccountState.Clearing);
    public string Notice { get => _notice; set => Set(ref _notice, value); }

    public AccountState State
    {
        get => _state;
        internal set
        {
            if (!Set(ref _state, value)) return;
            Notify(nameof(IsOpen));
        }
    }

    public void ChangeZoom(int delta) => Options.Zoom = Preferences.LimitZoom(Zoom + delta);
}
