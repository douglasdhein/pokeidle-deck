# pokeidle-deck

A Windows x64 workspace for up to four independent [PokeIdle](https://pokeidle.io/app) browser profiles. Built in C# with WPF, .NET 10 and Microsoft Edge WebView2 Evergreen. The only production NuGet dependency is Microsoft's WebView2 SDK.

## Run the local release

1. Use Windows x64 with the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and the [WebView2 Evergreen Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/). The app runs as your Windows user. A .NET SDK is only needed for development.
2. For a current source build, use `src\PokeIdleDeck\bin\Release\net10.0-windows\win-x64` after the Release build below. For a packaged build, extract the entire `pokeidle-deck-win-x64.zip` into a user-writable folder. Keep the executable and supporting files together.
3. Launch `pokeidle-deck.exe`. The first slot opens the public game page. Sign in directly with the game's email or username form. External login pages, pop-ups and downloads are blocked. A successful page load does not imply an authenticated session.

**Respect the [game rules, section 5](https://pokeidle.io/terms).** At review time the game allowed up to four accounts per person across devices and networks. Each network also has limits of four accounts created and four concurrently connected, including other players on that network. Declare your own accounts in the game's Link Group. Check the latest rules before use. Never use profiles to evade limits or sanctions. The deck cannot see other players, devices or browsers and cannot guarantee eligibility.

## Workspace

- Select a numbered slot to open it. A plus means closed. An amber dot indicates loading, a muted red dot indicates a completed page load, and a warning triangle indicates failure. Hover over the selector for its status. Select another open slot in Focus to switch instantly.
- **Grid** fills the available space, up to 2×2. Two panes stack in portrait orientation. **Columns** puts all open accounts side by side. **Focus** shows one while the others remain open. The browser controls stay attached when switching modes. Hidden pages remain subject to normal Chromium background throttling.
- **F11** or the diagonal arrows toggle full screen. Use Escape or the exit icon to leave. Double-click the title bar to maximize or restore.
- When you close the deck, it remembers the main window's position, size and mode. A maximized window reopens maximized and keeps its previous restore size. F11 also persists. Closing while minimized reopens the last visible mode. If a monitor is disconnected, the window moves to an available work area.
- The pane toolbar offers account settings, mute, volume, zoom, reload, focus and close. At narrow widths use **Settings → Accounts** for controls that no longer fit. Click the zoom percentage to follow the default again. The global mute preserves individual mute and volume settings.
- **Settings → General** selects the launch layout, default zoom, audio, performance monitor and startup mode. Restore opens the last set of slots. Selected uses per-account switches. Empty opens none. Changes save locally. Switching layouts on the toolbar leaves the launch preference unchanged.
- **Settings → Accounts** changes local names and overrides. Names never determine storage paths. Closing a slot preserves its native profile. Use **Clear local data** to close a slot and clear its browsing data after confirmation. Sign-in persistence depends on the game and its session expiration policy.
- **Settings → About** shows the installed app and runtime versions. Local preferences and browser profiles live under `%LOCALAPPDATA%\pokeidle-deck`. Protect this folder as sensitive. See [SECURITY.md](SECURITY.md).

## Local hunt advisor

Open **Hunts** while the desired slot is in Focus. The advisor selects **From game**, checks the Pokémon in the field and ranks the loaded catalogue. You can leave the map closed. The header shows the current account name. Switch accounts in the deck and the advisor follows the focused pane in Focus, Grid and Columns. Switching to a manual setup pauses live updates. An open editor stays with its original slot until you finish or cancel.

### From game

1. Check the active species, level and trainer level at the top. The highlighted recommendation and the first row show the best projected farm for your current filters. A tie has no single winner.
2. Select **XP / h**, **Gold / h**, **Shiny / h** or **Balanced** and choose a region or **All maps**. **Unlocked only** uses trainer level and starts on. Turn it off to include higher-level hunts for planning. The list renders rows as you scroll.
3. Switch the Pokémon in the game or focus another slot. The list is replaced automatically. Updates run only when the advisor is open and the deck or advisor is active. Live results are excluded from saved files and cleared when the advisor closes or the profile navigates.

The deck reads the local catalogue and asks the loaded [game analyser](https://pokeidle.io/hunt-analyser.mjs) for its one-hit Pokémon XP and gold baseline with the bonuses it recognizes. The deck then models 32 successive single-target fights per opposing species. It uses move damage, cooldowns, type effectiveness, speed IV and the seasonal type. Additional hits slow the baseline. Mixed hunts are weighted by spawn points and time. [Community combat notes](https://github.com/PatrickKenji/BookIdle-releases/blob/main/docs/pokeidle-notes.md) informed the estimates.

- **Risk** approximates the percentage of full HP consumed per fight, assuming a counter on contact and every 1.4 seconds thereafter. A lethal matchup gets 100%. This is not a death probability. Lethal, immune or unresolved targets (over 128 hits) stay visible without a rank.
- **Shiny / h** estimates base shiny rolls that succeed per hour assuming one attempt per eligible kill, using the game's base chance. Outland contributes zero. The estimate excludes lures, pity, other boosts and the chance of completing a capture. See [shiny mechanics](https://pokeidle.blog.br/shiny-pokeidle/).
- These projections use average wild IVs and the analyser's travel and spawn pace. They do not model healing, area hits, group movement or every special bonus. Actual play and third-party simulators can produce different results.

The reader depends on the current game's module structure. A partial catalogue is flagged. If automatic data is unavailable, the advisor can compare **Map → List** previews as a fallback while the map stays open. Only visible targets with a complete pair of rates can be ranked there. **Reset list** clears those previews. The deck never selects an area or starts a hunt.

### Optional manual comparisons

**Estimates** and **Recorded runs** work offline. Use the pencil to name the current setup after a Pokémon, level or build. Use **+** to compare another setup separately.

1. Select **Estimates** for hourly rates or **Recorded runs** for totals and elapsed minutes. The two lists stay separate. Use a consistent type of XP and bonus configuration for each setup.
2. Select **Add hunt**. Enter the target Pokémon's name, map, XP and gold. Add kills, risk, shiny encounters and deaths when known. The map shortcuts include Kanto, Outland, Johto, Hoenn and Sinnoh. You can also enter another map name. A dash in the ranking means data is missing. A zero represents a known value.
3. Select **XP / h**, **Gold / h**, **Shiny / h** or **Balanced**. Select a map to limit the list or **All maps** to compare regions. Each map button shows its best eligible value under the current objective. The top row shows the leader and the margin over second place. A single eligible hunt and ties are labeled separately.
4. Use **Entries** to inspect submitted values or remove one. **Clear list** clears the current source across all maps after confirmation. Use **Zero deaths** for runs to require an explicit zero in every record for the hunt.

**Batch** accepts one entry per line without a header. Use semicolons or tabs. Use a decimal point or comma without thousands separators. XP, gold and kills accept K, M and B. Negative gold can represent a net loss.

| Source | Batch columns | Repeating a name on the same map |
| --- | --- | --- |
| Hourly estimates | `Hunt;Map;XP/h;Gold/h;Kills/h;Risk;Shiny/h` | A new estimate replaces the old one. Use each name and map pair once per batch. |
| Recorded runs | `Hunt;Map;Minutes;XP;Gold;Kills;Risk;Shinies;Deaths` | Totals are divided by total hours. Leave unknown fields empty. The final deaths column can be omitted. |

The shorter formats `Hunt;XP/h;Gold/h` and `Hunt;Minutes;XP;Gold;Deaths` still work. Previous snapshots load with the additional fields unknown. A manual save upgrades the selected file to format 2.

- **Shiny / h** ranks shiny encounters per hour. Enter an estimated rate directly or enter `1/N` as a known per-kill chance alongside kills per hour. The latter stores the result of dividing kills per hour by N. Recorded runs use actual shiny counts. Hunts with incomplete shiny data are excluded from this objective.
- **Risk** displays the percentage you provide. Repeated runs show the highest supplied risk. If any run lacks risk, kills or shiny count, that metric is unknown for the group. Deaths are tracked separately. The deck does not infer odds or risk from XP or deaths.
- **Balanced** averages XP and gold as percentages of the best positive rates. Nonpositive rates earn zero points and a metric without a positive leader is omitted. Map badges compare all regions on the same scale. Selecting a map recalculates the ranking within it.

**Portraits** are matched locally by name and form. The private development build uses the optional `artifacts/HuntPortraits.zip` prepared from [TheArtificial's Pokémon Icons](https://github.com/TheArtificial/pokemon-icons/tree/132142217e40990f694142d9efb28ecde1e2976e). This cache is outside Git and excluded from published output. Missing portraits use the deck icon. For additional artwork you have permission to use, place named PNGs such as `wormadam-trash.png` under `Portraits` beside the executable, up to 128 × 128 pixels and 64 KiB per file. Reopen the advisor to refresh the catalog.

Closing the advisor keeps manual changes in memory until you exit the deck. **Save slot** replaces one local JSON snapshot of the slot's submitted entries and setup names. Save again after later edits or removals. **Delete saved file** removes that snapshot after confirmation. Each slot supports up to 24 setups with 200 entries per list. See [local storage details](SECURITY.md#local-data-and-limitations).

## Third-party /hunt status

**Disabled. The deck does not install or bundle /hunt.** A static review of version 1.0.33 found automatic submission of eligible gameplay measurements to an external service in the Chromium code. The switches in Settings only remember interest in the extension. They have no effect on the independent advisor. Runtime compatibility remains untested. See the [compatibility and privacy review](docs/hunt-review.md).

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
- `ViewModels` handles account state, selection, layout rules and hunt comparisons.
- `Views` contains the XAML shell, reusable panes, hunt advisor, settings and charts.
- `Services` owns WebView2 lifecycles, navigation policy, JSON storage, hunt input and ranking, native audio and performance sampling.
- `tests/PokeIdleDeck.Tests` contains xUnit unit and desktop integration tests.
- [AGENTS.md](AGENTS.md) documents permanent maintenance conventions.
