# Windows validation record

Run on 2026-12-25 for version 0.1.0. The test machine ran Windows x64 build 26300 with .NET SDK 11.0.101, .NET 10.0.16 Windows Desktop and Evergreen 159.0.4402.78 installed. The project targets .NET 10. The local release is framework-dependent, x64 and unsigned.

## Focused vote countdown on 2026-12-27

The WebView2 test used a synthetic module with a vote button and no open modal. It checked elapsed time, a new cooldown, availability, disabled voting, invalid data, an unrelated getter, an uninvoked handler and rejection of the wrong origin. The visible fallback used synthetic English and Portuguese timer labels. The desktop test switched between two distinct deadlines, toggled languages and full screen, checked the 860-pixel window with the monitor hidden and verified the badge stayed hidden in Grid and Columns. Unit tests cover clock drift between ticks, reloads and discarded late results.

No authenticated game session or real vote was used. Availability depends on the data loaded by the game and its current module structure. The visible fallback has the precision of the game's displayed time.

## Window restoration and focused hunts on 2026-12-26

The desktop test closed and reopened the main window with a temporary settings file and no active accounts. It checked normal position and size, reopening maximized, restoring the previous rectangle, re-entering F11, leaving F11 for the previous maximized state, and closing while minimized. Unit tests cover older settings, malformed bounds, a negative desktop origin and a disconnected monitor. Mixed-DPI displays and physically unplugging a monitor were not tested.

The advisor no longer offers an account selector. The desktop test verified the read-only account name on initial open and when moving between deck panes. It also checked that a draft stayed with its original slot during a focus change. The automatic ranking preview used synthetic data.

## Maximized window on 2026-12-26

On a 1920 × 1080 primary display the Windows work area was 1920 × 1032. Before the fix the performance bar ended at y = 1082, 50 pixels beyond the work area. The regression test checks the toolbar and footer in screen coordinates against the Windows work area, including after returning from F11. It also checks the full monitor bounds in F11 and the original window size after restoring.

All 281 tests passed in Release with the desktop test enabled. Three disposable profiles were open in Focus. The same visible WebView2 stayed above the compact and expanded performance bar throughout the transitions. The WPF previews exclude native web content. Other monitors, DPI changes and other taskbar positions were not exercised on this machine.

## Hunt advisor update on 2026-12-26

The Windows x64 Release build completed with zero errors and zero warnings. The default suite passed 280 tests and skipped the opt-in desktop test. The opt-in suite passed all 281 tests. The current executable is under `src\PokeIdleDeck\bin\Release\net10.0-windows\win-x64`. The previous packaged build predates the advisor.

The advisor tests cover time weighting, relative scores, ties, net losses, kill rates, optional risk, shiny counts and per-kill odds. They also check separate map identities, missing data, invalid batches, slot isolation, version 1 snapshot compatibility, atomic replacement and deletion. The desktop test opened **Hunts** with all browser panes closed, entered synthetic data, compared four goals, selected a map, filtered runs, changed setups and slots, saved to a temporary directory and reopened the advisor. It then exercised all four public game pages with fresh profiles. No real accounts were used.

The optional artwork pack contained 761 PNGs including alternate forms. A separate WPF decode check accepted all 761. Tests cover fallback behavior, name variants, rejected paths and malformed or oversized images. The desktop run included the local pack. The rendered controls were reviewed in XP and shiny rankings, in the entry form and at minimum window width for recorded runs.

The automatic reader was tested in a disposable Evergreen WebView2 with developer UI and host messaging disabled. An isolated ES module on about:blank supplied synthetic active cards, a team, combat inputs and a catalogue. The unmodified origin gate rejected this page. A test adapter substituted the fixture origin only for this isolated view. With no map open, changing the active team member from Blastoise to Arcanine changed the XP leader from Growlithe to Chikorita. The test checked that the card was never clicked, an unrelated getter never ran, and removing the active handler produced no result. An expanded catalogue returned all 1,049 synthetic hunts. Delayed responses were rejected at each read stage in unit tests.

A separate WPF check invoked **Hunts** with an existing manual tab, verified the active name, filtered 1,049 synthetic rows down to 511 by trainer level and checked that offscreen rows were virtualized. The local forecast tests cover type-dependent damage inputs, cooldown carry-over, attack intervals, exposure to counterattacks, immune and lethal matchups, different spawn weights and shiny eligibility. None of these fixtures supply production values.

The fallback reader was exercised in a disposable WebView2 against synthetic map and list panels based on the owner's screenshots. Tests checked the app route guard, visible rows, clipping, repeated filter labels, Portuguese number formats, separate trainer and Pokémon XP, missing rates, map filters and session isolation. A WPF focus event on a second pane switched the advisor without changing the deck layout. A pending edit stayed with the original slot. Closing the advisor cleared live rows. The compact window rendered at 540 device-independent pixels wide.

No authenticated game session was inspected. The signed-in client's module bindings, actual hunt catalogue and account-specific rates remain unverified. The local simulation is an estimate and cannot reproduce every boost, healing or multi-target effect. The tests cannot establish a globally optimal hunt or measure network traffic from the game, browser or operating system.

## Initial results on 2026-12-25

| Check | Outcome |
| --- | --- |
| NuGet restore | Succeeded against nuget.org, including a second restore in locked mode |
| Dependency audit | No known vulnerabilities reported for either project including transitives at check time |
| Release build | Succeeded with zero warnings and zero errors |
| Default xUnit run | 74 passed, one optional desktop test skipped |
| Opt-in xUnit run | 75 passed, zero skipped or failed |
| Local publish | Generated win-x64 executable, loader, managed dependencies and WebView2 notices |
| Executable startup | The published executable started, created its first regular slot in LocalApplicationData, responded and closed normally with exit code 0. No credentials were supplied. |

The ordinary tests cover host and frame navigation policy, malformed or oversized settings, schema and file replacement, startup modes, slot boundaries, label changes, zoom, mute, selection, layout coverage, CPU math, process churn and Windows counter reads. Audio enumeration was checked with absent process IDs to avoid touching unrelated sessions.

The opt-in desktop test uses WPF and real Evergreen instances in a temporary directory. It opened four public game pages with separate user data paths and disjoint process lists. It checked navigation completion, WebView2 security settings, absence of third-party extensions, native mute, independent zoom, process accounting, the three layout modes, full-screen entry and exit, reload, clearing a closed slot, clearing a hidden open slot and reopening. Closing and recreating the shell restored three open slots on their original paths in Focus. Closing during initialization left no attached control. The test also rendered the WPF controls for visual review. It did not read cookies, storage, credentials or the page DOM.

## Issues found during testing

- Evergreen enumerated its built-in clipboard and PDF components even with browser extension support off. The test accepts only the two observed Microsoft component IDs. A future runtime change can require another review.
- Starting in Focus initially left hidden browsers waiting for WPF layout. Hidden panes now participate in layout without being displayed. The extended suite passed after the fix, including cleanup of a slot that had never been visible.
- The pane zoom button initially omitted the percent sign. The corrected control binds a text element directly.
- A damaged settings file is preserved when the recovered workspace is closed without making edits.

## Remaining checks

- Login, two-factor authentication, CAPTCHA completion, authenticated session retention and actual in-game actions need the account owner's manual checks. No real accounts were used. HTTP success cannot prove that the entire game is playable or that anti-bot challenges will accept an embedded browser.
- Actual audible volume balance across game streams, drivers, virtual audio devices and exclusive outputs was not verified. Native mute state was tested. The meter reports aggregate process counters, not exact private memory or per-account performance.
- Verify the shortcut with keyboard focus inside the game, multi-monitor switching at mixed DPI and sustained use with four authenticated accounts on the owner's hardware. The full-screen buttons were exercised programmatically.
- The [static review](hunt-review.md) identified external uploads in /hunt 1.0.33. Its runtime behavior in WebView2 remains unverified. The build keeps the extension blocked.
- The NuGet audit checks published advisories. It is not a full security examination of dependencies, Evergreen or the live game.
