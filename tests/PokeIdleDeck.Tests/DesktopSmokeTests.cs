using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;
using PokeIdleDeck.Models;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;
using PokeIdleDeck.Views;

namespace PokeIdleDeck.Tests;

public sealed class DesktopSmokeTests
{
    private sealed class LiveFactAttribute : FactAttribute
    {
        public LiveFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("POKEIDLE_LIVE_TEST") != "1")
                Skip = "Opt in to loading the public game page in disposable WebView2 profiles.";
        }
    }

    [LiveFact]
    public async Task FourPublicGamePagesUseSeparatePersistentProfilesAndSurviveLayoutChanges()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    app.Resources = new ResourceDictionary
                    {
                        Source = new Uri("/pokeidle-deck;component/Views/Theme.xaml", UriKind.Relative)
                    };
                    await CheckDesktopAsync();
                    completion.SetResult();
                }
                catch (Exception e) { completion.TrySetException(e); }
                finally { Application.Current?.Shutdown(); }
            });
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(100));
    }

    private static async Task CheckMaximizedWindowAsync(MainWindow window)
    {
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var pane = Assert.Single(window.Panes, p => p.IsVisible);
        var browser = Assert.IsType<WebView2>(pane.BrowserHost.Child);
        var restored = new Point(window.Left, window.Top);
        // Use the primary monitor for the SystemParameters reference measurements.
        var work = SystemParameters.WorkArea;
        window.Left = work.Left + (work.Width - window.Width) / 2;
        window.Top = work.Top + (work.Height - window.Height) / 2;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var normal = window.RestoreBounds;

        void CheckEdges(Rect area, FrameworkElement top)
        {
            window.UpdateLayout();
            var bar = window.Performance;
            Assert.True(top.IsVisible && bar.IsVisible);
            var fromPixels = PresentationSource.FromVisual(window)!.CompositionTarget!.TransformFromDevice;
            var start = fromPixels.Transform(top.PointToScreen(new Point(0, 0)));
            var end = fromPixels.Transform(bar.PointToScreen(new Point(bar.ActualWidth, bar.ActualHeight)));
            var content = new Rect(start, end);
            var description = $"Expected toolbar and performance bar inside {area}, got {content}.";
            Assert.True(area.Contains(content), description);
            Assert.True(area.Width - content.Width <= 4 && area.Height - content.Height <= 4, description);
            Assert.Same(browser, pane.BrowserHost.Child);
            Assert.True(browser.IsVisible && browser.ActualHeight > 0);
            Assert.True(browser.PointToScreen(new Point(0, browser.ActualHeight)).Y <=
                bar.PointToScreen(new Point(0, 0)).Y);
        }

        Click(window.MaxButton);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.Equal(WindowState.Maximized, window.WindowState);
        CheckEdges(work, window.Toolbar);
        CaptureShell(window, "maximized");
        Click(window.Performance.Toggle);
        CheckEdges(work, window.Toolbar);
        CaptureShell(window, "maximized-details");
        Click(window.Performance.Toggle);

        Click(window.EnterFull);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.False(window.Toolbar.IsVisible);
        var screen = new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
        CheckEdges(screen, window.Frame);
        Click(window.ExitFull);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.Equal(WindowState.Maximized, window.WindowState);
        CheckEdges(work, window.Toolbar);

        Click(window.MaxButton);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Assert.Equal(WindowState.Normal, window.WindowState);
        Assert.Equal(normal.Width, window.ActualWidth, 0);
        Assert.Equal(normal.Height, window.ActualHeight, 0);
        Assert.Equal(new Thickness(0), window.Frame.Padding);
        window.Left = restored.X;
        window.Top = restored.Y;
    }

    private static void ChangeLanguage(MainWindow window, AppLanguage language)
    {
        var menu = window.LanguageButton.ContextMenu;
        var option = Assert.Single(menu.Items.OfType<MenuItem>(), item => Equals(item.Tag, language));
        option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        window.UpdateLayout();
        Assert.Equal(language, window.Deck.Settings.Language);
        Assert.True(option.IsChecked);
        Assert.Single(menu.Items.OfType<MenuItem>(), item => item.IsChecked);
        Assert.Equal(language == AppLanguage.Portuguese ? "Caças" : "Hunts", window.HuntLabel.Text);
    }

    private static async Task CheckSavedWindowAsync(string directory)
    {
        var store = new SettingsStore(directory);
        await store.SaveAsync(new Preferences { Startup = StartupMode.Empty });
        var area = SystemParameters.WorkArea;
        var normal = new Rect(area.Left + 33, area.Top + 25, Math.Min(1030, area.Width - 80),
            Math.Min(675, area.Height - 60));

        async Task<MainWindow> Open()
        {
            var shell = new MainWindow(store) { ShowActivated = false, ShowInTaskbar = false };
            shell.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.All(shell.Panes, p => Assert.Null(p.BrowserHost.Child));
            return shell;
        }

        async Task Close(MainWindow shell)
        {
            shell.Close();
            await WaitUntil(() => !shell.IsVisible);
        }

        void AssertNormal(MainWindow shell)
        {
            Assert.Equal(WindowState.Normal, shell.WindowState);
            var actual = shell.RestoreBounds;
            Assert.InRange(Math.Abs(actual.Left - normal.Left), 0, 1);
            Assert.InRange(Math.Abs(actual.Top - normal.Top), 0, 1);
            Assert.InRange(Math.Abs(actual.Width - normal.Width), 0, 1);
            Assert.InRange(Math.Abs(actual.Height - normal.Height), 0, 1);
        }

        var window = await Open();
        try
        {
            Assert.Equal("Caças", window.HuntLabel.Text);
            Assert.Equal("Conta 1", window.Deck.Accounts[0].DisplayName);
            window.Deck.Accounts[1].Options.Name = "Equipe Sul";
            window.Width = window.MinWidth;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            CaptureShell(window, "idioma-pt");
            window.LanguageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var menu = window.LanguageButton.ContextMenu;
            Assert.True(menu.IsOpen);
            Assert.Same(window.LanguageButton, menu.PlacementTarget);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            CaptureShell(menu, "language-menu");
            menu.IsOpen = false;
            var inspect = window.Dispatcher.InvokeAsync(() =>
            {
                var prompt = window.OwnedWindows.OfType<DeckDialog>().Single();
                CaptureShell(prompt, "confirm-pt");
                prompt.Close();
                return (prompt.AcceptButton.Content, prompt.CancelButton.Content, prompt.CancelButton.IsDefault);
            }, DispatcherPriority.ContextIdle);
            Assert.False(DeckDialog.Confirm(window, "Limpar os dados deste perfil?", "Limpar dados locais"));
            var (yes, no, safeDefault) = await inspect;
            Assert.Equal("Sim", yes);
            Assert.Equal("Não", no);
            Assert.True(safeDefault);
            ChangeLanguage(window, AppLanguage.English);
            Assert.Equal("Account 1", window.Deck.Accounts[0].DisplayName);
            Assert.Equal("Equipe Sul", window.Deck.Accounts[1].DisplayName);
            CaptureShell(window, "idioma-en");
            window.Width = normal.Width;
            window.Height = normal.Height;
            window.Left = normal.Left;
            window.Top = normal.Top;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            normal = window.RestoreBounds;
            await Close(window);

            window = await Open();
            AssertNormal(window);
            Assert.Equal(AppLanguage.English, window.Deck.Settings.Language);
            Assert.Equal("Hunts", window.HuntLabel.Text);
            ChangeLanguage(window, AppLanguage.Portuguese);
            window.WindowState = WindowState.Maximized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Close(window);

            window = await Open();
            Assert.Equal(AppLanguage.Portuguese, window.Deck.Settings.Language);
            Assert.Equal(WindowState.Maximized, window.WindowState);
            Assert.True(window.Performance.IsVisible);
            window.MaxButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertNormal(window);
            window.WindowState = WindowState.Maximized;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            window.EnterFull.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Close(window);
            Assert.True(store.Load(out _).Window is { Maximized: true, Fullscreen: true });

            window = await Open();
            Assert.True(window.ExitFull.IsVisible);
            Assert.False(window.Toolbar.IsVisible);
            window.ExitFull.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.Equal(WindowState.Maximized, window.WindowState);
            window.WindowState = WindowState.Minimized;
            await Close(window);

            window = await Open();
            Assert.Equal(WindowState.Maximized, window.WindowState);
            Assert.True(window.Toolbar.IsVisible);
            window.WindowState = WindowState.Normal;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            AssertNormal(window);
        }
        finally { if (window.IsVisible) await Close(window); }
    }

    private static async Task CheckDesktopAsync()
    {
        var temp = Directory.CreateTempSubdirectory("pokeidle-deck-live-");
        var store = new SettingsStore(temp.FullName);
        await store.SaveAsync(new Preferences { Startup = StartupMode.Empty, MuteAll = true, HuntRequested = true });
        var window = new MainWindow(store) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0 };
        try
        {
            await CheckSavedWindowAsync(Path.Combine(temp.FullName, "WindowTest"));
            window.Show();
            await Task.Delay(250);
            CaptureShell(window, "empty");
            var initialWidth = window.Width;
            window.EnterFull.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(Visibility.Visible, window.ExitFull.Visibility);
            Assert.Equal(ResizeMode.NoResize, window.ResizeMode);
            window.ExitFull.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(Visibility.Visible, window.Toolbar.Visibility);
            Assert.Equal(ResizeMode.CanResize, window.ResizeMode);
            Assert.Equal(initialWidth, window.Width, 0);
            await window.Panes[3].Session.ClearAsync().WaitAsync(TimeSpan.FromSeconds(12));
            Assert.Equal(AccountState.Closed, window.Panes[3].Account.State);
            var dialog = new SettingsWindow(window.Deck, SettingsPage.Accounts, window.Deck.Accounts[1],
                _ => Task.CompletedTask) { ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000 };
            dialog.Show();
            await Task.Delay(100);
            Assert.Same(window.Deck.Accounts[1], dialog.Slots.SelectedItem);
            CaptureShell(dialog, "settings");
            dialog.HuntTab.IsChecked = true;
            dialog.UpdateLayout();
            CaptureShell(dialog, "hunt");
            dialog.GeneralTab.IsChecked = true;
            dialog.UpdateLayout();
            Assert.Equal(StartupMode.Empty, dialog.Startups.SelectedItem);
            CaptureShell(dialog, "general");
            dialog.Layouts.SelectedItem = LayoutMode.Focus;
            dialog.Startups.SelectedItem = StartupMode.Restore;
            Assert.Equal(LayoutMode.Focus, window.Deck.Settings.DefaultLayout);
            Assert.Equal(StartupMode.Restore, window.Deck.Settings.Startup);
            dialog.Close();

            CheckHuntAdvisor(window, store);
            var preview = await CheckVisibleHuntsAsync(temp);
            await Task.WhenAll(window.Deck.Accounts.Select(window.ChooseAsync));
            await WaitUntil(() => window.Deck.Accounts.All(a => a.State is AccountState.Ready or AccountState.Failed));
            var controls = new List<WebView2>();
            var pids = new HashSet<int>();
            foreach (var pane in window.Panes)
            {
                Assert.True(pane.Account.State == AccountState.Ready, $"{pane.Account.State} {pane.Account.Notice}");
                var web = Assert.IsType<WebView2>(pane.BrowserHost.Child);
                controls.Add(web);
                var core = web.CoreWebView2;
                Assert.True(NavigationPolicy.Allows(core.Source));
                Assert.Equal(store.ProfileDirectory(pane.Account.Slot), core.Environment.UserDataFolder, ignoreCase: true);
                Assert.False(core.Settings.AreHostObjectsAllowed);
                Assert.False(core.Settings.IsWebMessageEnabled);
                Assert.False(core.Profile.IsPasswordAutosaveEnabled);
                Assert.False(core.Profile.IsGeneralAutofillEnabled);
                Assert.True(core.IsMuted);
                // Evergreen may list its built-in PDF and clipboard components even with
                // browser extension support turned off. No third-party add-ons are expected.
                var extensions = await core.Profile.GetBrowserExtensionsAsync();
                Assert.All(extensions, extension => Assert.Contains(extension.Id, new[]
                {
                    "dgiklkfkllikcanfonkcabmbdfmgleag", "mhjfbmdgcfjbbpaeojofohoefgiehjai"
                }));
                var ids = pane.Session.ProcessIds();
                Assert.Contains((int)core.BrowserProcessId, ids);
                Assert.False(pids.Overlaps(ids));
                pids.UnionWith(ids);
            }
            CheckFollowFocus(window, controls, preview);
            var sampler = new PerformanceSampler();
            var sample = await Task.Run(() => sampler.Sample(pids));
            Assert.True(sample.ProcessCount >= 5);
            window.Deck.Settings.MuteAll = false;
            window.Deck.Accounts[0].Options.Muted = true;
            window.Deck.Accounts[1].Options.Zoom = 85;
            Assert.True(controls[0].CoreWebView2.IsMuted);
            Assert.False(controls[1].CoreWebView2.IsMuted);
            Assert.Equal(0.85, controls[1].ZoomFactor, 2);
            Assert.Equal(1, controls[0].ZoomFactor, 2);
            window.Performance.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(1200);
            CaptureShell(window, "grid");
            window.ColumnMode.IsChecked = true;
            window.Width = 860;
            await Task.Delay(150);
            CaptureShell(window, "columns");
            window.FocusMode.IsChecked = true;
            await window.ChooseAsync(window.Deck.Accounts[2]);
            Assert.Same(window.Panes[2], Assert.Single(window.Panes, p => p.IsVisible));
            await CheckVoteBadgeAsync(window);
            window.GridMode.IsChecked = true;
            foreach (var pane in window.Panes)
                Assert.Same(controls[pane.Account.Slot - 1], pane.BrowserHost.Child);

            var first = window.Panes[0];
            var reload = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            controls[0].CoreWebView2.NavigationCompleted += (_, _) => reload.TrySetResult();
            await first.Session.ReloadAsync();
            await reload.Task.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(AccountState.Ready, first.Account.State);
            Assert.Same(controls[0], first.BrowserHost.Child);
            window.FocusMode.IsChecked = true;
            Assert.False(first.IsVisible);
            await first.Session.ClearAsync();
            Assert.Equal(AccountState.Closed, first.Account.State);
            Assert.Null(first.BrowserHost.Child);
            Assert.Equal(3, window.Deck.OpenAccounts.Count());
            await window.ChooseAsync(first.Account);
            await WaitUntil(() => first.Account.State is AccountState.Ready or AccountState.Failed);
            Assert.Equal(AccountState.Ready, first.Account.State);
            Assert.NotSame(controls[0], first.BrowserHost.Child);
            Assert.Same(controls[1], window.Panes[1].BrowserHost.Child);
            first.Session.Close();
            Assert.Null(first.BrowserHost.Child);
            window.Close();
            await WaitUntil(() => !window.IsVisible);
            var saved = store.Load(out bool recovered);
            Assert.False(recovered);
            Assert.Equal(3, saved.Accounts.Count(saved.ShouldOpen));
            Assert.Equal(85, saved.Accounts[1].Zoom);

            // Recreate the shell with the same local preferences. Only one pane is visible,
            // but all three remaining sessions must initialize on their original paths.
            window = new MainWindow(store) { ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0 };
            window.Show();
            await WaitUntil(() => window.Deck.Accounts.Count(a => a.State is AccountState.Ready or AccountState.Failed) == 3,
                () => string.Join(" / ", window.Deck.Accounts.Select(a => $"{a.State} {a.Notice}")));
            Assert.All(window.Deck.Accounts.Skip(1), a => Assert.True(a.State == AccountState.Ready, a.Notice));
            Assert.True(window.FocusMode.IsChecked);
            await CheckMaximizedWindowAsync(window);
            Assert.Single(window.Panes, p => p.IsVisible);
            Assert.Equal(AccountState.Closed, window.Panes[0].Account.State);
            foreach (var pane in window.Panes.Skip(1))
            {
                var web = Assert.IsType<WebView2>(pane.BrowserHost.Child);
                Assert.Equal(store.ProfileDirectory(pane.Account.Slot), web.CoreWebView2.Environment.UserDataFolder, ignoreCase: true);
            }
            var interrupted = window.Panes[0].Session.OpenAsync();
            window.Panes[0].Session.Close();
            await interrupted;
            Assert.Null(window.Panes[0].BrowserHost.Child);
        }
        finally
        {
            if (window.IsVisible) window.Close();
            await WaitUntil(() => !window.IsVisible);
            for (int i = 0; i < 40; i++)
            {
                try { temp.Delete(recursive: true); break; }
                catch (IOException) when (i < 39) { await Task.Delay(250); }
                catch (UnauthorizedAccessException) when (i < 39) { await Task.Delay(250); }
            }
        }
    }

    private static async Task CheckVoteBadgeAsync(MainWindow window)
    {
        var a = window.Panes[0];
        var b = window.Panes[1];
        var now = DateTimeOffset.UtcNow;
        a.Account.Vote.Observe(new VoteReading(5660), now);
        b.Account.Vote.Observe(new VoteReading(0), now);
        window.Deck.Settings.ShowMonitor = false;
        await window.ChooseAsync(a.Account);
        window.UpdateLayout();
        Assert.True(a.VoteBadge.IsVisible);
        Assert.Equal("1h 34m", a.VoteLabel.Text);
        Assert.True(a.VoteBadge.ActualWidth > a.VoteLabel.ActualWidth);
        CaptureShell(window, "vote-focus");
        await window.ChooseAsync(b.Account);
        window.UpdateLayout();
        Assert.Empty(a.VoteLabel.Text);
        Assert.Equal("Disponível", b.VoteLabel.Text);
        ChangeLanguage(window, AppLanguage.English);
        Assert.Equal("Available", b.VoteLabel.Text);
        Assert.Equal("Next daily vote", b.VoteBadge.ToolTip);
        ChangeLanguage(window, AppLanguage.Portuguese);
        window.EnterFull.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.UpdateLayout();
        Assert.True(b.VoteBadge.IsVisible);
        window.ExitFull.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.GridMode.IsChecked = true;
        window.UpdateLayout();
        Assert.All(window.Panes, pane => Assert.False(pane.VoteBadge.IsVisible));
        window.ColumnMode.IsChecked = true;
        window.UpdateLayout();
        Assert.All(window.Panes, pane => Assert.False(pane.VoteBadge.IsVisible));
        window.Deck.Settings.ShowMonitor = true;
        window.FocusMode.IsChecked = true;
        await window.ChooseAsync(window.Deck.Accounts[2]);
    }

    private static async Task<IReadOnlyList<VisibleHunt>> CheckVisibleHuntsAsync(DirectoryInfo temp)
    {
        // This independent WebView2 loads only a synthetic, non-interactive map.
        using var browser = new WebView2
        {
            CreationProperties = new CoreWebView2CreationProperties
            {
                UserDataFolder = Path.Combine(temp.FullName, "SyntheticMap")
            }
        };
        var host = new Window { Content = browser, ShowInTaskbar = false, ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0, Width = 900, Height = 700 };
        try
        {
            host.Show();
            await browser.EnsureCoreWebView2Async();
            var core = browser.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            async Task<IReadOnlyList<VisibleHunt>> ReadFixture(string html)
            {
                var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                void Completed(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
                    => ready.TrySetResult();
                core.NavigationCompleted += Completed;
                try
                {
                    core.NavigateToString("<!doctype html><meta charset='utf-8'>" + html);
                    await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
                    Assert.Empty(VisibleHunts.Parse(await core.ExecuteScriptAsync(VisibleHunts.Script)));
                    return VisibleHunts.Parse(await core.ExecuteScriptAsync(VisibleHunts.PanelReader));
                }
                finally { core.NavigationCompleted -= Completed; }
            }

            await ReadFixture(GameHuntFixture.Html);
            await GameHuntFixture.CheckAsync(core);
            await ReadFixture(GameVoteFixture.Html);
            await GameVoteFixture.CheckAsync(core);

            async Task<string> ReadVote(string body)
            {
                await ReadFixture(body);
                Assert.Equal("about:blank", core.Source);
                Assert.Equal("null", await core.ExecuteScriptAsync(VoteReader.Script));
                return await core.ExecuteScriptAsync(VoteReader.Script.Replace(
                    GameModuleReader.PageCheck, "location.href === 'about:blank'"));
            }
            const string opening = "<div class='vt-modal' id='vt-corpo'><div class='vt-estado esperando'>";
            Assert.Equal("5640", await ReadVote(opening + "Next vote in 1h 34m</div></div>"));
            Assert.Equal("93", await ReadVote(opening + "Próximo voto em 1m 33s</div></div>"));
            Assert.Equal("7", await ReadVote(opening + "Próximo voto em 7s</div></div>"));
            Assert.Equal("null", await ReadVote(opening + "Next vote in 1h 90m</div></div>"));
            Assert.Equal("null", await ReadVote("<div class='vt-estado esperando'>Next vote in 3h 10m</div>"));
            Assert.Equal("null", await ReadVote("<section hidden>" + opening + "Next vote in 3h 10m</div></div></section>"));
            Assert.Equal("0", await ReadVote("<button id='btn-votar' class='tem-voto'>Vote</button>"));
            Assert.Equal("\"closed\"", await ReadVote("<button id='btn-votar'>Vote</button>"));

            const string panel = """
                <section><header>Hunt Analyser</header>
                  <div><strong>Bellsprout</strong><small> Nv 1</small><span> GRASS </span></div>
                  <div><span>XP treinador / hora</span><b>15.999</b></div>
                  <div><span>XP pokemon / hora</span><b>13.583</b></div>
                  <div><span>Ouro / hora</span><b>41.162</b></div>
                </section>
                """;
            Assert.Empty(await ReadFixture("<div class='map-modal' hidden>" + panel + "</div>"));
            Assert.Empty(await ReadFixture("<div class='chat'><div class='map-modal'>" + panel + "</div></div>"));
            Assert.Empty(await ReadFixture("<article>" + panel + "</article>"));
            var mapOnly = await ReadFixture("<div id='worldMap'><button class='active'>Kanto</button>" + panel + "</div>");
            Assert.Equal(new VisibleHunt("Bellsprout", "Kanto", 1, 13583, 41162), Assert.Single(mapOnly));
            var listOnly = await ReadFixture("""
                <div class="modal-body"><input placeholder="buscar área...">
                  <button class="active"><span>Sinnoh</span> Nv 1.000</button>
                  <section><header><span>Pokémon</span><span>Nível</span><span>Tipo</span></header>
                    <div><strong>Wormadam Trash</strong><span>Nv 2.000</span><span>BUG</span></div>
                  </section>
                </div>
                """);
            Assert.Equal(new VisibleHunt("Wormadam Trash", "Sinnoh", 2000, null, null), Assert.Single(listOnly));
            var rows = await ReadFixture("""
                <div role="dialog">
                    <h1>MAPA</h1>
                    <nav><span>TIPO</span> todos os tipos <span>POKEDEX</span> Todos <span>NÍVEL</span> Todos</nav>
                    <input placeholder="buscar área..." value="Never a hunt">
                    <div><section><span>POKÉMON</span><span>NÍVEL</span><span>TIPO</span></section>
                       <div><b>Bellsprout</b><span>Nv 1</span><i>GRASS</i></div>
                       <div><b>Caterpie</b><span>Nv 1</span><i>BUG</i></div>
                       <div><b>Geodude</b><span>Nv 1</span><i>ROCK</i></div>
                       <div><b>Magikarp</b><span>Nv 1</span><i>WATER</i></div>
                       <div><b>Oddish</b><span>Nv 1</span><i>GRASS</i></div>
                       <div><b>Paras</b><span>Nv 1</span><i>BUG</i></div>
                       <div><b>Pidgey</b><span>Nv 1</span><i>NORMAL</i></div>
                       <div hidden><b>Hidden</b><span>Nv 1</span></div>
                       <div class="chat"><b>Ignored</b><span>Nv 1</span></div>
                       <div style="overflow:auto;height:15px"><div style="height:500px"></div><div><b>Offscreen</b><span>Nv 1</span></div></div>
                    </div>
                    <footer>146 de 146 áreas em Kanto · passe o mouse numa área para ver a ficha</footer>
                """ + panel + "</div>");
            Assert.Equal(8, rows.Count);
            Assert.All(rows, row => Assert.Equal("Kanto", row.Map));
            Assert.Equal(mapOnly[0], rows[^1]);
            return rows;
        }
        finally { host.Close(); }
    }

    private static void CheckFollowFocus(MainWindow window, List<WebView2> controls, IReadOnlyList<VisibleHunt> rows)
    {
        window.HuntButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var advisor = Assert.Single(window.OwnedWindows.OfType<HuntWindow>());
        var model = Assert.IsType<HuntAdvisorViewModel>(advisor.DataContext);
        Assert.True(advisor.LiveTab.IsChecked);
        Assert.Null(advisor.FindName("Slots"));
        Assert.Equal(model.Selected.DisplayName, advisor.AccountName.Text);
        Assert.False(advisor.OpenEntry.IsVisible);
        model.Slot.LiveComparison.UpdateLive(rows);
        Assert.Equal("Bellsprout", advisor.Recommendation.Text);
        advisor.UpdateLayout();
        Assert.InRange(advisor.ActualWidth, 510, 545);
        CaptureShell(advisor, "advisor-live");
        var slot = model.Selected;
        var other = window.Deck.Accounts.First(account => account != slot);
        var layout = window.Deck.Layout;
        controls[other.Slot - 1].RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent) { Handled = true });
        Assert.Same(other, model.Selected);
        Assert.Equal(other.DisplayName, advisor.AccountName.Text);
        Assert.True(other.IsSelected);
        Assert.True(model.Slot.Live);
        Assert.Equal(layout, window.Deck.Layout);
        Assert.Empty(model.Slot.LiveComparison.Rows);
        controls[slot.Slot - 1].RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent) { Handled = true });
        Assert.Same(slot, model.Selected);
        Assert.Equal(slot.DisplayName, advisor.AccountName.Text);
        Assert.Equal("Bellsprout", advisor.Recommendation.Text);
        advisor.EstimateTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(model.Slot.Live);
        advisor.OpenEntry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        advisor.HuntName.Text = "Draft";
        controls[other.Slot - 1].RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent) { Handled = true });
        Assert.Same(slot, model.Selected);
        advisor.XPBox.Text = "12";
        advisor.CoinsBox.Text = "1";
        advisor.AddButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Same(other, model.Selected);
        Assert.DoesNotContain(model.Slot.Selected.Estimates.Samples, row => row.Hunt == "Draft");
        controls[slot.Slot - 1].RaiseEvent(new RoutedEventArgs(UIElement.GotFocusEvent) { Handled = true });
        Assert.Equal("Draft", Assert.Single(model.Slot.Selected.Estimates.Samples).Hunt);
        window.HuntButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(advisor.LiveTab.IsChecked);
        Assert.Same(slot, model.Selected);
        var maps = new[] { "Kanto", "Outland", "Johto", "Hoenn", "Sinnoh" };
        var names = new[] { "Wormadam", "Abomasnow", "Kricketune", "Grotle", "Mothim", "Yanmega", "Cherrim",
            "Gengar", "Squirtle", "Oddish", "Paras", "Geodude", "Caterpie", "Bellsprout", "Pidgey", "Venusaur" };
        var targets = Enumerable.Range(0, 1049).Select(i => new VisibleHunt(
            i < names.Length ? names[i] : $"Test area {i}", i < 7 ? "Sinnoh" : maps[i % 5],
            i < 7 ? 2000 : 100, 1_200_000_000m / (i + 1), 2_800_000m / (i + 1),
            696 - i % 500, i % 90 + 3, .02m, i < 511)).ToArray();
        model.Slot.LiveComparison.ReplaceLive(new("Charizard", 2466, 2466, targets.Length, targets));
        model.Slot.SetLiveStatus(MainWindow.HuntRiskNote);
        advisor.UpdateLayout();
        Assert.Equal("Charizard", advisor.ActivePokemon.Text);
        Assert.Equal("Wormadam", advisor.Recommendation.Text);
        Assert.True(advisor.UnlockedToggle.IsChecked);
        Assert.Equal(511, advisor.RankingRows.Items.Count);
        Assert.NotNull(advisor.RankingRows.ItemContainerGenerator.ContainerFromIndex(0));
        Assert.Null(advisor.RankingRows.ItemContainerGenerator.ContainerFromIndex(500));
        CaptureShell(advisor, "advisor-automatic");
        Assert.Equal("1,2 bi", model.Slot.LiveComparison.Rows[0].XP);
        ChangeLanguage(window, AppLanguage.English);
        Assert.Equal("From game", advisor.LiveTab.Content);
        Assert.Equal("1.2B", model.Slot.LiveComparison.Rows[0].XP);
        Assert.Equal("All maps", model.Slot.LiveComparison.Maps[0].Label);
        Assert.StartsWith("Risk", model.Slot.LiveStatus);
        Assert.Equal("Ready", slot.StateLabel);
        Assert.Same(controls[slot.Slot - 1], window.Panes[slot.Slot - 1].BrowserHost.Child);
        CaptureShell(advisor, "advisor-automatic-en");
        ChangeLanguage(window, AppLanguage.Portuguese);
        Assert.Equal("Do jogo", advisor.LiveTab.Content);
        Assert.Equal("Todos os mapas", model.Slot.LiveComparison.Maps[0].Label);
        Assert.StartsWith("O risco", model.Slot.LiveStatus);
        Assert.Equal("Pronto", slot.StateLabel);
        Assert.Equal("Wormadam", advisor.Recommendation.Text);
        Assert.Equal(511, advisor.RankingRows.Items.Count);
        advisor.UnlockedToggle.IsChecked = false;
        Assert.Equal(1049, advisor.RankingRows.Items.Count);
        advisor.Close();
        Assert.Empty(model.Slot.LiveComparison.Rows);
    }

    private static void CheckHuntAdvisor(MainWindow window, SettingsStore store)
    {
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        static void Select(RadioButton tab) => tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click(window.HuntButton);
        var advisor = Assert.Single(window.OwnedWindows.OfType<HuntWindow>());
        var model = Assert.IsType<HuntAdvisorViewModel>(advisor.DataContext);
        advisor.UpdateLayout();
        CaptureShell(advisor, "advisor-empty");
        Assert.True(advisor.EstimateTab.IsChecked);
        Click(advisor.RenameSetup);
        advisor.SetupName.Text = "Charizard  ·  Solo";
        Click(advisor.ConfirmName);
        Click(advisor.OpenEntry);
        advisor.HuntName.Text = "Wormadam";
        advisor.MapBox.Text = "Sinnoh";
        advisor.XPBox.Text = "1.2B";
        advisor.CoinsBox.Text = "2.8M";
        advisor.KillsBox.Text = "696";
        advisor.RiskBox.Text = "3%";
        advisor.ShiniesBox.Text = "1/4000";
        ChangeLanguage(window, AppLanguage.English);
        Assert.Equal("Estimates", advisor.EstimateTab.Content);
        Assert.Equal("Wormadam", advisor.HuntName.Text);
        Assert.Equal("Charizard  ·  Solo", model.Slot.Selected.Name);
        ChangeLanguage(window, AppLanguage.Portuguese);
        Assert.Equal("Estimativas", advisor.EstimateTab.Content);
        Assert.Equal("1/4000", advisor.ShiniesBox.Text);
        CaptureShell(advisor, "advisor-form");
        Click(advisor.AddButton);
        Assert.False(advisor.EntryOverlay.IsVisible);
        Assert.Single(model.Slot.Selected.Estimates.Samples);
        Click(advisor.OpenEntry);
        advisor.BatchToggle.IsChecked = true;
        advisor.PasteBox.Text = """
            Wormadam Trash;Sinnoh;1.1B;2.5M;639;5;0.16
            Abomasnow;Sinnoh;1B;4.4M;615;20;0.15
            Kricketune;Sinnoh;960.6M;2.7M;542;3;0.135
            Grotle;Sinnoh;852.6M;2.1M;568;3;0.142
            Mothim;Sinnoh;851.5M;2.6M;864;8;1/4000
            Yanmega;Sinnoh;844.1M;2.3M;682;13;0.17
            Cherrim;Sinnoh;839.7M;2.1M;705;7;0.176
            Gengar;Kanto;36.6M;600K;380;5;0.095
            Gengar;Outland;81.2M;1.1M;430;15;0.108
            Espeon;Johto;338.6M;1.6M;510;6;0.128
            Absol;Hoenn;644.9M;1.8M;575;7;0.144
            """;
        Click(advisor.AddButton);
        advisor.BatchToggle.IsChecked = false;
        Assert.Equal("Wormadam", advisor.Recommendation.Text);
        Assert.Equal(6, advisor.MapOptions.Items.Count);
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "HuntPortraits.zip")))
            Assert.IsAssignableFrom<BitmapSource>(advisor.LeadPortrait.Source);
        CaptureShell(advisor, "advisor");
        Select(advisor.CoinsGoal);
        Assert.Equal("Abomasnow", advisor.Recommendation.Text);
        Select(advisor.BalanceGoal);
        Assert.Equal("Abomasnow", advisor.Recommendation.Text);
        Select(advisor.ShinyGoal);
        Assert.Equal("Mothim", advisor.Recommendation.Text);
        advisor.UpdateLayout();
        var map = advisor.MapOptions.ItemContainerGenerator.ContainerFromIndex(1);
        Click(Assert.IsType<Button>(VisualTreeHelper.GetChild(map, 0)));
        Assert.Equal("Sinnoh", model.Slot.Selected.Comparison.SelectedMap);
        Assert.Equal(8, model.Slot.Selected.Comparison.Rows.Count);
        ChangeLanguage(window, AppLanguage.English);
        Assert.Equal("Sinnoh", model.Slot.Selected.Comparison.SelectedMap);
        Assert.Equal("Mothim", advisor.Recommendation.Text);
        ChangeLanguage(window, AppLanguage.Portuguese);
        Assert.True(advisor.ShinyGoal.IsChecked);
        CaptureShell(advisor, "advisor-shiny");
        Select(advisor.RunTab);
        Assert.False(advisor.BatchToggle.IsChecked);
        Assert.Empty(model.Slot.Selected.Comparison.Ranking);
        Click(advisor.OpenEntry);
        advisor.BatchToggle.IsChecked = true;
        advisor.PasteBox.Text = "Gengar;Kanto;20;15000;440;30;18;0;1\nGrotle;Sinnoh;15;8800;410;21;4;0;0\nAbsol;Hoenn;30;19000;590;70;6;1;0";
        Click(advisor.AddButton);
        advisor.BatchToggle.IsChecked = false;
        Assert.Equal("Gengar", advisor.Recommendation.Text);
        advisor.NoDeaths.IsChecked = true;
        Assert.Equal("Absol", advisor.Recommendation.Text);
        advisor.Width = advisor.MinWidth;
        CaptureShell(advisor, "advisor-runs");
        Click(advisor.EntryButton);
        Assert.Equal(3, model.Slot.Selected.Runs.Rows.Count);
        CaptureShell(advisor, "advisor-entries");
        Click(advisor.NewSetup);
        advisor.SetupName.Text = "Second setup";
        Click(advisor.ConfirmName);
        Assert.Equal(1, advisor.Setups.SelectedIndex);
        Assert.Empty(model.Slot.Selected.Comparison.Ranking);
        advisor.Setups.SelectedIndex = 0;
        Assert.Equal("Absol", advisor.Recommendation.Text);
        Assert.Null(store.Hunts.Load(1));
        Click(advisor.SaveButton);
        Assert.Equal(2, store.Hunts.Load(1)!.Length);
        Assert.Null(advisor.FindName("Slots"));
        Assert.Equal(model.Selected.DisplayName, advisor.AccountName.Text);
        Assert.Equal("Absol", advisor.Recommendation.Text);
        Assert.Equal(1, window.Deck.Settings.LastActive);
        Assert.All(window.Panes, p => Assert.Null(p.BrowserHost.Child));
        Click(window.HuntButton);
        Assert.Same(advisor, Assert.Single(window.OwnedWindows.OfType<HuntWindow>()));
        advisor.Close();
        Click(window.HuntButton);
        advisor = Assert.Single(window.OwnedWindows.OfType<HuntWindow>());
        Assert.Equal("Absol", advisor.Recommendation.Text);
        advisor.Close();
    }

    private static async Task WaitUntil(Func<bool> ready, Func<string>? details = null)
    {
        var started = Stopwatch.StartNew();
        while (!ready())
        {
            if (started.Elapsed.TotalSeconds > 30) throw new TimeoutException(details?.Invoke() ?? "Window or game did not settle.");
            await Task.Delay(100);
        }
    }

    // Optional test-only rendering of WPF chrome. Native browser surfaces are not included.
    private static void CaptureShell(FrameworkElement window, string name)
    {
        if (Environment.GetEnvironmentVariable("POKEIDLE_RENDER_TEST") != "1") return;
        window.UpdateLayout();
        var image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(window);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(AppContext.BaseDirectory, $"{name}.png"));
        png.Save(file);
    }
}
