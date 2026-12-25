using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using PokeIdleDeck.Models;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Views;

internal enum SettingsPage { General, Accounts, Hunt, About }

public partial class SettingsWindow : Window
{
    private readonly Func<AccountViewModel, Task> _clear;
    private AccountViewModel? Selected => Slots.SelectedItem as AccountViewModel;
    private bool _clearing;

    internal SettingsWindow(DeckViewModel deck, SettingsPage page, AccountViewModel? target, Func<AccountViewModel, Task> clear)
    {
        InitializeComponent();
        _clear = clear;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Layouts.ItemsSource = Enum.GetValues<LayoutMode>();
        Startups.ItemsSource = Enum.GetValues<StartupMode>();
        DataContext = deck;
        Slots.SelectedItem = target ?? deck.Accounts[deck.Settings.LastActive - 1];
        (page switch
        {
            SettingsPage.Accounts => AccountsTab,
            SettingsPage.Hunt => HuntTab,
            SettingsPage.About => AboutTab,
            _ => GeneralTab
        }).IsChecked = true;

        string runtime;
        try { runtime = CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        catch (Exception) { runtime = "unavailable"; }
        VersionLabel.Text = $"Version {typeof(App).Assembly.GetName().Version?.ToString(3)}  ·  Windows x64  ·  WebView2 {runtime}";
    }

    private void ZoomIn(object sender, RoutedEventArgs e) => Selected?.ChangeZoom(5);
    private void ZoomOut(object sender, RoutedEventArgs e) => Selected?.ChangeZoom(-5);
    private void DefaultZoom(object sender, RoutedEventArgs e)
    {
        if (Selected is { } account) account.Options.Zoom = null;
    }

    private void DragTitle(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_clearing) e.Cancel = true;
        base.OnClosing(e);
    }

    private async void ClearData(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } account) return;
        var answer = MessageBox.Show(this,
            $"Close slot {account.Slot} ({account.DisplayName}) and clear its cookies, cache and other browsing data?\n\nYou will need to sign in again. This cannot be undone.",
            "Clear local data", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        _clearing = true;
        Body.IsEnabled = false;
        try
        {
            await _clear(account);
            MessageBox.Show(this, $"Slot {account.Slot} is closed. Its local browsing data was cleared.",
                "Profile cleared", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception)
        {
            MessageBox.Show(this, "Could not confirm that all browsing data was cleared. Keep this profile closed and retry.",
                "Clear failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            Body.IsEnabled = true;
            _clearing = false;
        }
    }
}
