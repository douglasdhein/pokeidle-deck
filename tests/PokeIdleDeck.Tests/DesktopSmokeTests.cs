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

    private static async Task CheckDesktopAsync()
    {
        var temp = Directory.CreateTempSubdirectory("pokeidle-deck-live-");
        var store = new SettingsStore(temp.FullName);
        await store.SaveAsync(new Preferences { Startup = StartupMode.Empty, MuteAll = true, HuntRequested = true });
        var window = new MainWindow(store) { ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0 };
        try
        {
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
    private static void CaptureShell(Window window, string name)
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
