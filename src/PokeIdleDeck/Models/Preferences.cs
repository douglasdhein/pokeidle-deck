using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace PokeIdleDeck.Models;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Notify([CallerMemberName] string? property = null)
        => PropertyChanged?.Invoke(this, new(property));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Notify(property);
        return true;
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<LayoutMode>))]
public enum LayoutMode { Grid, Columns, Focus }

[JsonConverter(typeof(JsonStringEnumConverter<StartupMode>))]
public enum StartupMode { Restore, Selected, Empty }

[JsonConverter(typeof(JsonStringEnumConverter<AppLanguage>))]
public enum AppLanguage { Portuguese, English }

// The normal window rectangle in desktop pixels, independent of maximized and F11 mode.
public sealed record WindowPlacement(int Left, int Top, int Width, int Height, bool Maximized, bool Fullscreen)
{
    internal bool IsValid => Width > 0 && Height > 0 &&
        Left <= int.MaxValue - Width && Top <= int.MaxValue - Height;

    internal WindowPlacement Fit(int left, int top, int right, int bottom, int minWidth, int minHeight)
    {
        var width = Math.Clamp(Width, Math.Min(minWidth, right - left), right - left);
        var height = Math.Clamp(Height, Math.Min(minHeight, bottom - top), bottom - top);
        bool disconnected = Left >= right || Top >= bottom || Left + Width <= left || Top + Height <= top;
        return this with
        {
            Left = disconnected ? left + (right - left - width) / 2 : Math.Clamp(Left, left, right - width),
            Top = disconnected ? top + (bottom - top - height) / 2 : Math.Clamp(Top, top, bottom - height),
            Width = width,
            Height = height
        };
    }
}

public sealed class Preferences : Observable
{
    public const int SlotCount = 4;
    private LayoutMode _defaultLayout;
    private StartupMode _startup;
    private AppLanguage _language = AppLanguage.Portuguese;
    private int _defaultZoom = 100;
    private bool _showMonitor = true, _muteAll, _huntRequested;
    private int _lastActive = 1;

    public LayoutMode DefaultLayout { get => _defaultLayout; set => Set(ref _defaultLayout, Enum.IsDefined(value) ? value : LayoutMode.Grid); }
    public StartupMode Startup { get => _startup; set => Set(ref _startup, Enum.IsDefined(value) ? value : StartupMode.Restore); }
    public AppLanguage Language { get => _language; set => Set(ref _language, Enum.IsDefined(value) ? value : AppLanguage.Portuguese); }
    public int DefaultZoom { get => _defaultZoom; set => Set(ref _defaultZoom, LimitZoom(value)); }
    public bool ShowMonitor { get => _showMonitor; set => Set(ref _showMonitor, value); }
    public bool MuteAll { get => _muteAll; set => Set(ref _muteAll, value); }
    public bool HuntRequested { get => _huntRequested; set => Set(ref _huntRequested, value); }
    public int LastActive { get => _lastActive; set => Set(ref _lastActive, Math.Clamp(value, 1, SlotCount)); }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowPlacement? Window { get; set; }

    public AccountPreferences[] Accounts { get; init; } = Enumerable.Range(1, SlotCount).Select(CreateAccount).ToArray();

    internal static AccountPreferences CreateAccount(int number) => new()
    {
        Name = $"Account {number}", WasOpen = number == 1, OpenAtStartup = number == 1
    };

    public static int LimitZoom(int zoom) => Math.Clamp(zoom, 40, 200);

    public bool ShouldOpen(AccountPreferences account) => Startup switch
    {
        StartupMode.Restore => account.WasOpen,
        StartupMode.Selected => account.OpenAtStartup,
        _ => false
    };
}

public sealed class AccountPreferences : Observable
{
    private string _name = "";
    private bool _wasOpen, _openAtStartup, _muted, _huntRequested;
    private int _volume = 100;
    private int? _zoom;

    public string Name
    {
        get => _name;
        set
        {
            var clean = new string((value ?? "").Where(c => !char.IsControl(c)).Take(24).ToArray());
            if (clean.Length > 0 && char.IsHighSurrogate(clean[^1])) clean = clean[..^1];
            Set(ref _name, clean);
        }
    }
    public bool WasOpen { get => _wasOpen; set => Set(ref _wasOpen, value); }
    public bool OpenAtStartup { get => _openAtStartup; set => Set(ref _openAtStartup, value); }
    public int Volume { get => _volume; set => Set(ref _volume, Math.Clamp(value, 0, 100)); }
    public bool Muted { get => _muted; set => Set(ref _muted, value); }
    public int? Zoom { get => _zoom; set => Set(ref _zoom, value.HasValue ? Preferences.LimitZoom(value.Value) : null); }
    public bool HuntRequested { get => _huntRequested; set => Set(ref _huntRequested, value); }
}
