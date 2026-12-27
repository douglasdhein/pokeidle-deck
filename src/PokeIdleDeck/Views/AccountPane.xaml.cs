using System.Windows;
using System.Windows.Controls;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Views;

public partial class AccountPane : UserControl
{
    internal BrowserSession Session { get; }
    internal AccountViewModel Account => Session.Account;
    internal event Action<AccountViewModel>? FocusRequested, EditRequested;
    internal event Action? Closed;

    internal AccountPane(AccountViewModel account, SettingsStore store)
    {
        InitializeComponent();
        DataContext = account;
        Session = new BrowserSession(BrowserHost, store.ProfileDirectory(account.Slot), account);
    }

    private void OnResized(object sender, SizeChangedEventArgs e)
    {
        Volume.Visibility = ActualWidth >= 384 ? Visibility.Visible : Visibility.Collapsed;
        StateLabel.Visibility = ActualWidth >= 490 ? Visibility.Visible : Visibility.Collapsed;
        FocusButton.Visibility = Separator.Visibility = ActualWidth >= 255 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Mute(object sender, RoutedEventArgs e) => Account.Options.Muted = !Account.Options.Muted;
    private void ZoomIn(object sender, RoutedEventArgs e) => Account.ChangeZoom(5);
    private void ZoomOut(object sender, RoutedEventArgs e) => Account.ChangeZoom(-5);
    private void ResetZoom(object sender, RoutedEventArgs e) => Account.Options.Zoom = null;
    private void FocusAccount(object sender, RoutedEventArgs e) => FocusRequested?.Invoke(Account);
    private void Edit(object sender, RoutedEventArgs e) => EditRequested?.Invoke(Account);
    private async void Reload(object sender, RoutedEventArgs e) => await Session.ReloadAsync();
    private void Dismiss(object sender, RoutedEventArgs e) => Account.SetNotice(null);

    internal void CloseAccount(object sender, RoutedEventArgs e)
    {
        Session.Close();
        Closed?.Invoke();
    }
}
