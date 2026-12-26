# Working on pokeidle-deck

## Product boundaries

- Keep this a user-controlled Windows x64 desktop host for the public [PokeIdle app](https://pokeidle.io/app). Follow the [current rules](https://pokeidle.io/terms). Retain the hard maximum of four fixed slots and one running deck per local settings folder.
- Keep code, identifiers, UI, documentation, tests, files and Conventional Commits in English. Communicate with the owner in Portuguese.
- Never sign in with real accounts during testing. Never request secrets. Do not read passwords, cookies, tokens, session storage, page contents or authentication traffic. The owner-approved exception covers only local read-only hunt information in the focused slot while the live advisor is open. This includes the active Pokémon, its battle stats and moves, levels, applicable bonuses, catalogue and combat rules already in game memory, plus the visible map list and Hunt Analyser. See SECURITY.md. Keep the results in memory. Never inspect login, chat, unrelated state or traffic, drive the game, or transmit any data. Never add automation, network modification, anti-bot workarounds, analytics, proxies, a backend or custom sign-in.
- Require explicit owner approval for distribution, publishing, major architecture changes or security trade-offs. Do not commit settings, profiles, screenshots of accounts, build output or machine-specific paths.

## Engineering conventions

- Use .NET 10, WPF, XAML, native Windows APIs, the official Evergreen WebView2 SDK and xUnit. Keep dependencies minimal, stable, pinned and audited. Commit both NuGet lock files. Use the solution and commands in README.md.
- Keep observable preferences in Models, UI state in ViewModels, native and persistence code in Services, and WPF lifecycle and visual behavior in Views. Keep business rules testable without the browser.
- Each account has its own persistent WebView2 user data folder under LocalApplicationData. Never derive paths from account labels. Keep the same control alive across layout changes. Access WebView2 on the dispatcher, dispose it when closing, and never force-kill browser processes.
- Fail closed on navigation, pop-ups, permissions, certificates, downloads and browser-to-host access. Keep browser extensions off. Do not load /hunt without legitimate authorization, a documented version-specific audit, compatibility and shutdown tests and fresh user consent. See docs/hunt-review.md.
- Use only exact process IDs reported by this deck's WebView2 environments. Deduplicate aggregate counters and skip shared audio sessions. Avoid per-account metrics. Do not log URLs, page data or exception details that could expose user information.
- Run the local test suite for changes. For browser lifecycle or UI changes, also run the opt-in disposable-profile smoke test when Windows, WebView2 and network access are available. Document gaps and unverified behavior. Review git status and the staged files before committing.
