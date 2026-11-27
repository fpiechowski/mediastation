# Digest: HBO Max, round 1, researcher 1 (accessed 2026-11-27)

19 tool calls, no live browser, no login. help.hbomax.com and hbomax.com/terms-of-use are client-rendered: WebFetch returned only chrome/footers, so several official claims are search-engine indexed extracts, not full reads.

| # | Claim | Source | Publisher | Pub | Conf | Class |
|---|---|---|---|---|---|---|
| H1 | "The highest resolution supported at HBOMax.com is 720p"; above 720p video "might not play in full screen or may be clipped" | https://help.hbomax.com/us-en/Answer/Detail/000002521 (indexed extract) | HBO Max Help | undated | medium | versions |
| H2 | Recommends latest Chrome, Firefox or Edge on Windows; no per-browser resolution ceiling stated | same | HBO Max Help | undated | medium | versions |
| H3 | 4K UHD HDR10/Dolby Vision: select titles, select devices (TVs, sticks, consoles listed, not browsers), Premium plan, 25 Mbps min; resolution not selectable | https://help.hbomax.com/us-en/answer/Detail/000002523 (indexed) | HBO Max Help | undated | medium | versions |
| H4 | Users report 720p in Chrome; suggest Edge for >720p; unconfirmed | https://extpose.com/ext/mhhjhenlaboidpdhhjhhboeinokpohpl | Extpose | undated | low | versions |
| H5 | 2020: Edge at 720p until HW acceleration on (Edge in general; historical) | https://learn.microsoft.com/en-us/answers/a/2422741 | Microsoft Q&A | 2020 | low | versions |
| H6 | Secondary page quotes HBO Max: computer browsers not supported 4K devices | https://help.clearplay.com/docs/how-do-i-get-4k-resolution | ClearPlay | undated | low | versions |
| H7 | Official player keys: Space or P pauses and shows controls; then Tab or arrow keys move between controls; Esc closes controls, second Esc exits player | https://help.hbomax.com/cz-en/Answer/Detail/000001154 (indexed; direct 404) | HBO Max Help | undated | medium | pattern |
| H8 | Built-in F for fullscreen; extensions add arrow seek/volume (native likely lacks) | https://chromewebstore.google.com/detail/hoojchigglbjpglngfnhbdfnfhiddnno | Chrome Web Store | undated | low | pattern |
| H9 | SPA: "they use PushState and the pages never reload" | https://greasyfork.org/discussions/development/123273-script-works-only-on-chrome-console | Greasy Fork | undated | low | pattern |
| H10 | With "HBO Max Extended", "every key press is read twice by Max": player listens to keys globally | https://chrome.google.com/webstore/detail/hbo-max-extended-tools-to/pbgnkecgdngdnlepfhmejeedabnaemhf | Chrome Web Store | undated | low | pattern |
| H11 | Firefox HBO Max wrapper broke: "HBO Max changed their player and some urls" | https://bugzilla.mozilla.org/show_bug.cgi?id=1798963 | Mozilla Bugzilla | 2022 | medium | pattern |
| H12 | Maintained click-driving extensions exist: AutoSkip (Skip/Next; added max.com), Stream Assistant userscript (shortcuts, blocks most ads) | https://addons.mozilla.org/addon/hbo-max-autoskip/ ; https://github.com/CHJ85/Stream-Assistant | Mozilla AMO; GitHub | undated | medium | ecosystem |
| H13 | Sign-in at HBOMax.com/login; "sometimes we'll ask you to solve a puzzle" (challenge, vendor not named) | https://help.hbomax.com/signin (indexed) | HBO Max Help | undated | medium | pattern |
| H14 | www.hbomax.com on ~181 Akamai IPs (CDN; not proof of Bot Manager) | https://www.netify.ai/resources/hostnames/www.hbomax.com | Netify | undated | medium | ecosystem |
| H15 | Help center: disable ad blockers and extensions when playback fails | help.hbomax.com 000002521 (indexed) | HBO Max Help | undated | medium | ToS |
| H16 | Ad tier: in-stream ads; Standard and Premium without ads | https://adguard.com/en/blog/ai-casino-ads-hbo-streaming.html ; https://help.hbomax.com/gb/Answer/Detail/000002520 | AdGuard; HBO Max Help | 2025–26 | medium | pattern |
| H17 | Password-sharing enforcement "aggressive" from 2025-09 in US, extra member ~$7.99; WBD Q4 2025 call: global in 2026 | https://fortune.com/2025/08/08/hbo-max-password-sharing-crackdown/ ; https://heise.de/-11192148 ; https://www.thewrap.com/?p=7965381 | Fortune; heise; TheWrap | 2025-08..2026 | high | pattern |
| H18 | Teleparty works with HBO Max; party link lands on profile picker then home | https://windowsreport.com/hbo-max-teleparty-not-working/ | Windows Report | undated | low | ecosystem |
| H19 | PL ToS page exists: hbomax.com/terms-of-use/pl-emea (©2026 WarnerMedia Direct, LLC); text not retrieved | https://www.hbomax.com/terms-of-use/pl-emea | WBD | 2026 | high (exists) | ToS |
| H20 | 2023: HBO Max video crashed in Edge, worked in Chrome (historical) | https://techcommunity.microsoft.com/t5/discussions/microsoft-edge-with-hbo-playback-issues/td-p/3778652 | MS Tech Community | 2023 | low | versions |

## Leads
- Read help 000002521, 000002523, 000001154 with a JS-rendering fetcher; confirm 720p line.
- Text of /terms-of-use/pl-emea (automation, §9.6 ads, termination) with date.
- Selectors in CHJ85/Stream-Assistant main.user.js and AutoSkip source (MPL-2.0).
- Household verification for PL/EMEA 2026.

## Looked for, not found
- Official per-browser limits, Widevine/PlayReady level, HDCP, Atmos in browser; PL-specific resolution.
- Any 2024–2026 report of blocking CDP, --remote-debugging-port, Puppeteer/Playwright/Selenium, headless, navigator.webdriver ("HBO Max puppeteer selenium blocked": only generic guides).
- Named anti-bot vendor on login. Enforcement against extensions. A 10-foot/TV mode by URL or UA. Back/history behaviour. 2025–2026 web redesign coverage. Primary source on Max -> HBO Max rebrand.
