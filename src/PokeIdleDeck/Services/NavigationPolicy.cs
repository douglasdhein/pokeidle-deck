namespace PokeIdleDeck.Services;

public static class NavigationPolicy
{
    public const string GameUrl = "https://pokeidle.io/app";

    public static bool Allows(string? address, bool frame = false)
    {
        if (frame && address is "about:blank" or "about:srcdoc") return true;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
            uri.UserInfo.Length != 0 || uri.HostNameType != UriHostNameType.Dns)
            return false;

        return uri.IdnHost == "pokeidle.io" || frame && uri.IdnHost == "challenges.cloudflare.com";
    }
}
