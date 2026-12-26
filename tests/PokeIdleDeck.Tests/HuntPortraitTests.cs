using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PokeIdleDeck.Views;

namespace PokeIdleDeck.Tests;

public sealed class HuntPortraitTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("pokeidle-deck-portraits-");
    private string Archive => Path.Combine(_directory.FullName, "HuntPortraits.zip");
    private string Folder => Path.Combine(_directory.FullName, "Portraits");

    public void Dispose() => _directory.Delete(recursive: true);

    [Theory]
    [InlineData("  MR. Mime ", "mrmime")]
    [InlineData("Farfetch’d", "farfetchd")]
    [InlineData("Flabébé", "flabebe")]
    [InlineData("Ho-Oh", "hooh")]
    [InlineData("Porygon Z", "porygonz")]
    [InlineData("Nidoran♀", "nidoranf")]
    [InlineData("Nidoran ♂", "nidoranm")]
    [InlineData("Alolan Rattata", "rattataalola")]
    [InlineData("Galarian Weezing", "weezinggalar")]
    [InlineData("Unown ?", "unownquestion")]
    [InlineData("Wormadam", "wormadamplant")]
    [InlineData("Wormadam (Trash)", "wormadamtrash")]
    [InlineData("Cherrim", "cherrimovercast")]
    [InlineData("Cherrim Sunshine", "cherrimsunshine")]
    [InlineData("Deoxys", "deoxysnormal")]
    [InlineData("Giratina", "giratinaaltered")]
    [InlineData("Unfezant ♀", "unfezantfemale")]
    public void NamesMatchCatalogKeys(string name, string expected) =>
        Assert.Equal(expected, HuntPortraitConverter.Key(name));

    [Fact]
    public void ArchiveWinsAndEachFormHasItsOwnFrozenImage()
    {
        Pack(("wormadam-plant.png", Png(1)), ("wormadam-trash.png", Png(2)));
        Directory.CreateDirectory(Folder);
        File.WriteAllBytes(Path.Combine(Folder, "wormadam-plant.png"), Png(3));
        var converter = new HuntPortraitConverter(_directory.FullName);
        File.Delete(Archive);

        var plant = Assert.IsAssignableFrom<BitmapSource>(Find(converter, "Wormadam"));
        Assert.True(plant.IsFrozen);
        Assert.Equal(1, plant.PixelWidth);
        Assert.Same(plant, Find(converter, "WORMADAM PLANT"));
        Assert.Equal(2, Find(converter, "Wormadam Trash")?.PixelWidth);
        Assert.Null(Find(converter, "Wormadam Sandy"));
    }

    [Fact]
    public void MissingAndCorruptPacksAllowLocalImagesToLoadOnDemand()
    {
        Assert.Null(Find(new HuntPortraitConverter(_directory.FullName), "Charizard"));
        Assert.Empty(_directory.GetFileSystemInfos());

        File.WriteAllText(Archive, "invalid");
        Directory.CreateDirectory(Folder);
        var file = Path.Combine(Folder, "charizard.png");
        File.WriteAllBytes(file, Png(1));
        var converter = new HuntPortraitConverter(_directory.FullName);
        File.WriteAllBytes(file, Png(2));
        var portrait = Assert.IsAssignableFrom<BitmapSource>(Find(converter, "Charizard"));
        Assert.True(portrait.IsFrozen);
        Assert.Equal(2, portrait.PixelWidth);
        File.Delete(file);
        Assert.Same(portrait, Find(converter, "charizard"));
    }

    [Fact]
    public void PathsAndNonRootEntriesAreNeverResolved()
    {
        Pack(("other/nested.png", Png(1)), (@"..\outside.png", Png(1)));
        Directory.CreateDirectory(Path.Combine(Folder, "other"));
        File.WriteAllBytes(Path.Combine(Folder, "other", "nested.png"), Png(1));
        File.WriteAllBytes(Path.Combine(_directory.FullName, "outside.png"), Png(1));
        var converter = new HuntPortraitConverter(_directory.FullName);
        foreach (var name in new[] { "", "outside", "../outside", @"..\outside", "nested", "othernested",
            "other/nested", @"C:\outside", "file:///outside", "https://example.invalid/outside" })
            Assert.Null(Find(converter, name));
    }

    [Fact]
    public void InvalidOrOversizedImagesLeaveOtherPortraitsAvailable()
    {
        Pack(("invalid.png", [0, 1]), ("truncated.png", Png(1)[..33]), ("wide.png", Png(129)),
            ("large.png", [.. Png(1), .. new byte[65536]]), ("valid.png", Png(64)));
        var converter = new HuntPortraitConverter(_directory.FullName);
        foreach (var name in new[] { "invalid", "truncated", "wide", "large" })
            Assert.Null(Find(converter, name));
        Assert.Equal(64, Find(converter, "valid")?.PixelWidth);
    }

    private static BitmapSource? Find(HuntPortraitConverter converter, string name) =>
        (BitmapSource?)converter.Convert(name, typeof(ImageSource), null!, CultureInfo.InvariantCulture);

    private void Pack(params (string Name, byte[] Data)[] files)
    {
        using var archive = ZipFile.Open(Archive, ZipArchiveMode.Create);
        foreach (var (name, data) in files)
        {
            using var stream = archive.CreateEntry(name).Open();
            stream.Write(data);
        }
    }

    private static byte[] Png(int width)
    {
        using var stream = new MemoryStream();
        var bitmap = BitmapSource.Create(width, 1, 96, 96, PixelFormats.Gray8, null, new byte[width], width);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(stream);
        return stream.ToArray();
    }
}
