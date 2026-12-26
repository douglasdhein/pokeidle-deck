using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class HuntRateTests
{
    [Theory]
    [InlineData("0", 0)]
    [InlineData("≈ 0,00 mil", 0)]
    [InlineData("  ~ + 42  ", 42)]
    [InlineData("+1.234", 1_234)]
    [InlineData("1,234", 1_234)]
    [InlineData("1.200.000", 1_200_000)]
    [InlineData("1,200,000", 1_200_000)]
    [InlineData("1.234k", 1_234)]
    [InlineData("1,234 K", 1_234)]
    [InlineData("2,5 mil", 2_500)]
    [InlineData("1.234M", 1_234_000)]
    [InlineData("1,2\u00A0mi", 1_200_000)]
    [InlineData("1,2 bi", 1_200_000_000)]
    [InlineData("3.5B", 3_500_000_000)]
    [InlineData("2 TRI", 2_000_000_000_000)]
    [InlineData("1.000,0 T", 1_000_000_000_000_000)]
    public void ExpandsGroupedOrAbbreviatedValues(string text, long expected)
    {
        Assert.Equal((decimal)expected, HuntRate.Parse(text));
    }

    [Fact]
    public void PreservesFractionalRatesAcrossNumberFormats()
    {
        Assert.Equal(1234.56m, HuntRate.Parse("1.234,56"));
        Assert.Equal(1234.56m, HuntRate.Parse("1,234.56"));
        Assert.Equal(1234.56m, HuntRate.Parse("1\u202F234,56"));
        Assert.Equal(0.025m, HuntRate.Parse("0,025"));
        Assert.Equal(0.001m, HuntRate.Parse("0.001"));
        Assert.Equal(0.00000001m, HuntRate.Parse("0.00000001"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("-")]
    [InlineData("—")]
    [InlineData("-1k")]
    [InlineData("−2")]
    [InlineData("++5")]
    [InlineData("≈")]
    [InlineData("mil")]
    [InlineData("1.")]
    [InlineData(",2")]
    [InlineData("1,,200")]
    [InlineData("12.34.567")]
    [InlineData("1,23.45")]
    [InlineData("1 2")]
    [InlineData("1\n2")]
    [InlineData("XP/h 100")]
    [InlineData("100 Gold")]
    [InlineData("1/5000")]
    [InlineData("3%")]
    [InlineData("1e3")]
    [InlineData("1kk")]
    [InlineData("1,000,000,000,000,001")]
    [InlineData("1000.01 tri")]
    [InlineData("79228162514264337593543950335B")]
    [InlineData("0.00000000000000000000000000001")]
    public void UnknownOrInvalidValuesStayMissing(string? text)
    {
        Assert.Null(HuntRate.Parse(text));
    }
}
