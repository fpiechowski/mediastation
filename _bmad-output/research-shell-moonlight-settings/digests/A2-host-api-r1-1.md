# A2 host API: Sunshine and GameStream (round 1)

## Findings

**Q1: endpoints, ports, client certificate**

1. **[load-bearing]** Sunshine runs two GameStream web servers. Plain HTTP on the base port (default 47989) has only `GET /serverinfo` and `GET /pair`; HTTPS on base − 5 (47984) has `/serverinfo`, `/pair`, `/applist`, `/appasset`, `/launch`, `/resume` and `/cancel`. RTSP setup is base + 21 (48010) and the web UI is base + 1 (47990).
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp (also `src/nvhttp.h`, `src/config.cpp`, `src/rtsp.h`, `src/confighttp.h`) | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

2. **[load-bearing]** Every HTTPS endpoint needs a paired and enabled client certificate. The TLS handshake demands a client certificate but accepts any; Sunshine then compares it with its stored clients and answers every path with XML `status_code="401"` when it does not match. Only HTTP `/serverinfo` and `/pair` work before pairing.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

3. `/serverinfo` returns `<root status_code="200">` with `hostname`, `appversion`, `GfeVersion`, `uniqueid`, `HttpsPort`, `ExternalPort`, `MaxLumaPixelsHEVC`, `mac`, `LocalIP`, `ServerCodecModeSupport`, optional `ExternalIP`, `PairStatus`, `currentgame` and `state`. `PairStatus` is 1 only over HTTPS with a `uniqueid` parameter; over HTTP it is 0 and `mac` is zeroed.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

4. `/applist` returns one `<App>` per application with `IsHdrSupported`, `AppTitle` and `ID`. `/appasset?appid=N` returns the cover as `image/png`, or HTTP 404/500. Moonlight adds `uniqueid` and a random `uuid` to every request, and `AssetType=2&AssetIdx=0` to `/appasset`.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp and https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/nvhttp.cpp | publisher: LizardByte; moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

5. `/launch` requires `rikey`, `rikeyid`, `localAudioPlayMode` and `appid`, and returns `sessionUrl0` (an `rtsp://` or `rtspenc://` URL) and `gamesession`. It returns `status_code` 400 when an app already runs. `/resume` requires `rikey` and `rikeyid`; `/cancel` returns `cancel=1` and stops the app. `/launch` only prepares a session; the stream then needs the RTSP and media stack.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

6. Sunshine registers no `/unpair` route on either server at this commit; an unknown path gets XML `status_code="404"`. Errors are carried in the `status_code` and `status_message` attributes of `<root>`, and Moonlight reads that attribute.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

**Q2: pairing handshake**

7. The client first makes 16 random salt bytes and derives an AES-128 key as the first 16 bytes of SHA-256(salt ‖ PIN). It sends HTTP `GET /pair?phrase=getservercert&salt=<hex>&clientcert=<hex of PEM>&devicename=…&updateState=1` with no timeout. The host blocks until the PIN is entered on the host, then returns `paired=1` and `plaincert` (the host certificate).
source: https://github.com/moonlight-stream/moonlight-common-c/blob/b9260364ceec3cdf41cd617aab11a7a0bdbdbc6c/src/Pairing.c | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

8. Three more HTTP `/pair` calls follow, with AES-128-ECB payloads: `clientchallenge` (16 random bytes) → `challengeresponse`; `serverchallengeresp` → `pairingsecret` (host secret plus its signature); `clientpairingsecret` (client secret plus its signature). Each side checks the other's signature and a SHA-256 hash over challenge ‖ certificate signature ‖ secret; a hash mismatch means a wrong PIN. A last HTTPS `/pair?phrase=pairchallenge` with the client certificate, pinning `plaincert`, completes pairing.
source: https://github.com/moonlight-stream/moonlight-common-c/blob/b9260364ceec3cdf41cd617aab11a7a0bdbdbc6c/src/Pairing.c and https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp | publisher: moonlight-stream; LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

9. On the Sunshine side the PIN must be exactly 4 digits. Phases out of order fail the session, a second session for the same `uniqueid` gets 409, and sessions expire. The user (or a script) submits the PIN with `POST /api/pin` on the web UI.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

**Q3: implementations and licences**

10. **[load-bearing]** moonlight-common-c gained a pairing state machine on 2026-12-09 (`LiAllocatePairingContext`, `LiNextPairingStep`, `LiGenerateClientKeyPair`); the caller does the HTTP. The commit says migration is "strongly recommended to ensure clients transparently support crypto-agility for PQC and other future pairing protocol changes", and that it works only with OpenSSL. moonlight-qt master calls these APIs; its newest tag v6.2.0 (2026-10-03) is older than them.
source: https://github.com/moonlight-stream/moonlight-common-c/commit/81cdfa0 and https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/nvpairingmanager.cpp | publisher: moonlight-stream | pub_date: 2026-12-09 | accessed: 2026-12-23 | confidence: high | class: ecosystem

11. The new library default client key is RSA-4096 with CN "NVIDIA GameStream Client" and 20-year validity; EC, ED25519 and ML-DSA are options. Its header says GeForce Experience pairs only with RSA-2048 client certificates.
source: https://github.com/moonlight-stream/moonlight-common-c/blob/b9260364ceec3cdf41cd617aab11a7a0bdbdbc6c/src/Limelight.h | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: compat

12. The moonlight-stream organisation lists moonlight-qt (C++), moonlight-common-c (C), moonlight-embedded (C), moonlight-android (Java) and moonlight-ios (Objective-C), all GPL-3.0 and all pushed on 2026-12-23. moonlight-chrome (archived, last push 2024-02), moonlight-pc (archived 2018) and moonlight-windows (archived 2015) are dead.
source: https://api.github.com/orgs/moonlight-stream/repos?per_page=100&sort=pushed | publisher: GitHub API | pub_date: 2026-12-23 | accessed: 2026-12-23 | confidence: high | class: licence

13. Active third-party clients found by repository search, all read from description metadata only:
    - `MrCreativ3001/moonlight-web-stream` (TypeScript majority, GPL-3.0, 817 stars)
    - `affectman/rustylight` (Rust, GPL-3.0, 8 stars)
    - `papi-ux/nova` (Kotlin, GPL-3.0, 132 stars)
    - `MoonDeckTeam/moondeck` (TypeScript, GPL-3.0, 333 stars)
    - `SolemnDucc/MoonlightAppImport` (C#, AGPL-3.0, 29 stars, last push 2026-04-09), a Playnite plugin that imports games from a Sunshine or Apollo server and opens them with Moonlight
source: https://api.github.com/search/repositories (queries `gamestream` + languages; `moonlight sunshine pairing in:readme`; `moonlight language:C#`) | publisher: GitHub API | pub_date: 2026-12-23 | accessed: 2026-12-23 | confidence: medium | class: ecosystem

14. **[load-bearing]** Three GitHub searches and one web search found no .NET or Python library that implements the GameStream HTTP layer and pairing. Every client implementation found is GPL-3.0 or AGPL-3.0.
source: https://api.github.com/search/repositories (same three queries) | publisher: GitHub API | pub_date: 2026-12-23 | accessed: 2026-12-23 | confidence: medium | class: licence

**Q4: reuse of the Moonlight identity**

15. **[load-bearing]** Sunshine authorises a request by the client certificate alone, compared with the stored paired certificates and their `enabled` flag. The `uniqueid` parameter only switches `PairStatus`. A second program that presents the same certificate and private key is therefore accepted for `/applist`.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/nvhttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

16. moonlight-qt keeps its identity as PEM text in `QSettings` keys `certificate`, `key` and `uniqueid`, under organisation "Moonlight Game Streaming Project" and application "Moonlight". With a `portable.dat` file it uses INI files in the current directory. It writes a new identity when the stored one is unreadable, so a second program must only read.
source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/identitymanager.cpp (and `app/main.cpp`) | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

17. One project does this: `DrSkunk/moonlight-audio-cli` (macOS, 10 commits, 0 stars, "early implementation") reads `certificate`, `key` and `uniqueid` read-only from the Moonlight Qt settings. It calls authenticated `/serverinfo`, `/applist` and `/launch` or `/resume`, and has no pairing command. Its README warns to test simultaneous use, because Sunshine "does not document two concurrent streams from the same certificate".
source: https://github.com/DrSkunk/moonlight-audio-cli | publisher: DrSkunk (individual) | pub_date: unknown | accessed: 2026-12-23 | confidence: medium | class: pattern

18. moonlight-qt issue #1576 asks for an export command and a `--token` option for reusable host authentication. It was opened 2025-04-12 (older than the 12-month bar), is still open, and the fetched page shows no comment, label or linked pull request.
source: https://github.com/moonlight-stream/moonlight-qt/issues/1576 | publisher: moonlight-stream issue tracker | pub_date: 2025-04-12 | accessed: 2026-12-23 | confidence: medium | class: ecosystem

19. **[load-bearing]** moonlight-qt has command-line verbs that use its own identity: `list <host>` with `--csv` (columns "Name, ID, HDR Support, App Collection Game, Hidden, Direct Launch, Boxart URL") and `--verbose`, `pair <host> --pin <4 digits>`, `stream` and `quit`. `list` prints an error when the host is not paired.
source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/commandlineparser.cpp (and `app/cli/listapps.cpp`) | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: pattern

**Q5: Sunshine configuration API**

20. **[load-bearing]** The configuration API is HTTPS on base + 1 (47990) with the host's own certificate files. Every call needs HTTP Basic authentication with the single admin username and password. A source address outside `origin_web_ui_allowed` (`pc`, `lan`, `wan`) gets 403. Paths have no version segment.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/confighttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

21. Routes at this commit:
    - `/api/apps`: GET, POST, `DELETE /api/apps/{index}`, `POST /api/apps/close`
    - `/api/pin`: GET, POST, DELETE
    - `/api/clients/`: `list`, `unpair`, `unpair-all`, `update`
    - `/api/config`: GET, POST
    - `/api/covers/{index}` and `/api/covers/upload`
    - `/api/csrf-token`, `/api/logs`, `/api/displays`, `/api/password`, `/api/restart`, `/api/permissions`

    `GET /api/apps` returns the apps file as JSON with an `apps` array. No route starts a stream.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/confighttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

22. The API is documented in `docs/api.md`, generated from code comments. POST and DELETE calls need a CSRF token from `GET /api/csrf-token` (header `X-CSRF-Token`), except that requests with no `Origin` or `Referer` header are exempt.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/docs/api.md | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

23. `POST /api/pin` now needs `{"pairing_id", "pin", "name"}`. `pairing_id` is 32 hex characters from `GET /api/pin`, which lists pending pairings as `id`, `name`, `address`; a call without it gets 400. `pairing_id` first appears in security merge `ccf97e38` (2026-09-02), which is in the latest stable tag v2026.914.233613.
source: https://github.com/LizardByte/Sunshine/commit/ccf97e38796be6cfcbff0ef248a684d39e181eba | publisher: LizardByte | pub_date: 2026-09-02 | accessed: 2026-12-23 | confidence: high | class: compat

24. Other changes to the API files in the last two years, from the commit log:
    - 2025-01-10: errors no longer return 200
    - 2025-01-31: "return proper json objects"
    - 2025-06-27: two security merges
    - 2026-01-27: cover image endpoint
    - 2026-03-08: CSRF code first appears
    - 2026-03-29: client enable/disable
    - 2026-05-14: logout
    - 2026-09-16: single-page web UI
    - 2026-12-15: configurable base path

    Basic authentication stayed throughout.
source: https://github.com/LizardByte/Sunshine/commits/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/confighttp.cpp | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: compat

**Q6: discovery**

25. Sunshine advertises mDNS service type `_nvstream._tcp`. On Windows the instance name is the host name (cut at 63 characters, spaces to dashes), the host is `<hostname>.local`, the port is the HTTP port (47989), and the TXT record is empty. All other host data comes from `/serverinfo`.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/src/platform/windows/publish.cpp (also `src/platform/common.h`, `src/network.cpp`) | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: protocol

26. moonlight-qt browses `_nvstream._tcp.local.`. The Moonlight Setup Guide says the PC "should show up automatically in the PC list after a few seconds" and "You can also add a computer manually by entering its IP address". It lists TCP 47984, 47989, 48010 and UDP 47998, 47999, 48000, 48002, 48010, plus UDP 5353 for firewalls.
source: https://raw.githubusercontent.com/wiki/moonlight-stream/moonlight-docs/Setup-Guide.md and https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/computermanager.cpp | publisher: moonlight-stream | pub_date: unknown (wiki); 2026-12-22 (code) | accessed: 2026-12-23 | confidence: high | class: protocol

**Q7: ecosystem**

27. The latest stable Sunshine release is v2026.914.233613, published 2026-09-15. The newest pre-release is v2026.1222.190142, published 2026-12-22. The stable notes name one breaking change (Windows Virtual HID Driver must be 2026.914.1218.10 or newer) and a high-severity Linux security fix (GHSA-fp6g-27w5-489j); they name no protocol or API break.
source: https://api.github.com/repos/LizardByte/Sunshine/releases/latest | publisher: GitHub API (LizardByte) | pub_date: 2026-09-15 | accessed: 2026-12-23 | confidence: high | class: version

28. Sunshine tags in the clone show the cadence: v0.23.1 (2024-04-20), then date-based tags on 2025-01-18, 2025-01-22, 2025-06-27, 2025-09-22, 2025-09-24, 2026-05-16, 2026-09-06, 2026-09-14, 2026-12-13, 2026-12-21 and 2026-12-22. I confirmed the stable or pre-release flag only for the two tags in claim 27.
source: https://github.com/LizardByte/Sunshine/tags | publisher: LizardByte | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: medium | class: version

29. Sunshine's `LICENSE` file is the GNU General Public License version 3. GitHub reports GPL-3.0 for moonlight-qt and moonlight-common-c.
source: https://github.com/LizardByte/Sunshine/blob/63ef8c9f4de307356b39a5df3fe466fffc7e6d31/LICENSE and https://api.github.com/orgs/moonlight-stream/repos?per_page=100&sort=pushed | publisher: LizardByte; GitHub API | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: licence

30. Apollo (`ClassicOldSong/Apollo`, GPL-3.0, 12,161 stars, not archived) has its last tag v0.4.8 on 2025-09-27 and its last push on 2026-05-21, a backport of a security fix. Both dates are older than the 6-month bar, and 364 issues are open.
source: https://api.github.com/repos/ClassicOldSong/Apollo | publisher: GitHub API | pub_date: 2026-12-23 | accessed: 2026-12-23 | confidence: high | class: ecosystem

31. Apollo keeps the same ports and the seven HTTPS routes, and adds to the GameStream side:
    - `GET` and `POST /actions/clipboard`
    - an `otpauth` argument on `/pair`
    - per-client permission bits checked in `/applist` and `/launch`
    - extra `/serverinfo` fields (`Permission`, `VirtualDisplayCapable`, `VirtualDisplayDriverReady`)
source: https://github.com/ClassicOldSong/Apollo/blob/adc5c5a0bd80831ce495434bb16aee2cd4175fb8/src/nvhttp.cpp | publisher: ClassicOldSong | pub_date: 2026-05-21 | accessed: 2026-12-23 | confidence: high | class: compat

32. Apollo's configuration API differs from Sunshine's:
    - login is `POST /api/login` with a 30-day `auth` cookie
    - extra routes `/api/otp`, `/api/apps/launch`, `/api/apps/reorder`, `/api/quit`, `/api/clients/disconnect`
    - delete is `POST /api/apps/delete`, not `DELETE /api/apps/{index}`
    - only `POST /api/pin`
    - no `/api/csrf-token`
source: https://github.com/ClassicOldSong/Apollo/blob/adc5c5a0bd80831ce495434bb16aee2cd4175fb8/src/confighttp.cpp | publisher: ClassicOldSong | pub_date: 2026-05-21 | accessed: 2026-12-23 | confidence: high | class: compat

33. NVIDIA announced the end of GameStream on SHIELD TV in December 2022; the feature "will disappear with a device update in February 2023", and NVIDIA's email suggested Steam Link. This source is far older than the freshness bar and is a secondary report.
source: https://www.pcworld.com/article/1439096/nvidia-shield-tv-gamestream-shutdown.html | publisher: PCWorld (Michael Crider) | pub_date: 2022-12-19 | accessed: 2026-12-23 | confidence: medium | class: ecosystem

34. Other hosts for Moonlight clients exist beside Sunshine and Apollo, read from description metadata only: `hgaiser/moonshine` (Rust, BSD-2-Clause, 1,399 stars), `RamazanKara/Rubylight` (Rust, GPL-3.0, 548 stars) and `affectman/rustyshine` (Rust, GPL-3.0). All were pushed in the last two days.
source: https://api.github.com/search/repositories (queries as in claim 13) | publisher: GitHub API | pub_date: 2026-12-23 | accessed: 2026-12-23 | confidence: medium | class: ecosystem

## Contradictions

- **`/unpair`:** moonlight-common-c sends an HTTP `/unpair` cleanup request when pairing aborts (`src/Pairing.c`, commit `b9260364`). Sunshine registers no `/unpair` route (`src/nvhttp.cpp`, commit `63ef8c9f`), so the request gets a 404 XML.
- **Sunshine docs against code:** `docs/api.md` lists only `POST /api/pin` and omits `GET` and `DELETE /api/pin`, `/api/permissions`, `/api/permissions/request` and `/api/virtual-input/license`. The code comment for unpair gives the example `/api/unpair`, while the route is `/api/clients/unpair` (both at commit `63ef8c9f`).
- **GameStream status:** the Moonlight Setup Guide (undated) still has a "Using GeForce Experience" host section and does not call GameStream discontinued. PCWorld (2022-12-19) reports NVIDIA ending GameStream on SHIELD. The two cover different sides (PC host, SHIELD client), and no source read this run gives the 2026 state of the GeForce Experience host.
- **Language labels:** GitHub reports `moonlight-pc` as C while its description says "Java GameStream client", and `moonlight-web-stream` as TypeScript. The API field is the majority language, so it does not show which language holds the HTTP and pairing code.

## Leads

- `SolemnDucc/MoonlightAppImport` (C#, AGPL-3.0): how it gets the app list from Sunshine or Apollo. It is the nearest .NET precedent to this decision.
- `MoonDeckTeam/moondeck` and its host companion: how they list host apps and start Moonlight.
- `MrCreativ3001/moonlight-web-stream` and `affectman/rustylight`: where their HTTP and pairing code is, and in which language.
- How the `ID` in `/applist` relates to the entries of `GET /api/apps` (Sunshine `src/process.cpp`, not read).
- Which client key types Sunshine accepts (`src/crypto.cpp`, not read), given the new RSA-4096, EC and ML-DSA options in moonlight-common-c.
- Where Moonlight 6.2.0 on Windows stores `certificate` and `key`. My unverified belief, from Qt's default behaviour, is the registry under `HKCU\Software\Moonlight Game Streaming Project\Moonlight`; no source read this run confirms it.
- The Sunshine security merges of 2025-06-27 and 2026-09-02: their advisory texts, for the pairing threat model.
- Whether an Apollo successor fork exists, given Apollo's seven months without a push.
- The clones and saved files are kept at `C:\Users\fpiec\AppData\Local\Temp\recon-src-485655eb` (Sunshine, `mqt`, `mcc`, `apollo`, `out`).

## Not found

- **NVIDIA's own end-of-service notice.** `https://nvidia.custhelp.com/app/answers/detail/a_id/5436` returned HTTP 403, and the Tom's Hardware article returned no article text.
- **A maintainer statement on reusing the Moonlight identity from a second program.** Queries: "moonlight-qt reuse client certificate key other application applist"; "moonlight-qt issue export pairing certificate share between clients" (github.com); "Moonlight Game Streaming Project registry certificate key copy pairing another PC".
- **A formal specification of the GameStream HTTP protocol or pairing.** None appeared in any source read; the code in claims 7 to 9 is the best documentation found.
- **A .NET or Python client library for the HTTP layer and pairing.** Query "GameStream pairing client library C# .NET Sunshine" and the three GitHub repository searches of claim 13.
- **The stable or pre-release flag of each Sunshine tag.** The releases list was too long to read past the first entry.
- **An announced breaking change to the streaming protocol.** The only signal is the moonlight-common-c commit message in claim 10; I did not search discussions or roadmaps.
- **Whether moonlight-embedded, moonlight-android and moonlight-ios have their own pairing code or use the new library API.** Their sources were not read.
- **Budget used:**
  - Web: 19 tool calls and 8 sources. The Sunshine releases API and the GitHub repository search API each count once; two fetches returned nothing.
  - Git before the pause: 30 commands on four clones.
  - After the pause: 3 tool calls under the coordinator's revised limit, with 5 more git commands on the existing clones.
