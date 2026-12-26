# /hunt for PokeIdle 1.0.33 — local extension audit

**Decision on 2026-12-25 — keep disabled.** The Chromium package includes a path for automatic uploads of gameplay measurements to a third party. This conflicts with the deck's local-only recommendations requirement. Loading the extension to see whether the upload succeeds would cross that boundary.

## Evidence and scope

The [Chrome Web Store listing](https://chromewebstore.google.com/detail/hunt-for-pokeidle/mhnplloljgchpfpcpbhmcokmnefodjnh) identified Liang, extension ID `mhnplloljgchpfpcpbhmcokmnefodjnh`, version 1.0.33, updated 2026-12-16. The standard Chrome directory was unavailable. This review covers two existing installations of that Chrome Web Store extension, in Brave and Microsoft Edge. Their version folders were both named `1.0.33_0`. It does not establish the status of a separate Google Chrome installation or whether either browser actually ran this version.

- All 22 relative paths and SHA-256 values matched between installations. See the [file inventory](hunt-1.0.33.sha256). It includes two browser metadata files, four icons, the manifest, 14 JavaScript files and one stylesheet. No extension files are redistributed.
- The ID derived from the manifest's public key matched the listing. The local verified-contents metadata declared the same ID and version. Recomputing the 296 SHA-256 blocks for 19 assets in the Edge copy matched the browser's local computed-hashes metadata. These are consistency checks. The store signature and upstream build were not independently verified.
- All 15 files in the source directory are declared in the manifest. The 14 scripts passed syntax-only parsing with Node.js. Review included inventory and static searches across the assets, followed by manual tracing of data access, storage, network and event handling. This is a targeted review, not a proof of every branch or dependency.
- No browser state, saved credentials, website content, game traffic or server logs were inspected. No extension code was installed, executed, modified or sent to an external scanner. The audit did not contact the endpoints listed below. Actual transmission, receipt, retention and past activity remain unknown.

## Findings

### High — automatic contribution of gameplay measurements

The measurement path operates independently of opening the recommendations panel or WishList. It can run without a new click. No user opt-in or collection switch was found in the reviewed Chromium code.

| Stage | Evidence in the installed package | Behavior |
| --- | --- | --- |
| Capability | `src/medidas-ponte.js:17–21,25–35` | The bridge uses the extension runtime URL to allow submissions in non-Firefox environments when the API is available. It reports this capability even when fetching aggregate data fails. |
| Background lookup | `src/medidas.js:42–78` | With missing or stale data, a lookup is scheduled about eight seconds after script startup. The script checks hourly, caches successful results for about a day and retries failures after about six hours. |
| Sampling | `src/geo.js:54–105,112–130,145–164`, `src/ui.js:754–807` | Field events can trigger a measurement after ten minutes. Ending a hunt, changing the active Pokémon or leaving the page can trigger it after five minutes. Wave counts, stable conditions, kills and other checks must qualify. |
| Submission decision | `src/medidas.js:107–130` | The code checks collection capability, minimum duration, nonzero measurements, version format and prior submissions. It skips sufficiently sampled combinations when aggregate data is available. It records an attempt per hunt per Brasília day in origin storage before dispatch. Separate profiles have separate storage. |
| Transmission | `src/medidas-ponte.js:38–53` | Sends a JSON-formatted text body with a field allowlist and a 1,500-character limit. The request sets `credentials: omit` and `keepalive: true`, so leaving the page may not stop a pending upload. |

The normal upload includes schema, game and extension versions, hunt identifier, map, wave size, extra spawns, kills per hour, duration, one-hit status, bike and attack characteristics. The reviewed payload has no explicit nickname, account ID, Pokémon ID, password, token or cookie field. The remote service can still receive network metadata such as the source IP. The review cannot guarantee anonymity.

The [store description](https://chromewebstore.google.com/detail/hunt-for-pokeidle/mhnplloljgchpfpcpbhmcokmnefodjnh) describes local processing. The [linked privacy policy](https://docs.google.com/document/d/e/2PACX-1vSN0b2fCBRqKbfL9fOli4ZpmGTJ5e6ohZtwynfdx_18DjQuhzb_crTBDoJqEfyoJhbjvViuvr5IEH8G/pub), dated 2026-10-31, describes the optional WishList request and says measurements stay local. Neither reviewed disclosure explains this automatic contribution path. The policy predates the installed build. This discrepancy warrants clarification from the publisher and does not establish malicious intent.

### High — the page integration sees more than the selected Pokémon

- `manifest.json:2–15,24–27` declares Manifest V3. All three groups match `https://pokeidle.io/*`, including the sign-in path. Twelve scripts start in the page's MAIN world at document start, with a separate stylesheet. Two scripts run at document idle in the default isolated world. No separate permissions, optional permissions, host permissions, background worker, action popup or native messaging configuration were declared. [Content script matches](https://developer.chrome.com/docs/extensions/reference/manifest/content-scripts) still grant significant access to matching pages.
- `src/hook.js:14–32,50–92` replaces the page's WebSocket constructor with a wrapper. It attaches an incoming message listener for the same host and processes welcome, state and field updates. It retains the latest welcome and state in the page context. `src/jogo-bundle.js:19619–19648` reconstructs state including the collection and Pokédex. No outgoing WebSocket commands or changes to game message payloads were identified.
- The isolated scripts communicate via page messages. Message checks and field filtering do not constitute user consent. The deck's navigation policy and disabled native host bridge do not control these JavaScript requests. [Cross-origin rules](https://developer.chrome.com/docs/extensions/develop/concepts/network-requests) can limit access to responses. A [simple fetch request](https://developer.mozilla.org/en-US/docs/Web/API/Fetch_API/Using_Fetch#making_cross-origin_requests) can still reach a server even when the response cannot be read.

### Additional storage, content and dependencies

- `src/geo.js:26–43,93–130` uses game-origin local storage for map associations, timestamps, waves and counters keyed by Pokémon ID. Measurements, daily submission markers, panel preferences, Prey preferences and announcement state also use local storage. The scripts remove some older extension keys. This describes the code only. No storage values were read.
- `src/boot.js:1–15` and `src/jogo-bundle.js:1–19653` register bundled modules. The bundle contains 39 distinct game module path labels. `src/ritmo.js` supplies a static dataset. `src/engine.js:392–448` can use downloaded collective measurements in rankings. There is no independent verification of formula accuracy, source equivalence, licenses or permission to reuse these modules.
- `src/prey.js:16–19,199–256` adds enabled-by-default recommendations to Prey and observes DOM changes. `src/presente.js` and `src/presente-arte.js` implement a message panel and embedded art. `src/ui.js` includes WishList and support UI. These features exceed the requested recommendation-only scope.
- No explicit password collection, cookie API reads, token extraction, automatic hunt switches or purchases, remote JavaScript imports or dynamic code evaluation were identified in the reviewed paths. This is not a safety certification.

## Destination inventory

| Destination | Purpose and trigger | Evidence |
| --- | --- | --- |
| `api.hunt-medidas.workers.dev/v1/medianas` | Automatic GET for collective statistics. Credentials omitted. | `medidas-ponte.js:17–35` |
| `api.hunt-medidas.workers.dev/v1/sessao` | Conditional automatic POST of hunt measurements. Credentials omitted. | `medidas-ponte.js:38–53` |
| `pokeidleguide.io/api/wishlist`, then `pokeidle-gg.pages.dev/api/wishlist` | WishList lookup and fallback. Normally triggered through panel interaction. Credentials omitted. | `wishlist-ponte.js:8–24`, `ui.js:540–559,702–703` |
| `pokeidle.io` | Same-origin GETs for five JSON catalogs and sprite metadata. Browser defaults apply. Sprite images use URLs supplied in the response. Actual image destinations were not observed. | `game.js:11–18,57–69,119–139`, `ui.js:481–508,798–801` |
| `pokeidleguide.io`, `livepix.gg` | User-facing links. A link alone does not establish an automatic request. | `ui.js:20–21,236–243,614` |
| `clients2.google.com/service/update2/crx` | Browser extension update metadata. The deck has no updater for this package. | `manifest.json:26` |

## WebView2 assessment

**Runtime compatibility remains unverified.** In-page UI avoids dependence on an extension toolbar. The isolated scripts use `chrome.runtime.getManifest` and `getURL`, documented [content script APIs](https://developer.chrome.com/docs/extensions/develop/concepts/content-scripts). Manifest support alone does not demonstrate correct execution in WebView2.

[Microsoft's WebView2 extension API](https://learn.microsoft.com/en-us/microsoft-edge/webview2/reference/win32/icorewebview2profile7?view=webview2-1.0.4258.31) starts an extension immediately on installation and persists it in the profile. It loads files from the original directory. Reserved names starting with an underscore can cause `E_ACCESSDENIED`. Both installations include `_metadata`. No browser directory should be modified, or used as a mutable source for the deck.

The deck sets `AreBrowserExtensionsEnabled = false` in `src/PokeIdleDeck/Services/BrowserSession.cs`. Preferences alone cannot enable code. Switching frameworks would not remove the upload logic.

## Conditions for reconsideration

1. Obtain a publisher-authorized, versioned Chromium package for use in this host, limited to hunt recommendations. Require no automatic uploads or unrelated external requests, including on page exit. Ask the publisher to reconcile the disclosures.
2. Recheck file hashes, source, dependencies, permissions, data minimization and game rules for that exact build. Never import changes automatically or redistribute proprietary files.
3. Obtain fresh owner consent before installation. Use disposable profiles without real accounts. Validate the exact runtime, UI, isolation, restart behavior and absence of unexpected traffic.
4. Verify disablement per profile and globally. Warn before reloading. The WebSocket wrapper, event listeners and timers can survive in an already loaded document. Verify removal on a fresh document and after restart. Keep support disabled if shutdown cannot be established.
