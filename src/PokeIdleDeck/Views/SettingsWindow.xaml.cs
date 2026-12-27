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
        catch (Exception) { runtime = Ui.Choose("indisponível", "unavailable"); }
        VersionLabel.Text = $"{Ui.Choose("Versão", "Version")} {typeof(App).Assembly.GetName().Version?.ToString(3)}  ·  Windows x64  ·  WebView2 {runtime}";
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
        var prompt = Ui.Choose(
            $"Fechar o perfil {account.Slot} ({account.DisplayName}) e apagar cookies, cache e outros dados de navegação?\n\nVocê precisará entrar novamente. Essa ação é irreversível.",
            $"Close slot {account.Slot} ({account.DisplayName}) and clear its cookies, cache and other browsing data?\n\nYou will need to sign in again. This cannot be undone.");
        if (!DeckDialog.Confirm(this, prompt, Ui.Choose("Limpar dados locais", "Clear local data"))) return;

        _clearing = true;
        Body.IsEnabled = false;
        try
        {
            await _clear(account);
            DeckDialog.ShowInfo(this, Ui.Choose(
                $"O perfil {account.Slot} foi fechado e seus dados locais de navegação foram apagados.",
                $"Slot {account.Slot} is closed. Its local browsing data was cleared."),
                Ui.Choose("Dados do perfil apagados", "Profile cleared"));
        }
        catch (Exception)
        {
            DeckDialog.ShowInfo(this, Ui.Choose(
                "Não foi possível confirmar a remoção de todos os dados de navegação. Mantenha o perfil fechado e tente novamente.",
                "Could not confirm that all browsing data was cleared. Keep this profile closed and retry."),
                Ui.Choose("Falha ao limpar dados", "Clear failed"));
        }
        finally
        {
            Body.IsEnabled = true;
            _clearing = false;
        }
    }
}
