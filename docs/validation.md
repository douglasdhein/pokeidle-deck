# Windows validation record

Run on 2026-12-25 for version 0.1.0. The test machine ran Windows x64 build 26300 with .NET SDK 11.0.101, .NET 10.0.16 Windows Desktop and Evergreen 159.0.4402.78 installed. The project targets .NET 10. The local release is framework-dependent, x64 and unsigned.

## Results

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
- The [extension review](hunt-review.md) could not establish a legitimate testable Chromium artifact. No version of /hunt ran, so its permissions, recommendations and disable/reload behavior remain unverified. The build keeps it blocked.
- The NuGet audit checks published advisories. It is not a full security examination of dependencies, Evergreen or the live game.
