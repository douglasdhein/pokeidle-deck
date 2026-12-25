# pokeidle-deck

A Windows x64 workspace for up to four independent [PokeIdle](https://pokeidle.io/app) browser profiles. Built in C# with WPF, .NET 10 and Microsoft Edge WebView2 Evergreen. The only production NuGet dependency is Microsoft's WebView2 SDK.

## Run the local release

1. Use Windows x64 with the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and the [WebView2 Evergreen Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/). The app runs as your Windows user. A .NET SDK is only needed for development.
2. Extract the entire `pokeidle-deck-win-x64.zip` into a user-writable folder or use the local `artifacts\win-x64` build. Keep the executable and supporting files together.
3. Launch `pokeidle-deck.exe`. The first slot opens the public game page. Sign in directly with the game's email or username form. External login pages, pop-ups and downloads are blocked. A successful page load does not imply an authenticated session.

**Respect the [game rules, section 5](https://pokeidle.io/terms).** At review time the game allowed up to four accounts per person across devices and networks. Each network also has limits of four accounts created and four concurrently connected, including other players on that network. Declare your own accounts in the game's Link Group. Check the latest rules before use. Never use profiles to evade limits or sanctions. The deck cannot see other players, devices or browsers and cannot guarantee eligibility.

## Workspace

- Select a numbered slot to open it. A plus means closed. An amber dot indicates loading, a muted red dot indicates a completed page load, and a warning triangle indicates failure. Hover over the selector for its status. Select another open slot in Focus to switch instantly.
- **Grid** fills the available space, up to 2×2. Two panes stack in portrait orientation. **Columns** puts all open accounts side by side. **Focus** shows one while the others remain open. The browser controls stay attached when switching modes. Hidden pages remain subject to normal Chromium background throttling.
- **F11** or the diagonal arrows toggle full screen. Use Escape or the exit icon to leave. Double-click the title bar to maximize or restore.
- The pane toolbar offers account settings, mute, volume, zoom, reload, focus and close. At narrow widths use **Settings → Accounts** for controls that no longer fit. Click the zoom percentage to follow the default again. The global mute preserves individual mute and volume settings.
- **Settings → General** selects the launch layout, default zoom, audio, performance monitor and startup mode. Restore opens the last set of slots. Selected uses per-account switches. Empty opens none. Changes save locally. Switching layouts on the toolbar leaves the launch preference unchanged.
- **Settings → Accounts** changes local names and overrides. Names never determine storage paths. Closing a slot preserves its native profile. Use **Clear local data** to close a slot and clear its browsing data after confirmation. Sign-in persistence depends on the game and its session expiration policy.
- **Settings → About** shows the installed app and runtime versions. Local preferences and browser profiles live under `%LOCALAPPDATA%\pokeidle-deck`. Protect this folder as sensitive. See [SECURITY.md](SECURITY.md).

## /hunt status

**Disabled. No extension is bundled or installed.** The global and per-account switches store requests only. No authorized unpacked Chromium build was available for review and testing. They cannot activate code, download updates or imitate hunt recommendations. See the [compatibility and privacy review](docs/hunt-review.md).

## Performance and audio

Click **Performance** in the footer to expand CPU and RAM history for the last 60 seconds. Sampling runs approximately once a second. The UI collects only WebView2 environment process IDs. A worker reads the Windows counters. The host is counted once, process IDs are deduplicated and CPU samples match both PID and creation time.

- Deck CPU represents the fraction of total logical CPU capacity used by the deck and its browser processes. The first reading is unavailable. Newly started, inaccessible or short-lived processes may be missed. System CPU uses GetSystemTimes and is omitted above 64 logical processors due to Windows processor groups.
- Deck memory is a sum of working sets. Shared pages can be counted more than once. The system figures report physical memory and availability. WebView2 can share work among multiple processes. Separate data folders improve isolation but increase memory and process overhead. There are no per-account CPU or memory estimates.
- Active counts open slots, including those in the background. It does not infer sign-in status. The process count includes the host and readable associated processes at sampling time. The monitor stores no history on disk.
- Mute and zero volume use WebView2's native mute. Other levels use Windows Core Audio for active, unambiguous WebView2 render sessions. A new stream may briefly play at its previous volume. Shared, exclusive or unidentified audio sessions may not respond to level changes. Device master volume is never adjusted.

## Build and test

Use a current .NET 10 or newer SDK with .NET 10 Windows targeting support on Windows x64. Run these PowerShell commands from the repository root.

```powershell
dotnet restore pokeidle-deck.slnx --locked-mode
dotnet build pokeidle-deck.slnx -c Release --no-restore
dotnet test pokeidle-deck.slnx -c Release --no-restore
dotnet package list --project pokeidle-deck.slnx --include-transitive --vulnerable --no-restore
dotnet publish src/PokeIdleDeck/PokeIdleDeck.csproj -c Release -r win-x64 --self-contained false --no-restore -o artifacts/win-x64
```

The default suite uses no game accounts or live network requests. The opt-in integration test opens the real public game page in four temporary profiles, without credentials or sign-in. It checks WebView2 configuration, separate paths and processes, layout changes, zoom, mute, reload, clearing, reopening and startup. It deletes only its own temporary directory after shutdown. Run it on a Windows desktop with internet access.

```powershell
$env:POKEIDLE_LIVE_TEST = '1'
try {
    dotnet test pokeidle-deck.slnx -c Release --no-restore
} finally {
    Remove-Item Env:POKEIDLE_LIVE_TEST
}
```

See [the validation record](docs/validation.md) for actual results and remaining checks. No installer, updater, backend or public release is provided.

## Repository

- `src/PokeIdleDeck/Models` contains the preference schema.
- `ViewModels` handles account state, selection and layout rules.
- `Views` contains the XAML shell, reusable panes, settings and charts.
- `Services` owns WebView2 lifecycles, navigation policy, JSON storage, native audio and performance sampling.
- `tests/PokeIdleDeck.Tests` contains xUnit unit and desktop integration tests.
- [AGENTS.md](AGENTS.md) documents permanent maintenance conventions.
