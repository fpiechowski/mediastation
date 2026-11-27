# Digest: Disney+, round 1, researcher 1 (accessed 2026-11-27)

20 tool calls, no live browser, no login. help.disneyplus.com and the Subscriber Agreement are JS-rendered: some text is from search snippets only.

| # | Claim | Source | Publisher | Pub | Conf | Class |
|---|---|---|---|---|---|---|
| D1 | Help page "What are the browser requirements for Disney+?" recommends "the latest browser version available for your computer"; list and resolution not retrieved | https://help.disneyplus.com/en-GB/article/disneyplus-en-it-computer-browser-requirements | Disney+ | n/s | medium (snippet) | versions |
| D2 | Subscriber Agreement points to Help Center for "supported devices, operating systems, web browsers and optimal streaming support"; resolution may depend on "the devices used" | https://www.disneyplus.com/legal/subscriber-agreement | Disney | n/s | medium | ToS |
| D3 | Launch list: Chrome 73+ Win7+, Edge Win10+ (historical) | https://www.windowscentral.com/can-you-watch-disney-plus-desktop | Windows Central | ~2019 | low | versions |
| D4 | "4K playback is not supported on web browsers… all browsers are limited to 720p" (reason given: Widevine; technically doubtful) | https://windowsreport.com/best-browser-disney-plus/ | Windows Report | n/s | low | versions |
| D5 | Users: 720p in Chrome/Firefox, 1080p only Edge/Safari; same thread says newer Edge lost 1080p (historical ~2021–22) | https://www.resetera.com/threads/why-full-hd-4k-is-not-working-on-disney-via-browser.252273/ | ResetEra | ~2021–22 | low | versions |
| D6 | Disney ToU "Last Updated: May 24, 2024": §2(B)(x) "access, monitor, copy or extract the Disney Products using a robot, spider, script, or other automated means"; §2(B)(i) circumvent DRM; §2(B)(ix) "bypass, modify, defeat, tamper with or circumvent any of the functions or protections"; §1(H) "We may terminate or suspend your access" | https://disneytermsofuse.com/english/ | Disney | 2024-05-24 | high | ToS |
| D7 | Updated PL Subscriber Agreement (emails 2026-09): ads/sponsorship allowed in all plans incl. Standard and Premium; cheaper Standard with ads in PL in 2026-11; price notice 30 -> 28 days | https://www.chip.pl/2026/09/disney-plus-zaktualizowal-regulamin-i-zdradza-szczegoly | CHIP.pl | 2026-09-23 | high | ToS |
| D8 | PL agreement (as reported): no ad blocking, detection may suspend/end service; no sharing outside household; "Additional User" add-on; no VPN (not checked against text) | https://www.tabletowo.pl/disney-plus-zablokuje-wspoldzielenie-konta | Tabletowo | ~2024 | medium | ToS |
| D9 | Paid sharing (Extra Member) from 2024-09 in US, CA, Europe, APAC; one slot, same country, one stream | https://thewaltdisneycompany.com/paid-sharing-disney-explainer/ ; https://www.macrumors.com/2024/09/26/disney-crackdown-account-sharing-paid-plan/ | Walt Disney Co.; MacRumors | 2024-09 | high | ToS |
| D10 | GroupWatch removed 2023-09-18; Teleparty still lists Disney+; no report of blocking | https://www.techradar.com/streaming/disney-plus-just-removed-one-of-its-best-friends-and-family-focused-features | TechRadar | 2023-09 | medium | ecosystem |
| D11 | Player keys (unofficial): Space play/pause, Left/Right 10 s, M mute; extension adds F, C; keys stop after leaving fullscreen until page click | https://androidauthority.com/disney-plus-keyboard-shortcuts-1067100 ; Chrome Web Store opmlgkagmnkphbhagemjiconiencmpgd | Android Authority; ext dev | 2021-07 | medium | pattern |
| D12 | Extension dev: "breaking changes" on Disney+ site (fixed v1.8.0); progress bar added/removed from DOM on hover | https://thomaspark.co/2020/05/no-scary-parts-a-browser-extension-for-skipping-scary-scenes-in-disney-movies/ | Thomas Park | 2020+ (historical) | medium | pattern |
| D13 | Firefox has a PiP video wrapper for Disney+ (disneyplus.js): site needs special handling; file 503 | https://arai.searchfox.org/firefox-main/source/browser/extensions/pictureinpicture/video-wrappers/disneyplus.js | Mozilla | n/a | medium (exists) | pattern |
| D14 | Aug 2025: Hulu fully integrated into Disney+, unified app in 2026; Hulu replaces Star tile internationally | https://au.variety.com/2025/digital/global/hulu-app-phased-out-disney-plus-fully-integrating-26214/ ; https://tvline.com/news/hulu-app-disney-plus-combining-schedule-pricing-1235485863 | Variety; TVLine | 2025-08 | high | ecosystem |
| D15 | disneyplus.com on Akamai CDN (not proof of Bot Manager) | https://www.netify.ai/resources/hostnames/www.disneyplus.com | Netify | n/a | medium | ecosystem |

## Leads
- Help pages (browser requirements, video quality, shortcuts, devices) PL version, JS-rendered.
- PL agreement text: disneyplus.com/pl-pl/legal/umowa-subskrybenta; search "robot", "skrypt", "zautomatyzowane".
- GitHub: daniellionel01/disney-plus-spacebar, onikienko/disney-plus-ratings-extension, thomaspark/no-scary-parts, Firefox PiP disneyplus.js (shadow DOM?).
- Reddit r/DisneyPlus 2025–2026 reports of 1080p in Edge/Chrome.

## Looked for, not found
- Official per-browser resolution, Widevine/PlayReady level, HDCP for web.
- Errors 83/39/41 linked to DevTools, Puppeteer, Playwright, Selenium, headless, navigator.webdriver ("disneyplus Playwright OR Puppeteer playback error", "disneyplus.com Akamai bot manager").
- Named anti-bot vendor; official shortcut page; TV mode by URL/UA; Back/history; shadow DOM / data-testid details; PL paid-sharing change 2025–26; PL ad-tier price.
