using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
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
        _watchedSlot.LiveStatus = !account.IsOpen ? "Open this slot to follow its hunts."
            : !account.IsSelected ? "Paused. Focus this slot in the deck to follow it."
            : account.State != AccountState.Ready ? "Waiting for the game."
            : "Checking the active Pokémon and hunt catalogue…";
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
            var reason = "Waiting for the game to finish loading.";
            var snapshot = await session.ReadHuntSnapshotAsync(Current, message => reason = message);
            if (!Current()) return;
            if (snapshot != null)
            {
                slot.LiveComparison.ReplaceLive(snapshot);
                slot.LiveStatus = snapshot.Hunts.Count == snapshot.Total
                    ? "Risk shows estimated HP used per fight. Unrated hunts appear last."
                    : $"Partial catalogue · {snapshot.Hunts.Count} of {snapshot.Total} hunts recognized.";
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
            slot.LiveStatus = items is { Count: > 0 }
                ? "Catalogue unavailable. Showing map previews only."
                : reason;
            _huntTimer.Interval = items is { Count: > 0 } ? TimeSpan.FromMilliseconds(700) : TimeSpan.FromSeconds(2);
        }
        finally
        {
            _readingHunts = false;
            if (generation != _huntGeneration && CanReadHunts()) ReadHuntPanel(null, EventArgs.Empty);
        }
    }
}
