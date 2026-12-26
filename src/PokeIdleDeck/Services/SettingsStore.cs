using System.IO;
using System.Text.Json;
using PokeIdleDeck.Models;

namespace PokeIdleDeck.Services;

public sealed class SettingsStore(string directory)
{
    private readonly string _file = Path.Combine(directory, "settings.json");
    internal HuntStore Hunts { get; } = new(directory);
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };

    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "pokeidle-deck");

    public string ProfileDirectory(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(slot, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slot, Preferences.SlotCount);
        return Path.GetFullPath(Path.Combine(directory, "Profiles", $"Slot-{slot}"));
    }

    public Preferences Load(out bool recovered)
    {
        recovered = false;
        if (!File.Exists(_file)) return new();
        try
        {
            if (new FileInfo(_file).Length > 64 * 1024) throw new JsonException();
            var settings = JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(_file)) ?? throw new JsonException();
            if (settings.Accounts is not { Length: Preferences.SlotCount } ||
                settings.Accounts.Any(a => a is null))
                throw new JsonException();
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            recovered = true;
            return new Preferences { Startup = StartupMode.Empty };
        }
    }

    // Snapshot on the dispatcher so edits cannot race serialization. The UI serializes writes.
    public Task SaveAsync(Preferences settings)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(settings, Format);
        return Task.Run(async () =>
        {
            Directory.CreateDirectory(directory);
            var temp = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
            try
            {
                await File.WriteAllBytesAsync(temp, bytes);
                File.Move(temp, _file, overwrite: true);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        });
    }
}
