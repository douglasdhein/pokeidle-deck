using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PokeIdleDeck.Models;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Views;

public partial class MainWindow : Window
{
    private readonly SettingsStore _store;
    private readonly PerformanceSampler _sampler = new();
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _audioTimer = new() { Interval = TimeSpan.FromMilliseconds(75) };
    private readonly FullscreenController _fullscreen;
    private HuntAdvisorViewModel? _advisor;
    private HuntWindow? _huntWindow;
    private AccountViewModel? _activeAccount;
    private readonly bool _recovered;
    private bool _sampling, _mixing, _closing, _canClose, _portrait, _changed;
    private Task _saving = Task.CompletedTask;
    private Func<string>? _warning;
    internal DeckViewModel Deck { get; }
    internal AccountPane[] Panes { get; }

    public MainWindow(SettingsStore store)
    {
        _store = store;
        Deck = new DeckViewModel(store.Load(out _recovered));
        Ui.SetLanguage(Deck.Settings.Language);
        InitializeComponent();
        _fullscreen = new FullscreenController(this);
        SizeChanged += UpdateFramePadding;
        LocationChanged += UpdateFramePadding;
        DpiChanged += UpdateFramePadding;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        if (Deck.Settings.Window is { IsValid: true } saved)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            SourceInitialized += (_, _) => _fullscreen.RestorePlacement(saved);
        }
        DataContext = Deck;
        Panes = Deck.Accounts.Select(account => new AccountPane(account, store)).ToArray();
        foreach (var pane in Panes)
        {
            pane.Visibility = Visibility.Hidden;
            Board.Children.Add(pane);
            pane.AddHandler(GotFocusEvent, new RoutedEventHandler(PaneFocused), handledEventsToo: true);
            pane.AddHandler(GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(PaneFocused), handledEventsToo: true);
            pane.AddHandler(PreviewMouseDownEvent, new MouseButtonEventHandler(PaneFocused), handledEventsToo: true);
            pane.FocusRequested += _ => { if (SelectPane(pane)) FocusMode.IsChecked = true; };
            pane.EditRequested += account => ShowSettings(SettingsPage.Accounts, account);
            pane.Closed += () => ArrangeBoard();
            pane.Session.AudioChanged += () => _audioTimer.Start();
            pane.Account.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(AccountViewModel.State)) SyncVoteFocus();
            };
        }
        _saveTimer.Tick += async (_, _) =>
        {
            if (!_saving.IsCompleted) return;
            _saveTimer.Stop();
            await (_saving = SaveSettingsAsync());
        };
        _clock.Tick += (_, _) => { Sample(); UpdateVote(); };
        Activated += (_, _) =>
        {
            _nextVoteRead = 0;
            UpdateVote();
        };
        _audioTimer.Tick += (_, _) => { _audioTimer.Stop(); MixAudio(); };
        (Deck.Layout switch
        {
            LayoutMode.Columns => ColumnMode,
            LayoutMode.Focus => FocusMode,
            _ => GridMode
        }).IsChecked = true;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        // Wait until WPF has applied the native show state before capturing the F11 return bounds.
        if (Deck.Settings.Window is { IsValid: true, Fullscreen: true })
        {
            _ = Dispatcher.InvokeAsync(() =>
            {
                if (!_closing && !_fullscreen.Active) ToggleFullscreen();
            }, DispatcherPriority.Loaded);
        }
        UpdateFramePadding(sender, e);
        if (_recovered) Warn(() => Ui.Choose(
            "Não foi possível ler as configurações. Os perfis foram preservados. Suas alterações salvarão novas preferências.",
            "Settings could not be read. Profiles remain on disk. Changes will save new preferences."));
        var opening = new List<Task>();
        foreach (var pane in Panes)
        {
            if (Deck.Settings.ShouldOpen(pane.Account.Options)) opening.Add(pane.Session.OpenAsync());
            else pane.Account.Options.WasOpen = false;
        }
        ArrangeBoard();
        foreach (var account in Deck.Accounts) account.Options.PropertyChanged += QueueSave;
        Deck.Settings.PropertyChanged += QueueSave;
        _clock.Start();
        Sample();
        await Task.WhenAll(opening);
    }

    private async void Sample()
    {
        if (_sampling || _closing) return;
        _sampling = true;
        try
        {
            MixAudio();
            if (!Deck.Settings.ShowMonitor) return;
            var ids = Panes.SelectMany(p => p.Session.ProcessIds()).Distinct().ToArray();
            var sample = await Task.Run(() => _sampler.Sample(ids));
            if (!_closing) Performance.Update(sample, Deck.OpenAccounts.Count());
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Warn(() => Ui.Choose("Alguns indicadores de desempenho estão indisponíveis.",
                "Some performance counters are unavailable."));
        }
        finally { _sampling = false; }
    }

    private async void MixAudio()
    {
        if (_mixing || _closing || !Panes.Any(p => p.Session.Playing)) return;
        _mixing = true;
        try
        {
            var levels = Panes.SelectMany(p => p.Session.ProcessIds().Select(pid => (pid, p.Session)))
                .GroupBy(item => item.pid)
                .Where(g => g.Count() == 1 && g.First().Session.Playing)
                .ToDictionary(g => g.Key, g => g.First().Session.Account.Options.Volume);
            if (levels.Count == 0) return;
            if (!await Task.Run(() => AudioMixer.Apply(levels)))
                Warn(() => Ui.Choose("O Windows não conseguiu ajustar todos os volumes. Ainda é possível silenciar as contas.",
                    "Windows could not apply every audio level. Account mute is still available."));
        }
        finally { _mixing = false; }
    }

    private void QueueSave(object? sender, PropertyChangedEventArgs e)
    {
        if (_closing) return;
        _changed = true;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private async Task SaveSettingsAsync()
    {
        try { await _store.SaveAsync(Deck.Settings); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Warn(() => Ui.Choose("Não foi possível salvar as preferências. Verifique o acesso à pasta de dados do aplicativo.",
                "Preferences could not be saved. Check access to the local app data folder."));
        }
    }

    private void Warn(Func<string> message)
    {
        _warning = message;
        Warning.Text = message();
        Warning.Visibility = Visibility.Visible;
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_canClose) return;
        e.Cancel = true;
        if (_closing) return;
        _closing = true;
        SyncVoteFocus();
        Deck.Settings.Window = _fullscreen.CapturePlacement();
        IsEnabled = false;
        _clock.Stop();
        _audioTimer.Stop();
        _saveTimer.Stop();
        StopHuntUpdates();
        foreach (var pane in Panes) pane.Session.Dispose();
        await _saving;
        if (!_recovered || _changed) await SaveSettingsAsync();
        _canClose = true;
        await Dispatcher.InvokeAsync(Close);
    }

    private void BoardSizeChanged(object sender, SizeChangedEventArgs e)
    {
        bool portrait = Board.ActualHeight > Board.ActualWidth;
        if (_portrait == portrait) return;
        _portrait = portrait;
        ArrangeBoard();
    }

    internal void ArrangeBoard(bool followSelection = false)
    {
        Deck.EnsureSelection();
        var visible = Panes.Where(p => p.Account.IsOpen && (Deck.Layout != LayoutMode.Focus || p.Account.IsSelected)).ToArray();
        EmptyDeck.Visibility = visible.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var (rows, columns, cells) = DeckViewModel.Arrange(Deck.Layout, visible.Length, _portrait);
        Board.ColumnDefinitions.Clear();
        Board.RowDefinitions.Clear();
        for (int i = 0; i < columns; i++) Board.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < rows; i++) Board.RowDefinitions.Add(new RowDefinition());
        foreach (var pane in Panes)
        {
            int index = Array.IndexOf(visible, pane);
            if (index < 0)
            {
                // A new WebView2 needs WPF's measure/arrange pass to create its native
                // child window, even when starting in Focus or clearing a closed slot.
                pane.Visibility = Visibility.Hidden;
                continue;
            }
            Grid.SetRow(pane, cells[index].Row);
            Grid.SetColumn(pane, cells[index].Column);
            Grid.SetColumnSpan(pane, cells[index].Span);
            pane.Visibility = Visibility.Visible;
        }
        SyncHuntFocus(followSelection);
        SyncVoteFocus();
    }

    private void PaneFocused(object sender, RoutedEventArgs e) => SelectPane((AccountPane)sender);

    private bool SelectPane(AccountPane pane)
    {
        if (_closing || !pane.IsVisible || !pane.Account.IsOpen) return false;
        Deck.Select(pane.Account);
        SyncHuntFocus(requested: true);
        return true;
    }

    private void SyncHuntFocus(bool requested)
    {
        if (_closing) return;
        var active = Deck.OpenAccounts.FirstOrDefault(a => a.IsSelected);
        bool changed = _activeAccount != active;
        _activeAccount = active;
        // Rearranging the same panes must preserve a manual choice in the advisor.
        if (_huntWindow == null || (!changed && !requested)) return;
        _huntWindow.Follow(active);
        if (changed) HuntFocusChanged();
    }

    internal async Task ChooseAsync(AccountViewModel account)
    {
        if (_closing || account.State == AccountState.Clearing) return;
        var opening = Panes[account.Slot - 1].Session.OpenAsync();
        Deck.Select(account);
        ArrangeBoard(followSelection: true);
        await opening;
    }

    private async void ChooseAccount(object sender, RoutedEventArgs e) =>
        await ChooseAsync((AccountViewModel)((Button)sender).DataContext);
    private async void OpenFirst(object sender, RoutedEventArgs e) => await ChooseAsync(Deck.Accounts[0]);

    private void LayoutChanged(object sender, RoutedEventArgs e)
    {
        Deck.Layout = Enum.Parse<LayoutMode>((string)((RadioButton)sender).Tag);
        ArrangeBoard(followSelection: Deck.Layout == LayoutMode.Focus);
    }

    private void ShowSettings(SettingsPage page, AccountViewModel? account = null)
    {
        var window = new SettingsWindow(Deck, page, account, async target =>
        {
            var task = Panes[target.Slot - 1].Session.ClearAsync();
            ArrangeBoard();
            await task;
        }) { Owner = this };
        window.ShowDialog();
    }

    private void Settings(object sender, RoutedEventArgs e) => ShowSettings(SettingsPage.General);

    private void OpenLanguageMenu(object sender, RoutedEventArgs e)
    {
        var menu = LanguageButton.ContextMenu;
        menu.PlacementTarget = LanguageButton;
        menu.IsOpen = true;
    }

    private void ChooseLanguage(object sender, RoutedEventArgs e)
    {
        var language = (AppLanguage)((MenuItem)sender).Tag;
        if (language == Deck.Settings.Language) return;
        Ui.SetLanguage(language);
        Deck.Settings.Language = language;
        UpdateMaximizeButton();
        if (_warning != null) Warning.Text = _warning();
        Performance.RefreshLanguage();
        _advisor?.RefreshLanguage();
        _huntWindow?.RefreshLanguage();
    }

    private void Hunt(object sender, RoutedEventArgs e)
    {
        if (_closing) return;
        var account = _activeAccount ?? Deck.Accounts[Deck.Settings.LastActive - 1];
        if (_huntWindow != null)
        {
            _huntWindow.Follow(account, activateLive: true);
            if (_huntWindow.WindowState == WindowState.Minimized) _huntWindow.WindowState = WindowState.Normal;
            _huntWindow.Activate();
            HuntFocusChanged();
            return;
        }
        _advisor ??= new(Deck, _store.Hunts);
        _advisor.Selected = account;
        if (account.IsOpen) _advisor.Slot.Live = true;
        _huntWindow = new HuntWindow(_advisor) { Owner = this };
        _huntWindow.Follow(account);
        _huntWindow.Closed += (_, _) =>
        {
            StopHuntUpdates();
            _huntWindow = null;
        };
        _huntWindow.Show();
        StartHuntUpdates();
    }

    private void MuteAll(object sender, RoutedEventArgs e) => Deck.Settings.MuteAll = !Deck.Settings.MuteAll;
    private void Quit(object sender, RoutedEventArgs e) => Close();
    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void UpdateFramePadding(object? sender, EventArgs e) =>
        Frame.Padding = _fullscreen.MaximizedPadding();

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        _fullscreen.RememberState();
        UpdateFramePadding(sender, e);
        UpdateMaximizeButton();
    }

    private void UpdateMaximizeButton()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaxButton.Content = maximized ? "\uE923" : "\uE922";
        MaxButton.ToolTip = maximized ? Ui.Text.Restore : Ui.Text.Maximize;
    }

    private void DragTitle(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) Maximize(sender, e);
        else if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void OnShortcut(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11 || (_fullscreen.Active && e.Key == Key.Escape))
        {
            e.Handled = true;
            if (!e.IsRepeat) Dispatcher.InvokeAsync(ToggleFullscreen);
        }
    }

    private void Fullscreen(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void ToggleFullscreen()
    {
        _fullscreen.Toggle();
        Toolbar.Visibility = _fullscreen.Active ? Visibility.Collapsed : Visibility.Visible;
        ExitFull.Visibility = _fullscreen.Active ? Visibility.Visible : Visibility.Collapsed;
    }
}
