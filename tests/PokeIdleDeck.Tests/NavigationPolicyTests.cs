using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class NavigationPolicyTests
{
    [Theory]
    [InlineData("https://pokeidle.io/app")]
    [InlineData("https://POKEIDLE.IO:443/terms")]
    [InlineData("https://pokeidle.io/")]
    public void DirectHttpsGameNavigationIsAllowed(string url)
    {
        Assert.True(NavigationPolicy.Allows(url));
        Assert.True(NavigationPolicy.Allows(url, true));
    }

    [Theory]
    [InlineData("about:blank")]
    [InlineData("about:srcdoc")]
    [InlineData("https://challenges.cloudflare.com/turnstile/v0/")]
    public void FrameExceptionsNeverOpenAsTopLevelDocuments(string url)
    {
        Assert.False(NavigationPolicy.Allows(url));
        Assert.True(NavigationPolicy.Allows(url, true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("//pokeidle.io/app")]
    [InlineData("http://pokeidle.io")]
    [InlineData("https://pokeidle.io:444/")]
    [InlineData("https://www.pokeidle.io")]
    [InlineData("https://pokeidle.io.example.org")]
    [InlineData("https://pokeidle.io@example.org/")]
    [InlineData("https://example.org@pokeidle.io")]
    [InlineData("https://pokeidle.io./")]
    [InlineData("https://challenges.cloudflare.com.invalid")]
    [InlineData("file:///C:/")]
    [InlineData("data:text/plain,hello")]
    [InlineData("javascript:void(0)")]
    [InlineData("https://127.0.0.1")]
    [InlineData("chrome-extension://sample/")]
    public void RejectsOtherOriginsAndSchemes(string? address)
    {
        Assert.False(NavigationPolicy.Allows(address));
        Assert.False(NavigationPolicy.Allows(address, true));
    }

    [Fact]
    public async Task AudioMixerSkipsUnrelatedProcesses()
    {
        Assert.True(await Task.Run(() => AudioMixer.Apply(new Dictionary<int, int>())));
        Assert.True(await Task.Run(() => AudioMixer.Apply(new Dictionary<int, int> { [int.MaxValue] = 40 })));
    }
}
