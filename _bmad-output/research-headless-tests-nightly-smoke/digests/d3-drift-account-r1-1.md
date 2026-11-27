# Digest D3: terms, stream limits, UI-drift detection (round 1, accessed 2026-11-27)

16 tool calls, 8 sources.

## Claims

- The Netflix Terms of Use §1.8(iv) ban "any robot, spider, scraper or other automated means to access the Netflix service". §1.8(vii) bans "any data mining, data gathering or extraction method". Source: https://help.netflix.com/legal/termsofuse. Netflix, "Last Updated: April 10, 2026". High. Class: terms.
- The Netflix Terms §1.5 say only that the number of devices that can watch at the same time "depends on your chosen subscription plan". Same source. High. Class: limit.
- The Disney+ Subscriber Agreement §3(c)(viii) bans "access, monitor, copy, or extract the Services using a robot, spider, script or other automated means". §3(c)(vi) bans getting around the Services' protections. Source: https://www.disneyplus.com/welcome/subscriber-agreement. Disney, updated 2025-10-17 (a 2026-02-05 copy may exist). High. Class: terms.
- I believe, but did not confirm, that Max has a similar anti-robot clause. I could not read the clause. Low. Class: terms.
- Netflix plans: Basic 1, Standard 2 and Premium 4 devices at the same time. Source: https://help.netflix.com/en/node/24926. Netflix, undated. High. Class: limit.
- The "account in use" message appears when the maximum number of devices "playing Netflix at the same time" is reached. "After stopping Netflix on a different device, you may need to wait 5-10 minutes." The page does not say whether browsing counts. Source: https://help.netflix.com/en/node/29. Netflix, undated. High for the quotes. Class: limit.
- The same help pages link to "How to stop someone from using your account" (https://help.netflix.com/node/18). A probe session that does not close cleanly can look like a second viewer for 5–10 minutes. Medium. Class: risk.
- The Disney+ §4(c) says: "The number of concurrent streams available for use may be subject to limitations by Service Tier". I found no number per tier. Source: the Disney agreement. High for the quote. Class: limit.
- Max US (from a search summary only): Basic with Ads and Standard 2 streams, Premium 4. Source: https://help.hbomax.com/us/Answer/Detail/000002507. WBD, undated. Low-medium. Class: limit.
- Playwright `toMatchAriaSnapshot` checks the accessibility tree against a YAML template:
  - the match is partial by default;
  - text can match a regex;
  - `/children: equal` makes the match strict;
  - a snapshot can be its own `.aria.yml` file;
  - `--update-snapshots` takes `missing`, `all` or `none`.

  Source: https://playwright.dev/docs/aria-snapshots. Playwright, undated. High. Class: pattern.
- The changelog of netflix-dual-subs says: "Netflix keeps adjusting the class names which breaks the extension". Later versions are "classname patch" and "Recalibrated to work with new Netflix UI code changes". I saw no CI canaries. Source: https://github.com/DeeFrancois/netflix-dual-subs. Undated. High. Class: pattern.
- NflxMultiSubs was released again because "the 2021 Netflix redesign … broke the original". The Language Reactor forum collects user reports of breakage after Netflix updates. Sources: https://addons.mozilla.org/en-US/firefox/addon/nflxmultisubs-2021/; https://forum.languagelearningwithnetflix.com/t/collection-of-netflix-issues/5398. Medium. Class: pattern.
- Datadog strongly recommends a test-only account with dummy credentials. It also suggests asking the login provider to turn off bot detection for synthetic traffic. Source: https://docs.datadoghq.com/synthetics/browser_tests/app-that-requires-login/. Medium. Class: risk.
- Headless browsers with default settings commonly trigger bot detection. The advice is real browsers and persistent sessions. Source: https://www.browserstack.com/guide/playwright-bot-detection. BrowserStack (a vendor), undated. Low-medium. Class: risk.
- Plan for captchas and 2FA before you write logged-in monitoring tests. Source: https://www.logicmonitor.com/?p=610404. LogicMonitor, undated. Low. Class: risk.

## Leads

- The Max prohibited-conduct section.
- The Disney+ device-count help page.
- Playwright `storageState`.
- DOM snapshots with rrweb or MHTML (CDP `Page.captureSnapshot`).

## Searched for and not found

- An official statement on whether browsing without playback counts toward the stream limit (Netflix, Max, Disney+).
- The Netflix detection mechanism.
- The Disney+ stream count for each tier.
- The Max anti-automation clause.
- Which bot-management vendor these services use.
- Public CI canaries run by extension or scraper projects against streaming UIs.
