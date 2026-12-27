using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Views;

public partial class MainWindow
{
    private readonly DispatcherTimer _huntTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromSeconds(3)
    };
    private HuntSlotViewModel? _watchedSlot;
    private long _huntGeneration;
    private bool _readingHunts;

    private void StartHuntUpdates()
    {
        if (_advisor == null) return;
        _advisor.PropertyChanged += HuntSelectionChanged;
        foreach (var account in Deck.Accounts) account.PropertyChanged += HuntSessionChanged;
        _huntTimer.Tick += ReadHuntPanel;
        HuntFocusChanged();
    }

    private void StopHuntUpdates()
    {
        _huntGeneration++;
        _huntTimer.Stop();
        _huntTimer.Tick -= ReadHuntPanel;
        if (_watchedSlot != null) _watchedSlot.PropertyChanged -= HuntSelectionChanged;
        _watchedSlot = null;
        if (_advisor == null) return;
        _advisor.PropertyChanged -= HuntSelectionChanged;
        foreach (var account in Deck.Accounts)
        {
            account.PropertyChanged -= HuntSessionChanged;
            _advisor.ResetLive(account.Slot);
        }
    }

    private void HuntSelectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HuntAdvisorViewModel.Selected) or nameof(HuntSlotViewModel.Live))
            HuntFocusChanged();
    }

    private void HuntSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AccountViewModel.State) || sender is not AccountViewModel account) return;
        if (account.State != AccountState.Ready) _advisor?.ResetLive(account.Slot);
        if (_advisor?.Selected == account) HuntFocusChanged();
    }

    private void HuntFocusChanged()
    {
        _huntGeneration++;
        _huntTimer.Stop();
        if (_watchedSlot != null) _watchedSlot.PropertyChanged -= HuntSelectionChanged;
        if (_advisor == null || _huntWindow == null || _closing) return;
        _watchedSlot = _advisor.Slot;
        _huntWindow.UpdateMode();
        _watchedSlot.PropertyChanged += HuntSelectionChanged;
        if (!_watchedSlot.Live) return;
        var account = _advisor.Selected;
        _watchedSlot.SetLiveStatus(() => !account.IsOpen ? Ui.Choose("Abra este perfil para ver as caças.", "Open this slot to follow its hunts.")
            : !account.IsSelected ? Ui.Choose("Em pausa. Selecione este perfil no deck.", "Paused. Focus this slot in the deck to follow it.")
            : account.State != AccountState.Ready ? Ui.Choose("Aguardando o jogo.", "Waiting for the game.")
            : Ui.Choose("Verificando o Pokémon em campo e o catálogo de caças…", "Checking the active Pokémon and hunt catalogue…"));
        if (_watchedSlot.LiveComparison.HasSnapshot) _watchedSlot.LiveComparison.ResetLive();
        if (account.IsSelected && account.State == AccountState.Ready)
        {
            _huntTimer.Interval = TimeSpan.FromSeconds(3);
            _huntTimer.Start();
            // Coalesce focus changes while bindings and the selected pane settle.
            var generation = _huntGeneration;
            Dispatcher.InvokeAsync(() =>
            {
                if (generation == _huntGeneration) ReadHuntPanel(null, EventArgs.Empty);
            }, DispatcherPriority.Background);
        }
    }

    private bool CanReadHunts() => !_closing && _advisor != null && _watchedSlot?.Live == true
        && _huntWindow is { IsVisible: true, WindowState: not WindowState.Minimized }
        && IsVisible && WindowState != WindowState.Minimized && (IsActive || _huntWindow.IsActive)
        && _advisor.Selected == _activeAccount && _activeAccount is { IsSelected: true, State: AccountState.Ready }
        && Panes[_activeAccount.Slot - 1].IsVisible;

    private async void ReadHuntPanel(object? sender, EventArgs e)
    {
        if (_readingHunts || !CanReadHunts()) return;
        var generation = _huntGeneration;
        var slot = _watchedSlot!;
        _readingHunts = true;
        try
        {
            var session = Panes[_activeAccount!.Slot - 1].Session;
            bool Current() => generation == _huntGeneration && CanReadHunts();
            var reason = HuntUnavailable.Loading;
            var snapshot = await session.ReadHuntSnapshotAsync(Current, message => reason = message);
            if (!Current()) return;
            if (snapshot != null)
            {
                slot.LiveComparison.ReplaceLive(snapshot);
                int count = snapshot.Hunts.Count, total = snapshot.Total;
                slot.SetLiveStatus(count == total ? HuntRiskNote : () => Ui.Choose(
                    $"Catálogo parcial · {count} de {total} caças identificadas.",
                    $"Partial catalogue · {count} of {total} hunts recognized."));
                _huntTimer.Interval = TimeSpan.FromSeconds(3);
                return;
            }

            // Keep the old map comparison available on incompatible game versions.
            // Never mix previews with a prediction for a previous Pokémon.
            if (slot.LiveComparison.HasSnapshot) slot.LiveComparison.ResetLive();
            var items = await session.ReadVisibleHuntsAsync();
            if (!Current()) return;
            if (items is { Count: > 0 }) slot.LiveComparison.UpdateLive(items);
            else slot.LiveComparison.ResetLive();
            slot.SetLiveStatus(items is { Count: > 0 }
                ? () => Ui.Choose("Catálogo indisponível. Exibindo apenas prévias do mapa.",
                    "Catalogue unavailable. Showing map previews only.")
                : () => HuntMessage(reason));
            _huntTimer.Interval = items is { Count: > 0 } ? TimeSpan.FromMilliseconds(700) : TimeSpan.FromSeconds(2);
        }
        finally
        {
            _readingHunts = false;
            if (generation != _huntGeneration && CanReadHunts()) ReadHuntPanel(null, EventArgs.Empty);
        }
    }

    internal static string HuntRiskNote() => Ui.Choose(
        "O risco indica a vida perdida por luta. Caças sem classificação ficam no fim.",
        "Risk shows estimated HP used per fight. Unrated hunts appear last.");

    private static string HuntMessage(HuntUnavailable reason) => reason switch
    {
        HuntUnavailable.NoPokemon => Ui.Choose("Aguardando um Pokémon em campo na conta em foco.",
            "Waiting for an active Pokémon in the focused game."),
        HuntUnavailable.MissingModule => Ui.Choose("Pokémon em campo. Módulo do jogo indisponível nesta versão.",
            "Active card detected. The game module is unavailable in this version."),
        HuntUnavailable.WaitingForRules => Ui.Choose("Pokémon em campo. Aguardando caças e regras de combate.",
            "Active card detected. Waiting for hunt data and combat rules."),
        HuntUnavailable.Unsupported => Ui.Choose("Formato do catálogo incompatível. Não foi possível calcular as recomendações.",
            "The hunt catalogue format is unsupported. No recommendation was calculated."),
        _ => Ui.Choose("Aguardando o carregamento do jogo.", "Waiting for the game to finish loading.")
    };
}
