# Locator digest: web, tools, .github, docs, root files @ 6437203c

**Scope:** my area (`web`, `tools`, `.github`, `docs`, root files) holds no product code for config loading, key definitions, the updater, the Moonlight host or the app's data writers. `MediaStation.slnx` and `tools/package.ps1` put that code under `src/`, which I did not search. One `git ls-tree` listing (names only) reached outside the area to find its boundary. Nothing there was opened.

## 1. Config load, validation, errors

- `web/shell/src/App.tsx:46 (App) @ 6437203c`: snapshot screen `configError` renders `ConfigErrorScreen` with `snapshot.configErrors`.
- `web/shell/src/ConfigErrorScreen.tsx:6 (ConfigErrorScreen) @ 6437203c`: what the user sees. Title "Coś nie gra w konfiguracji". Then a hint to fix the files in `%LOCALAPPDATA%\MediaStation\config` and restart (literal text, line 14), then file, JSON path and reason for each error. No focus and no actions.
- `web/shell/src/configErrors.ts:5 (MAX_VISIBLE_ERRORS) @ 6437203c`: shows 5 errors. `:27 (hiddenLabel) @ 6437203c` gives "…i jeszcze K błędów".
- `docs/release.md:280 (Check the configuration of a candidate) @ 6437203c`: `--check-config [<folder>]` reads `apps.json`, `input.json` and `settings.json` with the same rules as app start. It writes nothing.
- `docs/release.md:298 (Check the configuration of a candidate) @ 6437203c`: exit 0 is valid. Exit 6 is missing, unreadable or invalid, one line per error with Polish reasons. Exit 10 is a bad `install.json`. Exit 2 is bad arguments.
- `docs/release.md:146 (Release day) @ 6437203c`: config is strict. With an unknown field the Orchestrator does not start, and the supervisor records the version as rejected.
- `tools/check-smoke.ps1:340 (Get-CheckConfigProblems) @ 6437203c`: a bad config ends `--smoke` with `configInvalid` (6) before any browser starts. It mirrors the rules for `cdpPort` 9220–9239 (`:343`) and kebab-case ids (`:346`).
- `tools/samples/config/invalid/`: 5 invalid fixtures.
  - `apps-duplicate-port.json:21 (apps) @ 6437203c`: port 9222 twice.
  - `apps-port-out-of-range.json:11 (apps) @ 6437203c`: port 9300.
  - `input-gamepad-home-mapped.json:8 (gamepad) @ 6437203c`: `back` is in `gamepadHome` and also mapped.
  - `settings-unknown-field.json:2 (x) @ 6437203c`: unknown field.
  - `settings-update-channel-unknown.json:3 (update) @ 6437203c`: channel `beta`.
- `tools/install.ps1:124 (3. Data root folders) @ 6437203c`: creates an empty `config\` and writes no config files.

## 2. Keys of `settings.json` and `input.json`

The definitions (types, ranges, real defaults) are not in my area. Below are the sample values and one reader per key. A check's fallback value is not proof of the product default.

**`settings.json`**

| Key | Sample line and value (`tools/samples/config/settings.json`, symbol = the key, `@ 6437203c`) | Use or rule in my area (`@ 6437203c`) |
|---|---|---|
| `ratingPendingDays` | `:2`, 7 | none found |
| `startingTimeout` | `:3`, 30 | `tools/check-moonlight-host.ps1:1552 (startingTimeout)`, fallback 30 |
| `stoppingTimeout` | `:4`, 45 | comment only: `tools/check-smoke.ps1:104 (.PARAMETER)` |
| `cdpConnectTimeout` | `:5`, 15 | `tools/check-browserhost-errors.ps1:459 (cdpConnectTimeout)`, fallback 15 |
| `cdpReconnectTimeout` | `:6`, 30 | `tools/check-browserhost-e2e.ps1:842 (cdpReconnectTimeout)`, fallback 30 |
| `foregroundSettleMs` | `:7`, 300 | `tools/MediaStation.Checks.psm1:952 (Get-ShellAfterBackBudgetMs)`: 100–2000, default 300 |
| `pauseConfirmMs` | `:8`, 500 | comment only: `tools/check-netflix-pause.ps1:38 (.DESCRIPTION)` |
| `windowResultTimeout` | `:9`, 5 | none found |
| `update.repo` | `:11`, `fpiechowski/mediastation` | `docs/release.md:315 (The Updater)`: default is the sample value, only `owner/name`. Overridden in `tools/check-update.ps1:1059 (settings.json of the check's data root)` |
| `update.channel` | `:12`, `release` | `docs/release.md:316 (The Updater)`: `release` or `prerelease`, default `release`, any other value makes config invalid |
| `moonlightExe` (not in sample) | — | `tools/MediaStation.Checks.psm1:1040 (Get-MoonlightClientPath)`: non-empty string, else `%ProgramFiles%\Moonlight Game Streaming\Moonlight.exe` |

**`input.json`**

| Key | Sample line (`tools/samples/config/input.json`, symbol = the key, `@ 6437203c`) | Use in my area (`@ 6437203c`) |
|---|---|---|
| `devices[].signature` | `:4` (`VID_1915&PID_1025`), `:20` (`*`) | `tools/check-browserhost-action.ps1:260 (inputConfig.devices)`, `*` first |
| `devices[].source` | `:5` `remote`, `:21` `keyboard` | none found |
| `devices[].keys` (hex VK → action) | `:6`, `:22` | `tools/check-netflix-dpad/helpers.ps1:359 (devices keys)` |
| `devices[].hid` (usagePage:usage → action) | `:15` | none found |
| `gamepadHome` (buttons) | `:34`, `["back","start"]` | none found |
| `gamepad` (button → action) | `:38` | none found |
| `timing.longPressMs` | `:48`, 600 | `tools/check-moonlight-host.ps1:1526 (LongPressMs)`, fallback 600 |
| `timing.repeatDelayMs` | `:49`, 400 | `tools/check-browserhost-action.ps1:350 (repeatDelayMs)` |
| `timing.repeatIntervalMs` | `:50`, 120 | `tools/check-browserhost-action.ps1:351 (repeatIntervalMs)` |

Action names in the samples: `up down left right ok back home keyboard`.

## 3. Shell page

**Screen choice**
- `web/shell/src/App.tsx:38 (App) @ 6437203c`: no snapshot gives an empty background. `:43` switches on `snapshot.screen`: `placeholder` (home) or `configError`.

**Focus**
- `web/shell/src/focus.ts:23 (FocusState) @ 6437203c`: zones `tabs`, `tiles`, `update`, plus the AppMenu. Focus is keyed by `appId` and is never sent to the host.
- `web/shell/src/focus.ts:137 (applyAction) @ 6437203c`: directional and OK handling. `:193 (applyUpdateAction)` and `:208 (applyMenuAction)` cover the update button and the menu.
- `web/shell/src/focus.ts:78 (applyFocusRequest) @ 6437203c`: the host's `focusRequest`, applied once per `seq`. `:96 (reconcileMenu)` and `:111 (applySnapshot)` reconcile focus with a new snapshot.
- `web/shell/src/layout.ts:21 (rowOffset) @ 6437203c`: row scroll that keeps the focused tile in title-safe.
- `web/shell/src/Placeholder.tsx:28 (Placeholder) @ 6437203c`: rendering. `shellOsk` hides the focus.
- The shell has no key listeners; directions arrive only as bridge `action` messages.

**Bridge** (`window.chrome.webview`, envelope `{v:1,type,payload}`)
- `web/shell/src/bridge.ts:180 (connectBridge) @ 6437203c`: page → host `ready`, null payload.
- `web/shell/src/bridge.ts:120 (IntentPayloads) @ 6437203c`: page → host `launchApp`, `restartApp`, `closeApp` (`{appId}`) and `installUpdate` (`{}`, `:135`).
- `web/shell/src/bridge.ts:161 (connectBridge) @ 6437203c`: host → page `action`. Kinds and phases (`press repeat long`) are at `:95–105`.
- `web/shell/src/bridge.ts:169 (connectBridge) @ 6437203c`: host → page `snapshot`. An older `rev` is dropped (`:174`).
- `web/shell/src/bridge.ts:79 (isSnapshot) @ 6437203c`: fields `rev, screen, configErrors, apps[], focusRequest, shellOsk, update{available,version,phase}`.

**Service-page bridge** (a separate channel, envelope `{v,type,id,payload}`, `web/page/runtime/envelope.ts:7 (Envelope) @ 6437203c`). All lines below are `web/page/runtime/runtime.ts (start) @ 6437203c`.
- Page → host facts: `ringRecovered :84`, `trustedKey :102`, `textFocus :111`, `hello :129`, `screen :254`, `media :273`, `playback :274`.
- Page → host replies: `actionResult :180`, `backResult :188,:191`, `pauseResult :202`, `closeReady :237,:256`.
- Host → page: `action :155`, `back :184`, `pause :196`, `osk :206`, `resume :229`, `prepareClose :234`.

## 4. Text input and on-screen keyboard

The keyboard window and the text delivery are host code outside my area.

**Opening key**
- `tools/samples/config/input.json:30 (keys) @ 6437203c`: F2 → `keyboard`. Also HID `0x000C:0x00CF` (`:16`) and gamepad `y` (`:45`).

**Page side**
- `web/page/runtime/text-focus.ts:54 (watchTextFocus) @ 6437203c`: `focusin` (`:85`) and `focusout` (`:110`) on text fields (`:21–27`) send `textFocus{active}`. With a driver, the fact is held until the first `screen`.
- `web/page/runtime/text-focus.ts:143 (osk) @ 6437203c`: applies or removes the `input-active` style.
- `web/page/runtime/runtime.ts:206 (start) @ 6437203c`: the host's `osk{active}` suspends the focus ring and calls the driver hooks. `:116 (dropOsk)` covers a lost close.
- `web/page/runtime/driver.ts:56 (ServiceDriver) @ 6437203c`: `onOskOpened`; `onOskClosed` is at `:61`.
- `web/page/drivers/netflix/driver.ts:840 (onOskOpened) @ 6437203c`: focuses the search field. `:851 (onOskClosed)` moves the ring to the results.

**Shell side**
- `web/shell/src/focus.ts:96 (reconcileMenu) @ 6437203c`: `shellOsk` closes the AppMenu and hides the shell focus.

**Behaviour as the checks record it**
- `tools/check-osk-netflix.ps1:23 (.DESCRIPTION) @ 6437203c`: web scenario. `oskOpened` has reason `keyboard` or textFocus. `oskClosed` comes from Back, the keyboard key or Home (`exit`).
- `tools/check-osk-netflix.ps1:158 (.DESCRIPTION) @ 6437203c`: native target (Notepad). It logs one `foregroundTextSent` per character. A foreign window on top gives `oskTextDropped targetNotForeground` and `oskClosed targetLost`. The Moonlight UI variant is at `:152`.
- `tools/MediaStation.Checks.psm1:839 (oskPanelShown) @ 6437203c`: fields of the panel and keyboard log entries.

**Which call types into web pages: two comments disagree**
- `tools/check-osk-netflix.ps1:17 (.DESCRIPTION) @ 6437203c`: the check never sends "the keyboard's `Input.insertText`".
- `tools/check-netflix-dpad/helpers.ps1:156 (Invoke-ProbeCommand) @ 6437203c`: "The product sends neither" (`Input.insertText`, `Page.navigate`).

`tools/osk-overlay-probe/Program.cs:15 (OskOverlayProbe) @ 6437203c` is a spike, not product code.

## 5. Update

The updater code is outside my area; this comes from the docs.
- `docs/release.md:315 (The Updater) @ 6437203c`: source and choice. `release` uses `releases/latest`. It offers a non-draft, non-prerelease `v<semver>` that is higher than the running version, is not in `rejected-versions.json`, and has both assets.
- `docs/release.md:324 (The Updater) @ 6437203c`: the channel is read from `settings.json` at start, so a change needs a restart. `prerelease` reads the last 30 releases and takes the highest SemVer. There is never a downgrade.
- `docs/release.md:332 (The Updater) @ 6437203c`: checks at start and every 24 h. `:334`: off without `install.json`, on a dev server, or with a bad version folder or repo.
- `docs/release.md:337 (The Updater) @ 6437203c`: download to `<data root>\staging\`, verify SHA-256, unpack to `.<version>.partial-<guid>`, move to `<install root>\<version>\`.
- `docs/release.md:351 (The Updater) @ 6437203c`: apply. `installUpdate` → `UpdateStaged` → `ApplyUpdate` → child exits 15 → supervisor hands off.
- `web/shell/src/updateButton.ts:12 (UPDATE_BUTTON_FACES) @ 6437203c`: button states. The shell receives no channel value.
- `tools/check-update.ps1:11 (.DESCRIPTION) @ 6437203c`: end-to-end check with a local release server (`MEDIASTATION_UPDATE_API`, loopback only).

## 6. Install, repair, remove, release

**`tools/install.ps1`** (symbol = step heading)
- `:47 (param) @ 6437203c`: `-Package`, `-InstallRoot` (default `%LOCALAPPDATA%\Programs\MediaStation`), `-DataRoot`, `-TaskName`.
- `:64 (1. Validate the package) @ 6437203c`: checks the zip name and that `MediaStation.exe` is at the root, before any write.
- `:99 (2. Extract) @ 6437203c`: extract to a partial folder, then rename. An installed version is not extracted again. A version folder with no exe exits 1 (`:95`).
- `:120 (3. Data root folders) @ 6437203c`: creates the missing `config data profiles logs`.
- `:134 (4. install.json) @ 6437203c`: `schemaVersion`, optional `dataRoot`, `taskName`; temp file, then move.
- `:152 (5. The at logon task) @ 6437203c`: task for the current user, `RunLevel Limited` (no elevation, `:158`), action `<version>\MediaStation.exe --supervise`, no time limit, priority 4. It replaces a task of the same name.

**Repair** means running the script again (`:6 (.DESCRIPTION) @ 6437203c`). It rewrites `install.json` and the task, but does not replace the files of an installed version.

**Removal:** no product uninstall found.

**Release**
- `.github/workflows/release.yml:8 (on) @ 6437203c`: runs on `v*` tags. The version comes from the tag (`:30`). The tag must be on `origin/master` or `origin/release/*` (`:43`).
- `.github/workflows/release.yml:86 (Run the gate) @ 6437203c`: then package (`:102`), check package (`:107`), publish (`:117`). A suffix gives `--prerelease`, otherwise `--latest`.
- `tools/package.ps1:63 (dotnet publish) @ 6437203c`: self-contained win-x64 publish; asserts the version and `page\runtime.js` (`:66`). Zip is at `:80`, `.sha256` at `:97`.
- `docs/release.md:224 (The assets) @ 6437203c`: two assets, the zip and its `.sha256`.
- `docs/release.md:55 (Release day) @ 6437203c`: the manual steps before the tag (`release-manifest.ps1`, `cut-release.ps1`).
- `tools/check-install.ps1:3 (.SYNOPSIS) @ 6437203c`: live install check.

## 7. `moonlight` entries

The host code is outside my area; this comes from the checks.
- `tools/check-moonlight-host.ps1:132 (Get-ExpectedArgs) @ 6437203c`: start arguments `stream <host> <app> --display-mode borderless --mute-on-focus-loss`.
- `tools/check-moonlight-host.ps1:14 (.DESCRIPTION) @ 6437203c`: attaches to a window of class `SDL_app`, borderless and in the foreground.
- `tools/check-moonlight-host.ps1:22 (.DESCRIPTION) @ 6437203c`: unreachable host gives `moonlightStartFailed` (`windowTimeout` or `exitedBeforeWindow`). A missing client (`:29`) gives `clientNotFound`.
- `tools/check-moonlight-host.ps1:49 (.DESCRIPTION) @ 6437203c`: adoption of a surviving client (`adopted: true`, muted, to background). With a hidden window (`:55`) it is skipped as `noStreamWindow` and a new stream starts.
- `tools/check-moonlight-return.ps1:13 (.DESCRIPTION) @ 6437203c`: Home mutes, minimizes and shows the shell. OK activates the same `hwnd` and unmutes. Back injects Escape into the stream.
- `tools/check-moonlight-host.ps1:33 (.DESCRIPTION) @ 6437203c`: stop is `quit <host>` with a 30 s limit. End signals are `answered`, `windowGone` or `rootExit`. The kill fallback is at `:43`, the failed `quit` with `close` fallback at `:45`.
- `tools/probe-moonlight-quit.ps1:65 (Test-QuitAnswered) @ 6437203c`: the answer is read from `%TEMP%\Moonlight-*.log` as `Quit response:` with `status_code` 200.
- `tools/sdl-app-standin/Program.cs:7 (Program) @ 6437203c`: fake client with failure modes set by `SDL_APP_STANDIN_MODE`.

## 8. Writers under the data root

The app's own writers are outside my area. `docs/release.md:323,338` names `rejected-versions.json` (written by the supervisor) and `staging\`. In my area, only tools write. All citations are `@ 6437203c`.

| Writer | File and trigger | Partial-write protection |
|---|---|---|
| `tools/install.ps1:127 (3. Data root folders)` | data root folders, on install | folders only |
| `tools/live-run/lock.ps1:47 (Invoke-LiveRunLockAcquire)` | `pause-measure\foreground.lock`, at a live run | `CreateNew`, no temp file; deleted at `:80` |
| `tools/live-run/report.ps1:228 (Write-LiveRunReport)` | `live-runs\<runId>\report.json`, at run end | temp, then `Move-Item` |
| `tools/live-run/report.ps1:196 (Write-LiveRunEvent)` | `run.jsonl`, per event | append |
| `tools/live-run/measure.ps1:64 (Write-LiveRunMeasureMarker)` | `live-runs\measure.done`, after the measurement | `CreateNew` only |
| `tools/drift-probe-summary.mjs:272 (writeSummary)` | `drift-probe\summary.json` | temp, then rename |
| `tools/drift-probe-summary.mjs:294 (writeSummary)` | `drift-probe\last-alert.txt`, on a new alert | none |
| `tools/drift-probe-capture.mjs:370 (step loop)` | HTML dumps under `drift-probe\`, on capture | none |
| `tools/pause-measure.ps1:364 (Add-Row)` | `pause-measure\results-<label>.jsonl` | append with retry |
| `tools/pause-measure.ps1:526 (Save-Snapshot)` | `pause-measure\snapshots\*.html` | none |
| `tools/pause-measure.ps1:1077` (install action) | `pause-measure\runner\` script and module copy | plain copy |
| `tools/check-home-s10.ps1:1729 (restore scenario)` | swaps the real `config\apps.json` | `.restore-bak` copy, restored by `:1638 (Restore-AppsJson)` |
| `tools/check-moonlight-host.ps1:935 (backupPath)` | swaps real `apps.json` and `settings.json` | `.restore-bak` |

- Other live checks also swap `apps.json`; `tools/check-browserhost-action.ps1:117 (backupPath)` is one.
- `tools/bug23-monitor.ps1:7 (.DESCRIPTION)` writes diagnostics under `MediaStation\bug23`.

## 9. Tests and commands

**Config validation**
- The unit tests are outside my area. They run in `tools/run-gates.ps1:192 (steps) @ 6437203c`: `dotnet test MediaStation.slnx --filter "Category!=Desktop"`.
- Fixtures are in `tools/samples/config/`. `tools/check-smoke.ps1:887` self-tests the check's own config rules.

**Shell focus** (`npm test` in `web/`, `web/package.json:14 (scripts) @ 6437203c`; file set at `web/vitest.config.ts:16 (test) @ 6437203c`)
- `web/shell/src/focus.test.ts:102 (applyAction) @ 6437203c`; also AppMenu `:324` and update zone `:424`.
- 14 test files in `web/shell/src`, including `bridge.test.ts:23 (bridge) @ 6437203c`.

**Page focus**
- `web/page/runtime/focus.test.ts:57 (createFocusEngine) @ 6437203c`.
- 5 files `web/page/drivers/netflix/focus-*.test.ts`, e.g. `focus-header.test.ts:159 (/browse: nagłówek) @ 6437203c`.
- Headless Edge: 9 `web/page/edge/*.edge.test.ts` files, e.g. `netflix.edge.test.ts:186 (L3 fixtures) @ 6437203c`. Command `npm run test:edge`, `web/package.json:15 (scripts) @ 6437203c`.

**Contracts**
- `web/package.json:10 (scripts) @ 6437203c`: `npm run contracts` exports from .NET (`Category=SchemaExport`), then runs `web/scripts/contracts.mjs:14`.
- `web/package.json:13 (scripts) @ 6437203c`: `npm run typecheck`, two tsconfigs.
- `web/contracts/host-literals.test.ts:10 (host literals) @ 6437203c`: checks the host's literals against the types and `tools/fixtures/page-deliver-expression.txt`.
- `web/page/runtime/envelope.test.ts:24 (parseInbound) @ 6437203c` and `bridge.test.ts:134 (bridge: komunikaty host → page) @ 6437203c`.

**All together**
- `tools/run-gates.ps1:192 (steps) @ 6437203c`: steps at `:192–201`. `.github/workflows/ci.yml:57 (Run the gate) @ 6437203c` runs `./tools/run-gates.ps1 -Ref ci`.
- `tools/run-all-check-selftests.ps1:227 (node --test) @ 6437203c`: runs `tools/*.test.mjs`.
- `AGENTS.md:62 (Web tests) @ 6437203c`: run `npm run contracts` first.

## Searched and found nothing (`@ 6437203c`, within my area)

- `git grep -i -E "uninstall|odinstal"` over `docs`, `.github`, `web`, `AGENTS.md`, `tools/install.ps1`, `tools/package.ps1`: no hits. Over `tools`, the hits are `bug23-monitor.ps1` (its own tasks) and test-task cleanup in checks and `register-drift-probe-task.ps1`.
- `git grep -i insertText -- web docs .github`: no hits.
- `git grep -E "settings\.json|input\.json" -- web` (lockfile excluded): no hits.
- Grep for `ratingPendingDays`, `windowResultTimeout` over `web tools .github docs` (samples and fixtures excluded): no hits.
- No JSON Schema for the config files is tracked in my area. `web/contracts/schema/`, `generated/` and `host/` are git-ignored (`.gitignore:5 @ 6437203c`).
