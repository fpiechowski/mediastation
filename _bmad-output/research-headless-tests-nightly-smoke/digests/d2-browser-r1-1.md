# Digest D2a: headless Edge/Chromium, WebView2, Playwright, throttling (round 1, accessed 2026-11-27)

18 tool calls, about 12 distinct sources.

## Claims

- New headless shares code with Chrome. Since Chrome 112 it "creates, but doesn't display, any platform windows", and "All other functions, existing and future, are available with no limitations". The article does not mention media, DRM, GPU, focus or input. Source: https://developer.chrome.com/docs/chromium/headless. Chrome for Developers, undated. High that the doc says this; low for DRM. Class: capability.
- Since Chrome 132.0.6793.0, `--headless` starts new headless, and old headless is only the separate binary `chrome-headless-shell`. Since January 2025 (Chrome 132), `--headless=new` is "Unnecessary". Sources: the same article; https://raw.githubusercontent.com/GoogleChrome/chrome-launcher/HEAD/docs/chrome-flags-for-tools.md. High. Class: version-compat.
- A Cypress issue says "Chrome --headless doesn't support Widevine". This evidence is older than new headless. Source: https://lightrun.com/answers/cypress-io-cypress-provided-chrome-browser-does-not-support-drm-widevine (Lightrun mirror of the Cypress issue). Low for new headless. Class: limitation.
- Old headless "pretends all tabs are visible". New headless does not. `Browser.setWindowBounds` can minimize or maximize the window. Source: https://groups.google.com/a/chromium.org/g/devtools-dev/c/vAV3alb3QZ4 (devtools-dev, 2023-09-27). Medium. Class: limitation.
- `Emulation.setFocusEmulationEnabled` simulates "a focused and active page" (experimental). The Chromium test helper `ScopedPageFocusOverride` uses it so that `Document::hasFocus()` is true. Sources: https://chromedevtools.github.io/devtools-protocol/tot/Emulation; https://chromium.googlesource.com/chromium/src/+/cff8ad5/content/public/test/scoped_page_focus_override.cc. Medium (search summary). Class: pattern.
- `--autoplay-policy=no-user-gesture-required` turns on autoplay. Source: the chrome-launcher flags doc. High. Class: capability.
- Playwright attaches to WebView2 over CDP: set `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9222`, then call `chromium.connectOverCDP`. Each worker needs its own port and its own `WEBVIEW2_USER_DATA_FOLDER`. Source: https://playwright.dev/docs/webview2. Playwright, undated. High. Class: capability.
- For UWP and WinUI 2, WebView2 remote debugging goes through Device Portal and `edge://inspect`. Source: https://learn.microsoft.com/en-us/microsoft-edge/webview2/how-to/remote-debugging-desktop. Microsoft Learn, updated 2026-09-02. High. Class: capability.
- When `IsVisible=false`, the WebView is "not rendered". Chromium then "throttles activities on the page like animations and some tasks are run less frequently". Source: https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2controller.isvisible. Microsoft Learn, updated 2026-11-21. High. Class: limitation.
- `CoreWebView2CompositionController` (visual hosting) still needs a parent HWND, and `HWND_MESSAGE` is not valid. The host must forward input itself. Source: https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2compositioncontroller. Medium (search summary). Class: limitation.
- The Teams WebView2 client "does support Widevine out of the box". I found no official page on PlayReady in WebView2. Source: https://github.com/microsoft/live-share-sdk/issues/14. Microsoft GitHub, undated. Medium. Class: capability.
- Playwright has the Edge channels `msedge`, `msedge-beta`, `msedge-dev` and `msedge-canary`. Enterprise policies can block control. Source: https://playwright.dev/docs/browsers. High. Class: version-compat.
- Playwright's default headless uses "chromium headless shell". `channel: 'chromium'` opts in to new headless, and "expect different behavior in some cases". Bundled Chromium has fewer codecs than branded Edge. Source: https://playwright.dev/docs/browsers. High. Class: limitation.
- `connectOverCDP` has "significantly lower fidelity than the Playwright protocol connection". Source: https://playwright.dev/docs/api/class-browsertype. High. Class: limitation.
- HAR: `routeFromHAR(path, {update})` records with `update: true` and replays without it. URL and method must match, and POST bodies must match. WebSockets go through `routeWebSocket()`. Source: https://playwright.dev/docs/mock. High. Class: capability.
- Playwright 1.65 ships Chromium 158.0.8127.18 and is tested against Edge 156 stable. Version 1.63 added aria and screen snapshots to traces. Source: https://playwright.dev/docs/release-notes. Medium (page read only in part). Class: version-compat.
- Throttling flags:
  - `--disable-background-timer-throttling` stops timer throttling;
  - `--disable-backgrounding-occluded-windows` stops Chrome from treating a covered window as backgrounded;
  - `--disable-renderer-backgrounding` changes only the process priority;
  - `--disable-features=CalculateNativeWinOcclusion` turns off occlusion calculation on Windows.

  Source: the chrome-launcher flags doc. High. Class: pattern.
- Since Chrome 57, background tabs get a timer budget after 10 s, and `requestAnimationFrame` is not called in a background tab. Pages that play audio are exempt. Source: https://developer.chrome.com/blog/background_tabs. Undated. Medium for current behaviour. Class: limitation.

## Leads

- Test on the machine: `requestMediaKeySystemAccess` for Widevine and PlayReady in branded Edge with `--headless`.
- PlayReady SL3000 is probably not available without a GPU path. This is an inference, not verified.
- Focus emulation plus a window placed off-screen plus the throttling flags.

## Searched for and not found

- An official statement on EME, Widevine or PlayReady in new headless.
- An official Edge headless page.
- GPU behaviour in headless.
- `Input.dispatchKeyEvent` and `:focus-visible` behaviour in headless.
- An official WebView2 page on DRM.
- The release date of Playwright 1.65.
