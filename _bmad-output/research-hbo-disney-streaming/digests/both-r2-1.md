# Digest: HBO Max + Disney+, round 2, researcher 1 (accessed 2026-11-27)

17 tool calls. web.archive.org not fetchable; GitHub API 403; help centers JS-rendered (empty body).

## A. Resolution
| # | Claim | Source | Publisher | Pub | Conf | Class |
|---|---|---|---|---|---|---|
| R1 | HBO Max help: "the highest resolution supported at HBOMax.com is 720p"; clipping above 720p; recommends Chrome, Firefox, Edge; no Edge > Chrome statement. Seen in snippets of 14 regional copies (us-en, vn-en, nz-en, ch-en, ...) | https://help.hbomax.com/US-en/answer/detail/000002521 | WBD / HBO Max Help | n/s (footer ©2026) | medium (snippets only, one publisher) | versions |
| R2 | Disney+: "4K streaming is not available on computer browsers, which are limited to 720p HD", citing the official "data usage and streaming quality" page dated 2026-06-29; no Edge/Chrome split; explains Widevine L1/L3 | https://www.starryhope.com/chromebooks/netflix-chromebook-streaming-caps/ | StarryHope | 2026-07-19 | medium-high (secondary quoting primary) | versions |
| R3 | Disney+ 1080p in Edge: conflicting. WindowsReport: Edge "supports complete HD" via PlayReady; Reddit 2025-01-22 one user 1080p in Edge on Win11, another "only 720p on Windows… doesn't matter what browser"; Windows app is a browser wrapper capped at 720p | https://windowsreport.com/best-browser-disney-plus/ ; https://reddit.birdcat.cafe/r/DisneyPlus/comments/1i7nbfl/ ; https://windowsreport.com/disney-plus-is-coming-to-windows-11-and-microsoft-store-soon/ | WindowsReport; Reddit mirror | 2025-01-22 (Reddit) | low | versions |

## B. DOM selectors in public code
| # | Claim | Source | Publisher | Pub | Conf | Class |
|---|---|---|---|---|---|---|
| R4 | Firefox Disney+ PiP wrapper: custom element `disney-web-player` (`video.closest("disney-web-player")`), `toggle-mute-button`, captions `.TimedTextOverlay`, `.hive-subtitle-renderer-line` (US), `.shaka-text-container span` (non-US); uses Firefox-only `.wrappedJSObject`; no shadowRoot | https://raw.githubusercontent.com/mozilla-firefox/firefox/main/browser/extensions/pictureinpicture/video-wrappers/disneyplus.js | Mozilla | last commit 2026-03-02 (Bug 2013700 "so all controls work"); earlier 2025-04-09 (Bug 1958974) | high | pattern |
| R5 | Firefox HBO Max PiP wrapper: only `[data-testid="CueBoxContainer"]`; no aria, no shadow DOM; last-change date not found | https://raw.githubusercontent.com/mozilla-firefox/firefox/main/browser/extensions/pictureinpicture/video-wrappers/hbomax.js | Mozilla | n/f | high (selector) | pattern |
| R6 | Stream-Assistant v3.3.3: only generic selectors (`video`, `button[aria-label="Skip intro"]`, `.skip-button`, `[role="button"]`, `[role="slider"]`); HBO-specific only a `play.hbomax.com` check in `f` handler | https://raw.githubusercontent.com/CHJ85/Stream-Assistant/main/main.user.js | CHJ85 | n/f | high | pattern |
| R7 | onikienko/disney-plus-ratings-extension archived 2025-12-16 (author cannot keep it updated) | https://github.com/onikienko/disney-plus-ratings-extension | GitHub | 2025-12-16 | high | ecosystem |
| R8 | HBO Max AutoSkip last updated 2023-05 (historical); HBOmax Skipper, Skippr click skip buttons, selectors not stated | https://addons.mozilla.org/addon/hbo-max-autoskip/ ; https://chromewebstore.google.com/detail/hflphhgpnocilfmkbjpibljgmibjfaej ; https://addons.mozilla.org/addon/skippr/ | AMO / CWS | 2023-05 | medium | ecosystem |

## C. Automation
One search: no 2025–2026 report of either service detecting or rejecting CDP/Playwright/Puppeteer/Selenium. Results only general playback troubleshooting (e.g. https://bugzilla.mozilla.org/show_bug.cgi?id=1762507, historical).

## Looked for, not found
Readable official Disney+ quality page; readable HBO help body or archive snapshot; any 2025–2026 source for HBO Max 1080p in Edge or Chrome; official PlayReady/Widevine level statements; hbomax.js date; AutoSkip/Skipper source; Language Reactor/Teleparty notes (not searched); HBO player-control selectors beyond captions; shadow DOM use; anti-automation reports.
