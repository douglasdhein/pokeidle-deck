using PokeIdleDeck.Models;

namespace PokeIdleDeck.ViewModels;

public enum AccountState { Closed, Starting, Loading, Ready, Failed, Clearing }

public sealed class AccountViewModel : Observable
{
    private readonly Preferences _preferences;
    private AccountState _state;
    private bool _selected;
    private Func<string>? _notice;

    public AccountViewModel(int slot, Preferences preferences)
    {
        Slot = slot;
        _preferences = preferences;
        Options = preferences.Accounts[slot - 1];
        Options.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Options.Name))
            {
                Notify(nameof(DisplayName));
                Notify(nameof(EditableName));
            }
            if (e.PropertyName == nameof(Options.Zoom)) Notify(nameof(Zoom));
            if (e.PropertyName is nameof(Options.Volume) or nameof(Options.Muted)) Notify(nameof(Silent));
        };
        preferences.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Preferences.Language))
            {
                Notify(nameof(DisplayName));
                Notify(nameof(EditableName));
                Notify(nameof(StateLabel));
                Notify(nameof(Notice));
            }
            if (e.PropertyName == nameof(Preferences.DefaultZoom) && Options.Zoom is null) Notify(nameof(Zoom));
            if (e.PropertyName == nameof(Preferences.MuteAll)) Notify(nameof(Silent));
        };
    }

    public int Slot { get; }
    public AccountPreferences Options { get; }
    // Translate the original generated labels without rewriting stored or custom names.
    private string DefaultName => Ui.Choose($"Conta {Slot}", $"Account {Slot}");
    public string EditableName
    {
        get => Options.Name == $"Account {Slot}" ? DefaultName : Options.Name;
        set => Options.Name = value;
    }
    public string DisplayName => string.IsNullOrWhiteSpace(Options.Name) ? DefaultName : EditableName.Trim();
    public int Zoom => Options.Zoom ?? _preferences.DefaultZoom;
    public bool Silent => Options.Muted || _preferences.MuteAll || Options.Volume == 0;
    public bool IsSelected { get => _selected; set => Set(ref _selected, value); }
    public bool IsOpen => State is not (AccountState.Closed or AccountState.Clearing);
    public string Notice => _notice?.Invoke() ?? "";
    internal void SetNotice(Func<string>? notice) => Set(ref _notice, notice, nameof(Notice));

    public string StateLabel => State switch
    {
        AccountState.Starting => Ui.Choose("Iniciando", "Starting"),
        AccountState.Loading => Ui.Choose("Carregando", "Loading"),
        AccountState.Ready => Ui.Choose("Pronto", "Ready"),
        AccountState.Failed => Ui.Choose("Falha", "Failed"),
        AccountState.Clearing => Ui.Choose("Limpando", "Clearing"),
        _ => Ui.Choose("Fechado", "Closed")
    };

    public AccountState State
    {
        get => _state;
        internal set
        {
            if (!Set(ref _state, value)) return;
            Notify(nameof(StateLabel));
            Notify(nameof(IsOpen));
        }
    }

    public void ChangeZoom(int delta) => Options.Zoom = Preferences.LimitZoom(Zoom + delta);
}
