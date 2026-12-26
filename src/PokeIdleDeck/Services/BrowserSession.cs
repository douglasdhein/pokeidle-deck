using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Services;

// Owns exactly one control. Keep it attached to the same visual parent across layout changes.
internal sealed class BrowserSession : IDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(45);
    private readonly Border _host;
    private readonly string _directory;
    private WebView2? _view;
    private CoreWebView2? _core;
    private CoreWebView2Environment? _environment;
    private bool _disposed;
    private ulong? _navigation;
    public AccountViewModel Account { get; }
    public bool Playing { get; private set; }
    public event Action? AudioChanged;

    public BrowserSession(Border host, string directory, AccountViewModel account)
    {
        _host = host;
        _directory = directory;
        Account = account;
        account.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(Account.Silent) or nameof(Account.Zoom)) ApplyPreferences();
        };
        account.Options.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Account.Options.Volume)) AudioChanged?.Invoke();
        };
    }

    public Task OpenAsync()
    {
        if (_disposed || Account.State != AccountState.Closed) return Task.CompletedTask;
        Account.Options.WasOpen = true;
        return StartAsync(false);
    }

    public void Close()
    {
        if (Account.State == AccountState.Clearing) return;
        Release();
        Account.State = AccountState.Closed;
        Account.Options.WasOpen = false;
        Account.Notice = "";
    }

    public async Task ClearAsync()
    {
        if (_disposed || Account.State == AccountState.Clearing) return;
        Close();
        // Start on a blank document, so the game cannot recreate storage while it is being cleared.
        await StartAsync(true);
    }

    private async Task StartAsync(bool clear)
    {
        Account.State = clear ? AccountState.Clearing : AccountState.Starting;
        Account.Notice = "";
        var view = new WebView2
        {
            DefaultBackgroundColor = System.Drawing.Color.FromArgb(12, 15, 21),
            AllowExternalDrop = false
        };
        _view = view;
        _host.Child = view;
        try
        {
            var options = new CoreWebView2EnvironmentOptions
            {
                AreBrowserExtensionsEnabled = false,
                ExclusiveUserDataFolderAccess = true,
                AllowSingleSignOnUsingOSPrimaryAccount = false,
                ReleaseChannels = CoreWebView2ReleaseChannels.Stable
            };
            var environment = await CoreWebView2Environment.CreateAsync(null, _directory, options)
                .WaitAsync(StartupTimeout);
            // Closing or reopening during initialization invalidates the previous operation.
            if (view != _view) return;
            if (!Path.GetFullPath(environment.UserDataFolder).TrimEnd(Path.DirectorySeparatorChar)
                    .Equals(_directory, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Profile overridden.");

            _environment = environment;
            await view.EnsureCoreWebView2Async(environment).WaitAsync(StartupTimeout);
            if (view != _view) return;
            var core = _core = view.CoreWebView2;
            Configure(core);
            if (clear)
            {
                await core.Profile.ClearBrowsingDataAsync().WaitAsync(TimeSpan.FromMinutes(2));
                return;
            }
            ApplyPreferences();
            if (view == _view) core.Navigate(NavigationPolicy.GameUrl);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (view != _view) return;
            if (clear) throw;
            Release();
            Account.State = AccountState.Failed;
            Account.Notice = error is WebView2RuntimeNotFoundException
                ? "Install Microsoft Edge WebView2 Evergreen, then retry."
                : $"Could not open this profile (0x{error.HResult:X8}). Check WebView2 and local folder access, then retry.";
        }
        finally
        {
            if (clear && view == _view)
            {
                Release();
                Account.State = AccountState.Closed;
            }
        }
    }

    private void Configure(CoreWebView2 core)
    {
        var settings = core.Settings;
        settings.AreHostObjectsAllowed = false;
        settings.IsWebMessageEnabled = false;
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.IsBuiltInErrorPageEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsPinchZoomEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        core.Profile.IsGeneralAutofillEnabled = false;
        core.Profile.IsPasswordAutosaveEnabled = false;
        core.NavigationStarting += OnNavigationStarting;
        core.NavigationCompleted += OnNavigationCompleted;
        core.FrameNavigationStarting += (_, e) => e.Cancel = !NavigationPolicy.Allows(e.Uri, frame: true);
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (core == _core) Account.Notice = "Pop-up blocked. Use the game's direct sign-in form.";
        };
        core.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        core.DownloadStarting += (_, e) => { e.Cancel = true; e.Handled = true; };
        core.PermissionRequested += (_, e) =>
        {
            e.State = CoreWebView2PermissionState.Deny;
            e.SavesInProfile = false;
            e.Handled = true;
        };
        core.BasicAuthenticationRequested += (_, e) => e.Cancel = true;
        core.ServerCertificateErrorDetected += (_, e) => e.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
        core.IsDocumentPlayingAudioChanged += (_, _) =>
        {
            if (core != _core) return;
            Playing = core.IsDocumentPlayingAudio;
            if (Playing) AudioChanged?.Invoke();
        };
        core.ProcessFailed += (_, e) =>
        {
            if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
                or CoreWebView2ProcessFailedKind.RenderProcessExited)
                _host.Dispatcher.InvokeAsync(() => Fail(core));
        };
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (sender != _core || !NavigationPolicy.Allows(e.Uri))
        {
            e.Cancel = true;
            if (sender == _core) Account.Notice = "External navigation blocked. Use direct sign-in at pokeidle.io.";
            return;
        }
        _navigation = e.NavigationId;
        Account.Notice = "";
        Account.State = AccountState.Loading;
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (sender != _core || e.NavigationId != _navigation) return;
        Account.State = e.IsSuccess && e.HttpStatusCode < 400 ? AccountState.Ready : AccountState.Failed;
        if (Account.State == AccountState.Failed)
            Account.Notice = e.HttpStatusCode >= 400
                ? $"Game unavailable (HTTP {e.HttpStatusCode}). Try reloading later."
                : $"Page unavailable ({e.WebErrorStatus}). Check your connection and reload.";
        else ApplyPreferences();
    }

    public async Task ReloadAsync()
    {
        if (!Account.IsOpen || Account.State == AccountState.Starting) return;
        if (_core is null)
        {
            await StartAsync(false);
            return;
        }
        try
        {
            if (Account.State == AccountState.Failed) _core.Navigate(NavigationPolicy.GameUrl);
            else _core.Reload();
        }
        catch (Exception e) when (IsBrowserError(e)) { Fail(_core); }
    }

    internal async Task<HuntSnapshot?> ReadHuntSnapshotAsync(Func<bool> focused, Action<string> onUnavailable)
    {
        var core = _core;
        var navigation = _navigation;
        if (core == null) return null;
        bool Current() => !_disposed && core == _core && navigation == _navigation && focused()
            && Account.IsSelected && Account.State == AccountState.Ready && _view?.IsVisible == true
            && VisibleHunts.IsGame(core.Source);

        try
        {
            var result = await HuntReader.ReadAsync(core.CallDevToolsProtocolMethodAsync, Current, onUnavailable);
            return Current() ? result : null;
        }
        catch (Exception ex) when (IsBrowserError(ex) || ex is OperationCanceledException) { return null; }
    }

    internal async Task<IReadOnlyList<VisibleHunt>?> ReadVisibleHuntsAsync()
    {
        var core = _core;
        var navigation = _navigation;
        if (core == null || _view?.IsVisible != true || Account.State != AccountState.Ready ||
            !Account.IsSelected || _disposed) return null;
        try
        {
            if (!VisibleHunts.IsGame(core.Source)) return null;
            var json = await core.ExecuteScriptAsync(VisibleHunts.Script);
            if (core != _core || navigation != _navigation || Account.State != AccountState.Ready ||
                !Account.IsSelected || _view?.IsVisible != true || !VisibleHunts.IsGame(core.Source)) return null;
            return VisibleHunts.Parse(json);
        }
        catch (Exception ex) when (IsBrowserError(ex) || ex is OperationCanceledException) { return null; }
    }

    private void ApplyPreferences()
    {
        if (_core == null || _view == null) return;
        try
        {
            _core.IsMuted = Account.Silent;
            _view.ZoomFactor = Account.Zoom / 100d;
        }
        catch (Exception e) when (IsBrowserError(e)) { Fail(_core); }
    }

    public int[] ProcessIds()
    {
        if (_environment == null || _core == null) return [];
        try { return _environment.GetProcessInfos().Select(p => p.ProcessId).Distinct().ToArray(); }
        catch (Exception e) when (IsBrowserError(e)) { return []; }
    }

    private static bool IsBrowserError(Exception e) => e is InvalidOperationException or COMException or ArgumentException;

    private void Fail(CoreWebView2? core)
    {
        if (core != _core || _disposed || !Account.IsOpen) return;
        Release();
        Account.State = AccountState.Failed;
        Account.Notice = "Browser stopped. Reload to reopen this profile.";
    }

    private void Release()
    {
        var view = _view;
        _view = null;
        _core = null;
        _environment = null;
        _navigation = null;
        Playing = false;
        _host.Child = null;
        view?.Dispose();
    }

    public void Dispose()
    {
        _disposed = true;
        Release();
    }
}
