using PokeIdleDeck.Models;

namespace PokeIdleDeck.ViewModels;

public readonly record struct Cell(int Row, int Column, int Span = 1);

public sealed class DeckViewModel : Observable
{
    private LayoutMode _layout;

    public DeckViewModel(Preferences preferences)
    {
        Settings = preferences;
        Layout = preferences.DefaultLayout;
        Accounts = Enumerable.Range(1, Preferences.SlotCount)
            .Select(slot => new AccountViewModel(slot, preferences)).ToArray();
    }

    public Preferences Settings { get; }
    public AccountViewModel[] Accounts { get; }
    public LayoutMode Layout { get => _layout; set => Set(ref _layout, value); }
    public IEnumerable<AccountViewModel> OpenAccounts => Accounts.Where(a => a.IsOpen);

    public void Select(AccountViewModel? target)
    {
        foreach (var account in Accounts) account.IsSelected = account == target;
        if (target != null) Settings.LastActive = target.Slot;
    }

    public void EnsureSelection()
    {
        Select(OpenAccounts.FirstOrDefault(a => a.Slot == Settings.LastActive) ?? OpenAccounts.FirstOrDefault());
    }

    public static (int Rows, int Columns, Cell[] Cells) Arrange(LayoutMode layout, int count, bool portrait)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, Preferences.SlotCount);
        if (count == 0) return (1, 1, []);
        if (layout == LayoutMode.Focus) return (1, 1, [new(0, 0)]);
        if (layout == LayoutMode.Columns) return (1, count, Enumerable.Range(0, count).Select(i => new Cell(0, i)).ToArray());
        return count switch
        {
            1 => (1, 1, [new(0, 0)]),
            2 when portrait => (2, 1, [new(0, 0), new(1, 0)]),
            2 => (1, 2, [new(0, 0), new(0, 1)]),
            3 => (2, 2, [new(0, 0), new(0, 1), new(1, 0, 2)]),
            _ => (2, 2, [new(0, 0), new(0, 1), new(1, 0), new(1, 1)])
        };
    }
}
