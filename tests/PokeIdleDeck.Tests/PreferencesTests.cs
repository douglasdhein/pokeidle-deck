using System.IO;
using System.Text.Json;
using PokeIdleDeck.Models;
using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class PreferencesTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("pokeidle-deck-test-");
    private SettingsStore Store => new(_directory.FullName);
    private string SettingsFile => Path.Combine(_directory.FullName, "settings.json");

    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void FirstRunOffersFourSeparateProfilesAndStartsOnlyTheFirstWithoutExtensions()
    {
        var settings = Store.Load(out var recovered);

        Assert.False(recovered);
        Assert.False(settings.HuntRequested);
        Assert.Equal(AppLanguage.Portuguese, settings.Language);
        Assert.Null(settings.Window);
        Assert.Equal(4, settings.Accounts.Length);
        Assert.Same(settings.Accounts[0], Assert.Single(settings.Accounts, settings.ShouldOpen));
        Assert.All(settings.Accounts, account => Assert.False(account.HuntRequested));
        Assert.Distinct(settings.Accounts);
        var paths = Enumerable.Range(1, 4).Select(Store.ProfileDirectory).ToArray();
        Assert.Distinct(paths, StringComparer.OrdinalIgnoreCase);
        settings.Accounts[0].Name = @"..\another location";
        Assert.Equal(paths[0], Store.ProfileDirectory(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Store.ProfileDirectory(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Store.ProfileDirectory(5));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("{\"Startup\":\"Unknown\"}")]
    [InlineData("{\"Accounts\":null}")]
    [InlineData("{\"Accounts\":[{}, {}, {}]}")]
    [InlineData("{\"Accounts\":[{}, null, {}, {}]}")]
    [InlineData("{\"Accounts\":[{}, {}, {}, {}, {}]}")]
    public void BrokenSettingsRecoverWithoutOpeningAccountsOrRewritingTheOriginal(string json)
    {
        File.WriteAllText(SettingsFile, json);

        var settings = Store.Load(out var recovered);

        Assert.True(recovered);
        Assert.Equal(4, settings.Accounts.Length);
        Assert.Equal(StartupMode.Empty, settings.Startup);
        Assert.DoesNotContain(settings.Accounts, settings.ShouldOpen);
        Assert.False(settings.HuntRequested);
        Assert.Equal(json, File.ReadAllText(SettingsFile));
    }

    [Fact]
    public void OversizedValidJsonIsRejectedBeforeDeserialization()
    {
        File.WriteAllText(SettingsFile, "{}" + new string(' ', 64 * 1024));

        var settings = Store.Load(out var recovered);

        Assert.True(recovered);
        Assert.Equal(StartupMode.Empty, settings.Startup);
    }

    [Fact]
    public async Task SaveRoundTripsOnlyPreferencesAndKeepsSlotsIndependent()
    {
        var source = new Preferences
        {
            DefaultLayout = LayoutMode.Columns,
            Language = AppLanguage.English,
            Startup = StartupMode.Selected,
            DefaultZoom = 85,
            ShowMonitor = false,
            MuteAll = true,
            HuntRequested = true,
            LastActive = 3,
            Window = new(-1640, 42, 1240, 712, Maximized: true, Fullscreen: false)
        };
        var third = source.Accounts[2];
        third.Name = "Estação 3";
        third.OpenAtStartup = true;
        third.WasOpen = true;
        third.Volume = 45;
        third.Muted = true;
        third.Zoom = 125;
        third.HuntRequested = true;

        await Store.SaveAsync(source);
        var saved = Store.Load(out var recovered);

        Assert.False(recovered);
        Assert.Equal(LayoutMode.Columns, saved.DefaultLayout);
        Assert.Equal(AppLanguage.English, saved.Language);
        Assert.Equal(StartupMode.Selected, saved.Startup);
        Assert.Equal(85, saved.DefaultZoom);
        Assert.False(saved.ShowMonitor);
        Assert.True(saved.MuteAll);
        Assert.True(saved.HuntRequested);
        Assert.Equal(3, saved.LastActive);
        Assert.Equal(source.Window, saved.Window);
        var account = saved.Accounts[2];
        Assert.Equal("Estação 3", account.Name);
        Assert.True(account.OpenAtStartup);
        Assert.True(account.WasOpen);
        Assert.Equal(45, account.Volume);
        Assert.True(account.Muted);
        Assert.Equal(125, account.Zoom);
        Assert.True(account.HuntRequested);
        Assert.Null(saved.Accounts[0].Zoom);
        Assert.False(saved.Accounts[0].HuntRequested);

        // Any expansion of the persisted schema requires an explicit privacy review.
        using var document = JsonDocument.Parse(File.ReadAllBytes(SettingsFile));
        var root = document.RootElement;
        Assert.Equal(new[] { "Accounts", "DefaultLayout", "DefaultZoom", "HuntRequested",
            "Language", "LastActive", "MuteAll", "ShowMonitor", "Startup", "Window" }, Keys(root));
        Assert.Equal(new[] { "Fullscreen", "Height", "Left", "Maximized", "Top", "Width" },
            Keys(root.GetProperty("Window")));
        Assert.All(root.GetProperty("Accounts").EnumerateArray(), slot =>
            Assert.Equal(new[] { "HuntRequested", "Muted", "Name", "OpenAtStartup",
                "Volume", "WasOpen", "Zoom" }, Keys(slot)));

        static string[] Keys(JsonElement item) =>
            item.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
    }

    [Fact]
    public void OlderSettingsRemainUsableWithoutSavedWindowCoordinates()
    {
        File.WriteAllText(SettingsFile, """{"DefaultZoom":85,"LastActive":2}""");
        var settings = Store.Load(out bool recovered);
        Assert.False(recovered);
        Assert.Null(settings.Window);
        Assert.Equal(AppLanguage.Portuguese, settings.Language);
        Assert.Equal(85, settings.DefaultZoom);
        Assert.Equal(2, settings.LastActive);
    }

    [Fact]
    public void WindowPlacementPreservesNegativeCoordinatesAndFitsAnAvailableMonitor()
    {
        var saved = new WindowPlacement(-1720, 50, 1300, 800, true, false);
        Assert.Equal(saved, saved.Fit(-1920, 0, 0, 1032, 860, 500));
        Assert.Equal(saved with { Left = 310, Top = 116 }, saved.Fit(0, 0, 1920, 1032, 860, 500));
        Assert.Equal(saved with { Left = 0, Top = 40, Width = 1024, Height = 680 },
            saved.Fit(0, 40, 1024, 720, 860, 500));
        var tiny = new WindowPlacement(1700, 900, 100, 100, false, false);
        Assert.Equal(new WindowPlacement(1060, 532, 860, 500, false, false),
            tiny.Fit(0, 0, 1920, 1032, 860, 500));
    }

    [Theory]
    [InlineData(0, 1, 0, 100)]
    [InlineData(0, 1, 20, -50)]
    [InlineData(int.MaxValue, 1, 800, 600)]
    [InlineData(1, int.MaxValue, 800, 600)]
    public void InvalidWindowBoundsCannotBeRestored(int left, int top, int width, int height) =>
        Assert.False(new WindowPlacement(left, top, width, height, false, false).IsValid);

    [Fact]
    public async Task SaveCapturesTheCurrentStateAndReplacesPreviousSettingsWithoutLeavingTempFiles()
    {
        var settings = new Preferences();
        await Store.SaveAsync(settings);
        settings.Accounts[1].Name = "Before";
        var saving = Store.SaveAsync(settings);
        settings.Accounts[1].Name = "After";
        await saving;

        Assert.Equal("Before", Store.Load(out _).Accounts[1].Name);
        Assert.Equal(SettingsFile, Assert.Single(Directory.GetFiles(_directory.FullName)));
    }

    [Theory]
    [InlineData(StartupMode.Restore, true, false)]
    [InlineData(StartupMode.Selected, false, true)]
    [InlineData(StartupMode.Empty, false, false)]
    public void StartupUsesTheRequestedSource(StartupMode mode, bool restore, bool selected)
    {
        var settings = new Preferences { Startup = mode };

        Assert.Equal(restore, settings.ShouldOpen(new() { WasOpen = true }));
        Assert.Equal(selected, settings.ShouldOpen(new() { OpenAtStartup = true }));
    }

    [Theory]
    [InlineData(int.MinValue, 40, 0, 1)]
    [InlineData(2, 40, 2, 2)]
    [InlineData(87, 87, 87, 4)]
    [InlineData(int.MaxValue, 200, 100, 4)]
    public void LimitsApplyAcrossGlobalAndPerAccountSettings(int value, int zoom, int volume, int slot)
    {
        var settings = new Preferences { DefaultZoom = value, LastActive = value };
        var account = new AccountPreferences { Volume = value, Zoom = value };

        Assert.Equal(zoom, settings.DefaultZoom);
        Assert.Equal(zoom, account.Zoom);
        Assert.Equal(volume, account.Volume);
        Assert.Equal(slot, settings.LastActive);
    }

    [Fact]
    public void NamesRemoveControlCharactersWithoutSplittingSurrogatePairsAtTheLimit()
    {
        var prefix = new string('a', 23);
        var account = new AccountPreferences { Name = "\r\n" + prefix + "\U0001F31F" };

        Assert.Equal(prefix, account.Name);
        account.Name = prefix + "bc";
        Assert.Equal(prefix + "b", account.Name);
    }
}
