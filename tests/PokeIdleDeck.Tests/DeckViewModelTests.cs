using PokeIdleDeck.Models;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Tests;

public sealed class DeckViewModelTests
{
    [Fact]
    public void SelectionRestoresLastActiveThenFallsBackToTheFirstOpenSlot()
    {
        var deck = new DeckViewModel(new Preferences { LastActive = 3 });
        var first = deck.Accounts[0];
        var third = deck.Accounts[2];
        first.State = AccountState.Loading;
        third.State = AccountState.Ready;

        deck.EnsureSelection();
        Assert.Same(third, Assert.Single(deck.Accounts, a => a.IsSelected));
        third.State = AccountState.Clearing;
        deck.EnsureSelection();
        Assert.Same(first, Assert.Single(deck.Accounts, a => a.IsSelected));
        Assert.Equal(1, deck.Settings.LastActive);
        first.State = AccountState.Closed;
        deck.EnsureSelection();
        Assert.Empty(deck.OpenAccounts);
        Assert.DoesNotContain(deck.Accounts, a => a.IsSelected);
        Assert.Equal(1, deck.Settings.LastActive);
    }

    [Fact]
    public void SwitchingLayoutsPreservesTheFourOpenAccountsAndTheirSelection()
    {
        var settings = new Preferences { DefaultLayout = LayoutMode.Columns };
        var deck = new DeckViewModel(settings);
        Assert.Equal(LayoutMode.Columns, deck.Layout);
        Assert.Equal(new[] { 1, 2, 3, 4 }, deck.Accounts.Select(a => a.Slot));
        foreach (var account in deck.Accounts) account.State = AccountState.Ready;
        var original = deck.OpenAccounts.ToArray();
        deck.Select(original[3]);

        foreach (var layout in Enum.GetValues<LayoutMode>())
        {
            deck.Layout = layout;
            Assert.Equal(original, deck.OpenAccounts);
            Assert.Same(original[3], Assert.Single(deck.Accounts, a => a.IsSelected));
            Assert.Equal(4, settings.LastActive);
            Assert.Equal(LayoutMode.Columns, settings.DefaultLayout);
        }
    }

    [Fact]
    public void GlobalZoomUpdatesOnlyAccountsThatFollowTheDefault()
    {
        var deck = new DeckViewModel(new Preferences { DefaultZoom = 90 });
        var first = deck.Accounts[0];
        var second = deck.Accounts[1];
        first.ChangeZoom(10);
        Assert.Equal(100, first.Zoom);
        Assert.Equal(90, second.Zoom);
        Assert.PropertyChanged(second, nameof(second.Zoom), () => deck.Settings.DefaultZoom = 120);
        Assert.Equal(120, second.Zoom);
        Assert.Equal(100, first.Zoom);

        first.ChangeZoom(150);
        Assert.Equal(200, first.Zoom);
        first.ChangeZoom(-170);
        Assert.Equal(40, first.Zoom);
        Assert.PropertyChanged(first, nameof(first.Zoom), () => first.Options.Zoom = null);
        Assert.Equal(120, first.Zoom);
    }

    [Fact]
    public void GlobalMutePreservesIndividualMuteAndVolume()
    {
        var deck = new DeckViewModel(new Preferences());
        var first = deck.Accounts[0];
        var second = deck.Accounts[1];
        first.Options.Muted = true;
        second.Options.Volume = 35;
        Assert.True(first.Silent);
        Assert.False(second.Silent);
        Assert.PropertyChanged(second, nameof(second.Silent), () => deck.Settings.MuteAll = true);
        Assert.All(deck.Accounts, account => Assert.True(account.Silent));
        deck.Settings.MuteAll = false;
        Assert.True(first.Silent);
        Assert.False(second.Silent);
        Assert.Equal(35, second.Options.Volume);
        Assert.PropertyChanged(second, nameof(second.Silent), () => second.Options.Volume = 0);
        Assert.True(second.Silent);
        Assert.False(second.Options.Muted);
    }

    [Fact]
    public void DisplayNameIsTrimmedAndFallsBackToTheSlotNumber()
    {
        var account = new DeckViewModel(new Preferences()).Accounts[1];
        Assert.PropertyChanged(account, nameof(account.DisplayName), () => account.Options.Name = "  West  ");
        Assert.Equal("West", account.DisplayName);
        account.Options.Name = "   ";
        Assert.Equal("Account 2", account.DisplayName);
    }

    [Theory]
    [InlineData(LayoutMode.Grid, 0, 1, 1)]
    [InlineData(LayoutMode.Grid, 1, 1, 1)]
    [InlineData(LayoutMode.Grid, 2, 1, 2)]
    [InlineData(LayoutMode.Grid, 3, 2, 2)]
    [InlineData(LayoutMode.Grid, 4, 2, 2)]
    [InlineData(LayoutMode.Columns, 0, 1, 1)]
    [InlineData(LayoutMode.Columns, 1, 1, 1)]
    [InlineData(LayoutMode.Columns, 2, 1, 2)]
    [InlineData(LayoutMode.Columns, 3, 1, 3)]
    [InlineData(LayoutMode.Columns, 4, 1, 4)]
    [InlineData(LayoutMode.Focus, 0, 1, 1)]
    [InlineData(LayoutMode.Focus, 1, 1, 1)]
    [InlineData(LayoutMode.Focus, 2, 1, 1)]
    [InlineData(LayoutMode.Focus, 3, 1, 1)]
    [InlineData(LayoutMode.Focus, 4, 1, 1)]
    public void LayoutCoversEveryVisibleCellExactlyOnceInReadingOrder(
        LayoutMode mode, int count, int expectedRows, int expectedColumns)
    {
        foreach (var portrait in new[] { false, true })
        {
            var (rows, columns, cells) = DeckViewModel.Arrange(mode, count, portrait);
            var stacked = portrait && mode == LayoutMode.Grid && count == 2;
            Assert.Equal(stacked ? 2 : expectedRows, rows);
            Assert.Equal(stacked ? 1 : expectedColumns, columns);
            Assert.Equal(mode == LayoutMode.Focus ? Math.Min(1, count) : count, cells.Length);

            var covered = new List<int>();
            foreach (var cell in cells)
            {
                Assert.InRange(cell.Row, 0, rows - 1);
                Assert.InRange(cell.Column, 0, columns - 1);
                Assert.InRange(cell.Span, 1, columns - cell.Column);
                covered.AddRange(Enumerable.Range(cell.Row * columns + cell.Column, cell.Span));
            }
            Assert.Equal(Enumerable.Range(0, count == 0 ? 0 : rows * columns), covered);
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void InvalidAccountCountsAreRejected(int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DeckViewModel.Arrange(LayoutMode.Grid, count, false));
    }
}
