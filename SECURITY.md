# Security and privacy

## Trust boundaries

This is a local, standard-user WPF app. The deck has no backend, account system, telemetry client, auto-updater, or application log. It loads the live game over HTTPS in Microsoft Edge WebView2. Code served by the game and its providers runs in the browser. The game can change its practices independently. Read its [terms and privacy information](https://pokeidle.io/terms) before signing in. The deck does not block the site's own resources, cookies, consent notices or network requests. Windows and Evergreen retain their own security, diagnostic and update behavior.

Only sign in on the built-in game page. A deck label is a local nickname. Never put a password or private identifier in a label. Do not run an unknown binary or an unreviewed build, including an unofficial extension bundle. This private build is unsigned.

## Controls

- Fixed top-level address at launch, `https://pokeidle.io/app`. Top-level navigation accepts the exact HTTPS host `pokeidle.io` on its standard port with no user info. Frames additionally accept `https://challenges.cloudflare.com` and blank or inline frame documents for normal site functionality. This navigation policy is not a network firewall or a filter for scripts, fetches or subresources.
- Pop-ups, external protocols, downloads, HTTP basic-auth prompts, browser permission requests and invalid certificates are denied. The host disables developer tools, default context menus, external drop, host objects, web messaging, password autosave and general autofill. There are no injected scripts, page bridges, exposed files, request interceptors or overrides of Chromium security flags. Browser features requiring blocked actions, including external identity providers, may be unavailable. No CAPTCHA or sign-in workaround is provided.
- Every slot has an exclusive user data directory. Unexpected WebView2 directory overrides fail initialization. Sign-in data stays under WebView2 control. The app does not enumerate, inspect, export or synchronize credentials or session contents. The app lock prevents another deck instance sharing the settings directory. It cannot detect other devices or enforce account limits beyond the four slots.
- Browser extension support is explicitly off for every environment. Saved /hunt preferences have no execution path. WebView2 may enumerate its own built-in components. See the [review](docs/hunt-review.md).
- Audio changes target active, single-process Windows render sessions with matching WebView2 process IDs. The endpoint master volume is never changed. Performance counters come from the host and the deck's own environments. History is kept only in memory.

## Local data and limitations

`%LOCALAPPDATA%\pokeidle-deck\` contains `settings.json`, `deck.lock` and `Profiles\Slot-1` through `Slot-4` as they are created. Preferences are ordinary JSON, written by replacing a complete temporary file. They contain names, startup, layout, zoom, mute, volume, monitor and extension preferences. No browser state is serialized by the deck. Damaged settings start with closed slots. Unedited damaged settings survive exit.

A browser profile is sensitive, even with password saving off. Use a trusted Windows account with screen locking and disk protection. Isolation separates web state within this app. It cannot protect against malicious software, a compromised Windows session, local browser policy changes or other people using the same Windows account. The app assumes a trusted local runtime, OS, environment and writable profile directories.

**Settings → Accounts → Clear local data** asks before closing the selected profile. It calls WebView2's [ClearBrowsingDataAsync](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2profile.clearbrowsingdataasync) on a blank page. It clears supported browsing data, including cookies and site storage. Browser infrastructure files, OS caches and backups may remain. It does not delete server data, revoke server sessions, change the applicable account limits or securely erase disk sectors. For a suspected compromise, use the game's official recovery and session controls.

## Maintenance and reporting

Keep Windows, the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) and [Evergreen](https://developer.microsoft.com/microsoft-edge/webview2/) current. Restore with lock files and audit transitive dependencies before packaging. Review any change to origins, permissions, data collection or extensions against [Microsoft's WebView2 guidance](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security).

Report issues privately to the owner with the app and runtime versions, a description and a minimal reproduction using empty slots. Do not share settings files, profiles, page screenshots, network traces or dumps. Never include account identifiers, verification codes, cookies or passwords.
