using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using PokeIdleDeck.Models;

namespace PokeIdleDeck.Services;

internal sealed record HuntSetup(string Name, HuntSample[] Estimates, HuntSample[] Runs);

internal sealed class HuntStore(string directory)
{
    internal const int MaxSetups = 24;
    internal const int MaxNameLength = 48;
    internal const int MaxRows = HuntInput.MaxRows;
    private const int MaxBytes = 8 * 1024 * 1024;
    private const int CurrentVersion = 2;

    private sealed record Snapshot(int Version, HuntSetup[] Setups);

    private static readonly JsonSerializerOptions Format = new()
    {
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly string _directory = Path.Combine(directory, "Hunts");

    private string FilePath(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(slot, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slot, Preferences.SlotCount);
        return Path.Combine(_directory, $"Slot-{slot}.json");
    }

    // Only an absent snapshot is empty. Invalid data throws JsonException and I/O errors
    // propagate so callers can keep an unreadable snapshot intact.
    internal HuntSetup[]? Load(int slot)
    {
        try
        {
            using var file = File.OpenRead(FilePath(slot));
            if (file.Length > MaxBytes) throw new JsonException();
            var snapshot = JsonSerializer.Deserialize<Snapshot>(file, Format);
            // New fields absent from version 1 use HuntSample defaults. Upgrade only on an explicit save.
            if (snapshot is not { Version: 1 or CurrentVersion }) throw new JsonException();
            Validate(snapshot);
            return snapshot.Setups;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    internal void Save(int slot, HuntSetup[] setups)
    {
        var path = FilePath(slot);
        var snapshot = new Snapshot(CurrentVersion, setups);
        Validate(snapshot);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, Format);
        if (bytes.Length > MaxBytes) throw new JsonException();

        Directory.CreateDirectory(_directory);
        var temp = Path.Combine(_directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    internal void Delete(int slot)
    {
        try
        {
            File.Delete(FilePath(slot));
        }
        catch (DirectoryNotFoundException)
        {
            // Forgetting a slot before the first save needs no directory.
        }
    }

    private static void Validate(Snapshot snapshot)
    {
        var setups = snapshot.Setups;
        if (setups is not { Length: > 0 and <= MaxSetups }) throw new JsonException();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var setup in setups)
        {
            if (setup is null || string.IsNullOrWhiteSpace(setup.Name) ||
                setup.Name.Length > MaxNameLength || setup.Name != setup.Name.Trim() ||
                setup.Name.Any(char.IsControl) || !names.Add(setup.Name) ||
                setup.Estimates is not { Length: <= MaxRows } || setup.Runs is not { Length: <= MaxRows })
                throw new JsonException();

            var hunts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var estimate in setup.Estimates)
            {
                if (!ValidSample(estimate) || estimate.Minutes != 60 || estimate.Deaths is not null ||
                    !hunts.Add(HuntRanker.Key(estimate)))
                    throw new JsonException();
            }
            foreach (var run in setup.Runs)
            {
                if (!ValidSample(run) || run.Kills % 1 is > 0 || run.Shinies % 1 is > 0)
                    throw new JsonException();
            }
        }

        bool ValidSample(HuntSample sample) => HuntRanker.IsValid(sample) &&
            sample.Minutes >= HuntInput.MinMinutes && sample.Hunt == sample.Hunt.Trim() &&
            sample.Map == sample.Map.Trim() &&
            (snapshot.Version != 1 || sample is { Map: "", Kills: null, Risk: null, Shinies: null });
    }
}
