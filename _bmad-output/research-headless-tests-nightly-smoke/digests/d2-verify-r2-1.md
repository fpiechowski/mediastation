# Digest round 2: verification of load-bearing claims (accessed 2026-11-27)

21 tool calls.

## Verdicts

- **(a) "GitHub-hosted Windows runners lack a usable interactive session":** the maintainers mostly **dispute** this. Standard x64 images run the runner in an interactive session (WinSta0). The gaps were fixed or were narrower (foreground on ARM). No source in the GitHub docs guarantees an interactive session.
- **(b) "Headless Chromium does not support Widevine":** stock Chromium has no Widevine module in either mode. For branded Chrome, one measurement (October 2026) found no difference between headless and headed; `--disable-component-update` decided the result. The headless failure is only in a 2018 report. There is no official statement.

## Claims

1. Larger Windows runners gave a black screen capture, while the default 2019 and 2022 images worked. The maintainer: "service must be run in 'interactive' mode … not something you can change yourself". "Fix deployed" on 2023-06-09. Source: https://github.com/actions/runner-images/issues/7227. GitHub, 2023-03-02 to 2023-06-09. High.
2. The maintainer: "the session is actually interactive on `windows-11-arm`" (`UserInteractive=True`, WinSta0). On ARM, SetForegroundWindow fails. The same GUI test passes on `windows-latest`. Closed "not planned". Source: https://github.com/actions/runner-images/issues/14049. GitHub, 2026-04-22 (reply 2026-08-07). High.
3. The screen-resolution utility on hosted agents was fixed in 2020 in a "non-opensource component". For self-hosted agents the advice is: "run the agent in an interactive session". Source: https://github.com/actions/runner-images/issues/629. GitHub, 2020. Medium.
4. "secrets are not passed to the runner when a workflow is triggered from a forked repository" (`GITHUB_TOKEN` excepted). Source: https://docs.github.com/en/actions/security-for-github-actions/security-guides/using-secrets-in-github-actions. GitHub Docs, living page. High.
5. "The GITHUB_TOKEN has read-only permissions in pull requests from forked repositories." "Scheduled workflows run on the latest commit on the default branch." Source: https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows. GitHub Docs. High. That `schedule` runs get secrets is an inference only.
6. Puppeteer #2529: Widevine failed with `headless: true` and worked with `headless: false` (Puppeteer 1.3.0, macOS). Source: https://github.com/GoogleChrome/puppeteer/issues/2529. 2018-05-10. Medium for 2018, low for now.
7. Google Chrome 155.0.8059.80, Playwright 1.58.2, macOS: with the default arguments, `NotSupportedError` in both modes. Without `--disable-component-update`, software Widevine (SW_SECURE_CRYPTO, SW_SECURE_DECODE) works in both modes, and HW_SECURE_ALL does not. "The result did not depend on headless versus headed in this measurement." Source: https://botbrowser.io/en/blog/widevine-cdm-availability-in-automated-browsers/. BotBrowser (a vendor), updated 2026-11-02. Medium.
8. Netflix in Edge on Windows: "Up to Ultra HD (2160p)*" on computers that meet the requirements. Edge 118+, Windows 10/11. Source: https://help.netflix.com/en/node/23742. Netflix, living page. High.
9. Ultra HD needs a 4K 60 Hz display or HDCP 2.2, and every active display must meet this. Sources: https://help.netflix.com/node/23931, https://help.netflix.com/de/node/55763. Medium (search summary).
10. SL3000 is hardware DRM in the processor's TEE. Source: https://learn.microsoft.com/en-us/playready/overview/security-level. Microsoft Learn. Medium-high.
11. Hardware DRM on Windows 10 "doesn't support down-resolution and will enforce that HDCP is engaged". Error 0x8004CD22 occurs only under hardware DRM. Source: https://learn.microsoft.com/windows/uwp/audio-video-camera/hardware-drm. Microsoft Learn. Medium-high (search summary).
12. `Page.captureSnapshot` is experimental; it gives MHTML and "includes iframes, shadow DOM, external resources, and element-inline styles". Source: https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/Page.pdl. High.
13. The whole `DOMSnapshot` domain is experimental, and `getSnapshot` is deprecated. Source: https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/DOMSnapshot.pdl. High.

## Not found

- A GitHub document that guarantees an interactive desktop, a resolution or the foreground on hosted runners.
- A Playwright document about headed Edge in Windows CI.
- A Chromium statement (2023–2026) on DRM in new headless.
- PlayReady in headless Edge.
- An explicit sentence on secrets in `schedule` runs.
- A list of GPUs for SL3000.
