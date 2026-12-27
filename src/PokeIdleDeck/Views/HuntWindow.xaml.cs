using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Views;

public partial class HuntWindow : Window
{
    private readonly HuntAdvisorViewModel _advisor;
    private AccountViewModel? _pendingAccount;
    private bool _creating, _confirming, _activateLive;
    private string _initialName = "";
    private bool? _compact;
    private HuntSlotViewModel Current => _advisor.Slot;
    private HuntComparisonViewModel Comparison => Current.Comparison;

    internal HuntWindow(HuntAdvisorViewModel advisor)
    {
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _advisor = advisor;
        DataContext = advisor;
        UpdateMode();
    }

    internal void UpdateMode()
    {
        if (_compact == Current.Live) return;
        _compact = Current.Live;
        MinWidth = Current.Live ? 510 : 752;
        Width = Math.Min(Current.Live ? 540 : 860, SystemParameters.WorkArea.Width);
        ScrollToFirst();
    }

    internal void RefreshLanguage()
    {
        if (!NameOverlay.IsVisible) return;
        NameHeading.Text = _creating ? Ui.Text.HuntNewSetup : Ui.Text.HuntRenameSetup;
        // Follow the translated default label without overwriting a draft.
        if (!_creating && SetupName.Text == _initialName && _initialName != Current.Selected.Name)
        {
            _initialName = Current.Selected.Name;
            SetupName.Text = _initialName;
            SetupName.SelectAll();
        }
        if (NameError.Text.Length != 0)
            NameError.Text = Current.ValidateSetupName(SetupName.Text, _creating) ?? "";
    }

    internal void Follow(AccountViewModel? account, bool activateLive = false)
    {
        // A deliberate Hunt click switches back to live results even on the same slot.
        // Keep any open editor bound to its original slot until the user finishes.
        _activateLive = activateLive || (_activateLive && account == _pendingAccount);
        _pendingAccount = account == _advisor.Selected && !_activateLive ? null : account;
        ApplyPendingAccount();
    }

    private void ApplyPendingAccount()
    {
        if (_pendingAccount == null || !Body.IsEnabled || _confirming) return;
        var account = _pendingAccount;
        var followLive = (Current.Live || _activateLive) && account.IsOpen;
        _pendingAccount = null;
        _activateLive = false;
        _advisor.Selected = account;
        if (followLive) Current.Live = true;
        Comparison.ShowEntries = false;
        ScrollToFirst();
    }

    private void ScrollToFirst()
    {
        if (RankingRows.Template?.FindName("RowScroll", RankingRows) is ScrollViewer viewer)
            viewer.ScrollToHome();
    }

    private void FilterUnlocks(object sender, RoutedEventArgs e) => ScrollToFirst();

    private void SelectGoal(object sender, RoutedEventArgs e)
    {
        Comparison.Goal = sender == XPGoal ? HuntGoal.Experience : sender == CoinsGoal ? HuntGoal.Gold
            : sender == ShinyGoal ? HuntGoal.Shiny : HuntGoal.Balanced;
        ScrollToFirst();
    }

    private void SelectMap(object sender, RoutedEventArgs e)
    {
        Comparison.SelectedMap = ((HuntMap)((Button)sender).DataContext).Map;
        ScrollToFirst();
    }
    private void FillMap(object sender, RoutedEventArgs e)
    {
        Comparison.Map = (string)((Button)sender).DataContext;
        XPBox.Focus();
    }

    private void SelectSource(object sender, RoutedEventArgs e)
    {
        Current.Live = sender == LiveTab;
        if (!Current.Live) Current.Selected.Hourly = sender == EstimateTab;
    }

    private void ClearLiveHunts(object sender, RoutedEventArgs e)
    {
        if (Current.Live) Current.LiveComparison.ResetLive();
    }

    private void ToggleEntries(object sender, RoutedEventArgs e)
    {
        if (!Current.Live) Comparison.ShowEntries = !Comparison.ShowEntries;
    }

    private void RemoveEntry(object sender, RoutedEventArgs e)
    {
        if (!Current.Live && ((Button)sender).DataContext is HuntRow { Sample: { } sample }) Comparison.Remove(sample);
    }

    private void StartEntry(object sender, RoutedEventArgs e)
    {
        if (Current.Live) return;
        if (Comparison.SelectedMap != null && Comparison.Hunt.Length == 0) Comparison.Map = Comparison.SelectedMap;
        Body.IsEnabled = false;
        EntryOverlay.Visibility = Visibility.Visible;
        (Comparison.Batch ? PasteBox : HuntName).Focus();
    }

    private void CancelEntry(object sender, RoutedEventArgs e)
    {
        EntryOverlay.Visibility = Visibility.Collapsed;
        Body.IsEnabled = true;
        ApplyPendingAccount();
        if (IsActive) OpenEntry.Focus();
    }

    private void Submit(object sender, RoutedEventArgs e)
    {
        if (Current.Live || !Comparison.Submit()) return;
        CancelEntry(sender, e);
        ScrollToFirst();
    }

    private void Save(object sender, RoutedEventArgs e) => Current.Save();

    private void Confirm(string question, Action action)
    {
        _confirming = true;
        try
        {
            if (DeckDialog.Confirm(this, question, Ui.Text.HuntTitle))
                action();
        }
        finally
        {
            _confirming = false;
            ApplyPendingAccount();
        }
    }

    private void Forget(object sender, RoutedEventArgs e)
    {
        Confirm(Ui.Choose(
            $"Excluir o arquivo de caças do perfil {_advisor.Selected.Slot}? As comparações ficam disponíveis na memória até você sair do aplicativo.",
            $"Delete the saved hunt file for slot {_advisor.Selected.Slot}? In-memory comparisons will stay available until exit."),
            Current.Forget);
    }

    private void Clear(object sender, RoutedEventArgs e)
    {
        if (Current.Live) return;
        var source = Comparison.Hourly
            ? Ui.Choose("estimativas por hora", "hourly estimates")
            : Ui.Choose("partidas registradas", "recorded runs");
        Confirm(Ui.Choose(
            $"Limpar as {source} de todos os mapas desta configuração? Salve o perfil para atualizar o arquivo local.",
            $"Clear all {source} across every map for this setup? Save the slot to update any saved file."),
            Comparison.Clear);
    }

    private void DeleteSetup(object sender, RoutedEventArgs e)
    {
        Confirm(Ui.Choose(
            "Excluir esta configuração e suas duas listas? Salve o perfil para atualizar o arquivo local.",
            "Remove this setup and both its lists? Save the slot to update any saved file."), Current.RemoveSetup);
    }

    private void EditName(object sender, RoutedEventArgs e)
    {
        _creating = sender == NewSetup;
        NameError.Text = "";
        _initialName = _creating ? "" : Current.Selected.Name;
        SetupName.Text = _initialName;
        Body.IsEnabled = false;
        NameOverlay.Visibility = Visibility.Visible;
        RefreshLanguage();
        SetupName.Focus();
        SetupName.SelectAll();
    }

    private void ApplyName(object sender, RoutedEventArgs e)
    {
        if (Current.NameSetup(SetupName.Text, _creating) is { } error) NameError.Text = error;
        else CancelName(sender, e);
    }

    private void CancelName(object sender, RoutedEventArgs e)
    {
        NameOverlay.Visibility = Visibility.Collapsed;
        Body.IsEnabled = true;
        ApplyPendingAccount();
        if (IsActive) Setups.Focus();
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Close();
    private void DragTitle(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void Shortcut(object sender, KeyEventArgs e)
    {
        if (NameOverlay.IsVisible && e.Key == Key.Enter && SetupName.IsKeyboardFocused)
        {
            e.Handled = true;
            ApplyName(sender, e);
        }
        else if (e.Key == Key.Escape && !Setups.IsDropDownOpen)
        {
            e.Handled = true;
            if (NameOverlay.IsVisible) CancelName(sender, e);
            else if (EntryOverlay.IsVisible) CancelEntry(sender, e);
            else Close();
        }
    }
}
