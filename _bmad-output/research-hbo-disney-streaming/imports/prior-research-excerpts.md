# Import: excerpts from earlier research runs of this project (filed 2026-11-27)

These are earlier research artifacts with their own sources. They are imported as evidence with the source and access date of the original run. Each counts as one publisher.

## P1. research-browser-control-for-streaming-services (spike S1–S11 on UM760, 2026-10-12..14)

File: `_bmad-output/initiative-mediastation-mvp/research-browser-control-for-streaming-services/research-browser-control-for-streaming-services.md`, sources [44]–[48] (own measurement, `imports/spike-results-um760.md`).

- Netflix, Edge 155: PlayReady SL3000, H.264, ~7139 kb/s, 1080p. Chrome 155: Widevine L3, AV1, ~842 kb/s, 1080p. Chrome had access to PlayReady 3000 via `requestMediaKeySystemAccess`, but Netflix chose Widevine L3 in it. [44]
- Netflix did not react to a raw CDP client, `connectOverCDP` with `Runtime.enable`, or `playwright.launch()` with `webdriver=true`; a fixed `--remote-debugging-port` keeps `navigator.webdriver=false`. [44]
- Widevine CDM is in the browser install folder on Windows; an empty profile plays at once. [44]
- `--enable-spatial-navigation` traps focus on Netflix `/browse`; Back of the remote (`BrowserBack`) is handled by Edge before the page sees it and must be swallowed in Windows. [45]
- Untrusted keys fail only where the browser needs user activation (fullscreen) or runs a default action. [45]
- S12 (Prime Video, Max, Disney+) deferred; older claim "Disney+ 1080p only in Edge" from ResetEra ~2021 has low confidence ([41] there).

## P2. research-netflix-tos-risk (read 2026-11-07)

File: `_bmad-output/initiative-mediastation-mvp/research-netflix-tos-risk/research-netflix-tos-risk.md`, section 6 "Inne serwisy".

- HBO Max Terms of Use EMEA, "Updated as of 6 October 2025" (https://www.hbomax.com/terms-of-use/en-emea), Poland in §20.2(ii): §15.3(b) "use any data mining, robots, […] or other data gathering and extraction tools on the Platform"; §15.3(a) "modify […] or attempt to interfere with the operation of the Platform"; §9.6 "You will not attempt to prevent the display of advertisements or use any ad blocker technology […]".
- Disney Terms of Use US, "Last Updated: May 24, 2024" (https://disneytermsofuse.com/english/): §2.B(x) "access, monitor, copy or extract the Disney Products using a robot, spider, script, or other automated means […]"; §2.B(vi) "modify the Disney Products […]"; §2.B(ix) "bypass, modify, defeat, tamper with or circumvent any of the functions or protections". Subscriber Agreement EN and PL did not load.
- Pattern from precedents (Netflix): legal enforcement hit DRM circumvention and download tools (MPA DMCA 2021); UI modifications and navigation automation met technical reactions or none (Teleparty, Language Reactor).
- Recommendation R9: read the current Disney+ Subscriber Agreement PL/EU before S12; add a "do not touch ads" rule to the HBO Max driver.
