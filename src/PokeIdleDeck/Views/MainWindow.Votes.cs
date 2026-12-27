using System.Windows;
using PokeIdleDeck.Models;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Views;

public partial class MainWindow
{
    private AccountPane? _votePane;
    private long _voteGeneration;
    private long _nextVoteRead;
    private bool _readingVote;

    private void SyncVoteFocus()
    {
        var pane = !_closing && Deck.Layout == LayoutMode.Focus &&
            _activeAccount is { IsSelected: true, State: AccountState.Ready } account
            ? Panes[account.Slot - 1] : null;
        if (_votePane == pane) return;
        _voteGeneration++;
        _votePane?.Account.ShowVote(null);
        _votePane = pane;
        _nextVoteRead = 0;
        UpdateVote();
    }

    private async void UpdateVote()
    {
        if (_votePane is not { } pane || !pane.IsVisible || WindowState == WindowState.Minimized) return;
        var account = pane.Account;
        account.ShowVote(account.Vote.Remaining(DateTimeOffset.UtcNow));
        if (_readingVote || !IsActive || Environment.TickCount64 < _nextVoteRead) return;

        var generation = _voteGeneration;
        bool Current() => generation == _voteGeneration && IsActive && WindowState != WindowState.Minimized &&
            !_closing && Deck.Layout == LayoutMode.Focus && account.IsSelected && pane.IsVisible;
        _readingVote = true;
        try
        {
            var reading = await pane.Session.ReadVoteAsync(Current);
            if (!Current()) return;
            var now = DateTimeOffset.UtcNow;
            account.Vote.Observe(reading, now);
            account.ShowVote(account.Vote.Remaining(now));
            // The visible clock runs locally each second. Sample less frequently
            // during long cooldowns and check sooner when a vote may have changed.
            _nextVoteRead = Environment.TickCount64 + (reading?.Seconds > 60 ? 15_000 : 2_000);
        }
        finally { _readingVote = false; }
    }
}
