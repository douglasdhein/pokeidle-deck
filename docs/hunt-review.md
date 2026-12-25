# /hunt for PokeIdle compatibility review

Reviewed on 2026-12-25. **Disabled. No version is installed.** This review covers public documentation and publisher disclosures. No extension code was downloaded, installed or run. The desktop app can remember preferences without granting an extension access to any profile.

## What the publisher discloses

The [Chrome Web Store listing](https://chromewebstore.google.com/detail/hunt-for-pokeidle/mhnplloljgchpfpcpbhmcokmnefodjnh) identifies Liang as the publisher of `mhnplloljgchpfpcpbhmcokmnefodjnh`. It listed version **1.0.33**, updated 2026-12-16, at review time. This is a fan project. The store version cannot establish which code is running locally.

The [publisher's privacy policy](https://docs.google.com/document/d/e/2PACX-1vSN0b2fCBRqKbfL9fOli4ZpmGTJ5e6ohZtwynfdx_18DjQuhzb_crTBDoJqEfyoJhbjvViuvr5IEH8G/pub), dated 2026-10-31, describes three behaviors.

- On `pokeidle.io`, read the selected Pokémon's stats, available hunts and encounter positions.
- Store map associations, kill rates and panel preferences in the game's local storage.
- On opening **Shiny WishList**, request a public list from `pokeidle-gg.pages.dev`. The publisher says this request excludes cookies and game data. The external connection itself would disclose network metadata to another host and falls outside the requested hunt recommendations.

These statements predate the listed build. Actual destinations and payloads remain unverified. A navigation allowlist alone cannot establish the behavior of extension scripts or workers.

## Why activation is blocked

The store listing provided no verifiable, publisher-authorized unpacked Chromium build or corresponding source for this review. The [Firefox listing](https://addons.mozilla.org/en-US/firefox/addon/hunt-for-pokeidle/) declares access to `pokeidle.io` and reserves all rights. It covers a different package. We did not use mirrors, copies from other decks or personal browser profiles.

Consequently the Chromium manifest version, host and optional permissions, content script scopes, background workers, dependencies, remote code, update behavior and access to sensitive page data remain unknown. No conclusion about compatibility with this exact version or its safety is possible.

## WebView2 feasibility

Microsoft documents a [bring-your-own extension model](https://github.com/MicrosoftEdge/WebView2Feedback/issues/3694) for WebView2. [AddBrowserExtensionAsync](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2profile.addbrowserextensionasync) needs a local unpacked directory with a manifest. Installation starts execution immediately and persists per profile. Review must precede installation.

With [AreBrowserExtensionsEnabled](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2environmentoptions.arebrowserextensionsenabled) set to `false`, WebView2 prevents new installations and keeps existing extensions unavailable. Keep this setting for every deck environment. An active environment cannot simply change this flag in place.

Retain WPF and WebView2. [Electron](https://www.electronjs.org/docs/latest/api/extensions) also requires an unpacked build and implements a subset of Chrome extension APIs. Changing frameworks would leave the authorization and audit gaps unresolved.

## Conditions for a future integration

1. Confirm the game rules and obtain a publisher-authorized build for this host. Record its source, license, version and file hashes. Repeat the review before any update.
2. Inspect the manifest, all code and dependencies. Reject access to credentials, game automation, request modification and unrelated network activity. Verify that only the requested recommendations are active.
3. Test the exact approved build in disposable profiles before any real sign-in. Verify isolation, restart behavior and the effect of each preference. Require fresh opt-in before first use.
4. Warn before a necessary page reload. Disable via [EnableAsync(false)](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2browserextension) on each affected profile, reload to remove any page-side effects and verify that activity has stopped. If verification fails, close affected views and restart with extensions disabled.
