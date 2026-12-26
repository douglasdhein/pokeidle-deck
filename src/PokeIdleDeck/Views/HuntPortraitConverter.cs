using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using PokeIdleDeck.Services;

namespace PokeIdleDeck.Views;

internal sealed class HuntPortraitConverter : IValueConverter
{
    private const int MaxArchiveBytes = 4 * 1024 * 1024;
    private const int MaxEntries = 1024;
    private const int MaxImageBytes = 64 * 1024;
    private const int MaxSide = 128;
    private readonly Dictionary<string, Lazy<BitmapSource?>> _images = [];

    public HuntPortraitConverter() : this(AppContext.BaseDirectory) { }

    internal HuntPortraitConverter(string directory)
    {
        // Only catalogued filenames can open a stream. A hunt label is solely a lookup key.
        if (directory.StartsWith(@"\\", StringComparison.Ordinal)) return;
        try
        {
            if (ReadFile(Path.Combine(directory, "HuntPortraits.zip"), MaxArchiveBytes) is { } bytes)
            {
                // Entries retain only the in-memory archive, so no file stays locked.
                var archive = new ZipArchive(new MemoryStream(bytes, writable: false));
                if (archive.Entries.Count <= MaxEntries)
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (entry.Length is <= 0 or > MaxImageBytes) continue;
                        Register(entry.FullName, () =>
                        {
                            using var stream = entry.Open();
                            return ReadBytes(stream, entry.Length, MaxImageBytes);
                        });
                    }
                }
            }
        }
        catch (Exception e) when (Unavailable(e)) { }

        try
        {
            var folder = Path.Combine(directory, "Portraits");
            if (IsLink(directory) || IsLink(folder)) return;
            foreach (var file in Directory.EnumerateFiles(folder, "*.png").Take(MaxEntries))
                Register(Path.GetFileName(file), () => ReadFile(file, MaxImageBytes));
        }
        catch (Exception e) when (Unavailable(e)) { }
    }

    private void Register(string filename, Func<byte[]?> read)
    {
        if (!filename.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return;
        var key = Key(filename[..^4]);
        if (key.Length > 0) _images.TryAdd(key, new Lazy<BitmapSource?>(() => Decode(read)));
    }

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        _images.GetValueOrDefault(Key(value as string))?.Value;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    internal static string Key(string? name)
    {
        if (name is not { Length: > 0 and <= HuntRanker.MaxHuntLength } ||
            name.Contains("..", StringComparison.Ordinal) || name.IndexOfAny(['/', '\\', ':']) >= 0 ||
            name.Any(c => char.IsControl(c) || char.IsSurrogate(c))) return "";

        var letters = new StringBuilder();
        foreach (char c in name.Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c)) letters.Append(char.ToLowerInvariant(c));
            else if (c == '♀') letters.Append('f');
            else if (c == '♂') letters.Append('m');
            else if (c == '?') letters.Append("question");
            else if (c == '!') letters.Append("exclamation");
            else if (char.IsLetterOrDigit(c)) return "";
        }

        var key = letters.ToString();
        if (key.StartsWith("alolan", StringComparison.Ordinal)) return key[6..] + "alola";
        if (key.StartsWith("galarian", StringComparison.Ordinal)) return key[8..] + "galar";
        return key switch
        {
            "wormadam" or "burmy" => key + "plant",
            "cherrim" => "cherrimovercast",
            "arceus" or "castform" or "deoxys" => key + "normal",
            "giratina" => "giratinaaltered",
            "shaymin" => "shayminland",
            "shellos" or "gastrodon" => key + "west",
            "basculin" => "basculinred",
            "deerling" or "sawsbuck" => key + "spring",
            "meloetta" => "meloettaaria",
            "unown" => "unowna",
            "spinda" => "spinda1",
            "frillish" or "jellicent" or "hippopotas" or "hippowdon" => key + "m",
            "unfezant" or "unfezantm" => "unfezantmale",
            "unfezantf" => "unfezantfemale",
            "nidoranfemale" => "nidoranf",
            "nidoranmale" => "nidoranm",
            _ => key
        };
    }

    private static bool IsLink(string path) => File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);

    private static byte[]? ReadFile(string path, int limit)
    {
        if (IsLink(Path.GetDirectoryName(path)!) || IsLink(path)) return null;
        using var file = File.OpenRead(path);
        return ReadBytes(file, file.Length, limit);
    }

    private static byte[]? ReadBytes(Stream stream, long size, int limit)
    {
        if (size <= 0 || size > limit) return null;
        var bytes = new byte[(int)size];
        stream.ReadExactly(bytes);
        return stream.ReadByte() == -1 ? bytes : null;
    }

    private static BitmapSource? Decode(Func<byte[]?> read)
    {
        try
        {
            // Reject oversized dimensions in the PNG header before WPF allocates pixel buffers.
            ReadOnlySpan<byte> header = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82];
            if (read() is not { Length: >= 33 } bytes || !bytes.AsSpan().StartsWith(header) ||
                BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16)) is 0 or > MaxSide ||
                BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20)) is 0 or > MaxSide) return null;

            using var stream = new MemoryStream(bytes, writable: false);
            var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            frame.Freeze();
            return frame;
        }
        catch (Exception e) when (Unavailable(e)) { return null; }
    }

    private static bool Unavailable(Exception e) => e is IOException or UnauthorizedAccessException or
        InvalidDataException or FormatException or ArgumentException or InvalidOperationException or
        NotSupportedException or OverflowException or COMException;
}
