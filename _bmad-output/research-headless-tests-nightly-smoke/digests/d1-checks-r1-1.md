# Digest D1a: tools/check-*.ps1, foreground lock, self-tests, fixtures, fp-e2e (codebase @ 37c4012)

Nothing was run. A citation without a path refers to the check's own file. "Module" means `tools/MediaStation.Checks.psm1`.

## Shared helpers in the module

- `Send-Key` (184-192) uses keybd_event.
- `Set-Front` (194-202) presses Alt, then calls SetForegroundWindow.
- `Send-ShellTileKey` (744-753) and `Send-AppMenuKey` (755-761) send keys to the shell.
- `Save-Evidence` (220-262) uses CopyFromScreen of the virtual screen (235).
- `Start-CheckBrowser` (1112-1130) starts the check's own Edge with `--remote-debugging-port` and `--kiosk`. It refuses a port that is a user `cdpPort` (`Get-UserCdpPorts`, 1090-1098).
- `Start-TestTask` (1587-1593) uses Start-ScheduledTask.

## Table

SI = SelfTest.

| check | app | edge/cdp | fg+input / screenshots | display/audio | Netflix account | lock | fixtures | SI |
|---|---|---|---|---|---|---|---|---|
| audio-tiles | own install; Start-Process 967 | tile 9230; stand-in 9231 (30,38) | Send-ShellTileKey 1027, Send-Key 1032, Set-Front 1370 | default audio render device required (1181) | yes: profile copy, `/watch` (29-32) | 742 | harness-audio.html | yes (85-86, 427), starts nothing |
| browserhost-action | copy, 159 | tile 9237 | keybd_event 117-119, Set-Front 278, Save-Evidence 408 | – | no (sample driver) | 303 | – | none |
| browserhost-adopt | own data root, 250 | 9237 + Fetch interceptor (63-65) | 215, 263, 1063 | – | throwaway profile (14) | 959 | – | yes (127-129, 945) |
| browserhost-cdp-reset | attaches to the running app (7-8) | 9224 (44) | no input (8); UAC (12-13) | – | the running netflix tile | none | – | yes (27-33, 129) |
| browserhost-e2e | 5 phase scripts (19-21, 546) | 9237 (100) | through the phases | – | no (sample) | through the phases (538-540) | SI .jsonl (56,117) | yes (452) |
| browserhost-errors | 188 | 9237; Edge in scenario D (443) | 213, 210, 299 | – | throwaway profile (6) | 400 | – | yes (45-48, 346-360) |
| browserhost-reconnect | 207 | 9224 (48) | 220/223/274, 278 | – | throwaway | 192 | – | yes (38-41, 153-157) |
| browserhost-reload | copy, 146 | 9237 | 331/334, 365 | – | no | 288 | – | none |
| browserhost-restart | 195 | 9237 | 217/220, 306 | – | throwaway | 393 | – | yes (50-53, 354-358) |
| browserhost-tracer | 203 | 9224 (54) | 215/218/281, 253 | the window must cover its monitor (10) | throwaway | 183 | – | yes (40-43, 130-150) |
| checks-module | no app | Edge `--headless=new` on 9228; SKIP if there is no Edge (78-80, 1249) | own WinForms window + screenshot (9, 59-62) | Win32_VideoController (823) | no | temp lock (647, 717-747) | slow-page-driver.manifest.json, hotfix-standin.html | a test in itself, a separate merge check |
| dpad-login-step, dpad-title-steps, dpad-verdict, watch-keys-prompt | nothing is started | – | stubs | – | no | – | – | run through run-check-selftests |
| foreground-report | Win32_Process.Create 341 | none | Alt+Tab 313-315, Set-Front 408, CopyFromScreen 330 | – | no | 474 | – | yes (87-124) |
| home-s10 | 1371, 1670 | about:blank Edge 1148 | default: a person presses Home (31); `-InjectHome` SendInput (50) | – | no | 1610 | SI .jsonl (114) | yes (43-47, 1595) |
| hotfix-driver | own install, 428 | Start-CheckBrowser 9232 (417) + interceptor | 478, 483 | – | "never opens the real Netflix" (10) | 348 | hotfix-standin.html; SI .jsonl (200) | yes (36-37) |
| install | own install, 441 | none (shell WebView2, 25) | none | – | no | 348 | SI .jsonl (158) | yes (43-46) |
| log-append | dotnet build/run of LogAppendCheck | – | – | – | – | – | – | none |
| moonlight-host | 1311 | – | 861, 864, 989 | monitor mode (11, 830); real Moonlight + Sunshine (14) | no | 1333 | – | yes (83-84, 531) |
| moonlight-return | 724 | – | SendInput 513, SetForegroundWindow 550, CopyFromScreen 587 | Sunshine; audio (31-32) | no | 657 | – | yes (58-60, 437) |
| native-tracer | own data root, 367 | – | 423, 453, 446 | – | no (Notepad + stand-in) | 340 | – | yes (72-74, 332) |
| netflix-dpad | `check-netflix-dpad/helpers.ps1:56` | tile 9238 (13) | keybd_event (`helpers.ps1:6-8`), mouse (`steps-08-10:46-72`), inject-power (272) | – | yes: copy, `/watch`, cookies cleared at step 17 (17-24) | 461 | – | yes (104-109, 136-142) |
| netflix-pause | 1278 | 9235 + shell 9236 (8-14) | 1606, 1848, 1589 | – | yes: plays `/watch` and restores the position (17-19) | 1787 | – | yes (86-87, 673) |
| netflix-playback | 177 | 9236 (8) | 615/619/716 | – | yes (12-14) | 570 | – | none |
| netflix-preflight | none: reads the log and processes (131-150) | no CDP | Read-Host (137) unless `-NonInteractive` | the operator confirms the sound (97) | the real profiles\netflix (140) | none | – | yes (152-169) |
| netflix-screens | 175 | 9239 (8) | 444/448 | – | yes, cookies cleared (8, 30) | 402 | – | none |
| osk-netflix | `helpers.ps1` (381-382); `foreground.ps1:384`; `moonlight-ui.ps1:232` | 9236 (14) | keybd_event 267, Set-Front 1277, Save-Evidence 1328 | moonlight-ui needs Moonlight (148-152) | web: yes (copy) | 405; `foreground.ps1:348`; `moonlight-ui.ps1:183` | osk-replay-walks.json | yes (180-186, 218-224) |
| release-package | only `--version` (8-10, 19) | – | none (9) | – | – | none | – | yes (24-25, 141) |
| run-entries | child shells (734) | – | – | – | – | – | osk-replay-walks.json (258) | through run-check-selftests |
| shell-long-title | no app (4) | Edge headless, own profile (232); Page.captureScreenshot (269) | none | – | no | none | – | yes (15-16, 67-113) |
| smoke | own data root; `--smoke` (196-201) | 9233; 9234 for profileInUse (96-100) | CopyFromScreen 289 | quality gate pageMedia height ≥1080 or width ≥1920 (30-32) | yes: copy, plays about 1 s (27-55) | 352, 822 | – | yes (105-108, 701, 797) |
| supervise | own install, 1762, 2464 | run F Edge 9233 (51-54); `-Netflix` 9239 | 1772 | – | only with `-Netflix`, no playback (69-73) | 1663 | SI .jsonl (1106) | yes (129-130) |
| update | own install, 898 | shell WebView2 CDP (13) | 869-870, 861, 863 | – | no; `-GitHub` makes one API GET (40) | 952 | SI .jsonl (496) | yes (55-56, 689) |
| pause-measure | waits until MediaStation is gone (592-593) | own Edge 9340 (108), copy (13) | Alt + SetForegroundWindow 866-868 | keeps the display awake (101-102) | yes: episode 81771640 (117-118) | writer: Enter-ForegroundLock 359-379, 605 | – | yes (59-60, 1642, 1879); not in run-all |

No `.ps1` under `tools/` mentions HDCP.

## Wait-ForegroundLock (module 321-344)

- Path and limit: `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock`, 240 min by default (53-54, 326-327).
- `Get-ForegroundLockState` (305-319) gives one of these states:
  - free: there is no file;
  - own: the pid is this process;
  - held: the pid is alive and did not start after `startedAt` (`Test-LockOwnerAlive` 271-297);
  - dead: otherwise;
  - a file that is not JSON: held when it is 5 s old or less, dead when it is older.
- free/own/dead returns `''` (332-338). Held polls every 15 s and returns a reason at the deadline (340-342).
- The function never calls exit. The caller does `if ($r) { Stop-CouldNotRun $r }`, and check-checks-module enforces this through the AST (21-31).
- Only `pause-measure.ps1` writes the lock (CreateNew JSON, 359-379).
- Limits: 30 min in smoke, install, supervise, update and hotfix; 13 min in the e2e phases (538-540).

## run-all-check-selftests.ps1

- It discovers the checks through the AST: top-level `check-*.ps1` files with `[switch]$SelfTest` (46-59), about 24 checks.
- It runs each one in 5.1, then in 7 (107-117), with `-NonInteractive`. The limit is 30 min per run (37, 129).
- It prints PASS/FAIL per run, a total and the three slowest runs. It exits 1 on any failure, an empty list or a missing pwsh (87-94, 160).
- Its header says that no self-test starts an app, Edge or Netflix (14-15).
- `run-check-selftests.ps1` (1-51) runs the named scripts and takes no lock (7).
- Self-tests that are not fully desktop-free:
  - `check-checks-module` (window, screenshot, headless Edge) is not in run-all.
  - The children of errors, reconnect, restart, tracer and moonlight-return stop at the prerequisite gate.
  - cdp-reset calls `Get-NetTCPConnection`/`SetTcpEntry`.
  - install runs the real `install.ps1` on bad packages.

## tools/fixtures/

| file | read by |
|---|---|
| check-browserhost-e2e.fixture.jsonl (28 lines) | e2e SI |
| check-home-s10.fixture.jsonl (10) | home-s10 SI |
| check-hotfix-driver.fixture.jsonl (23) | hotfix SI |
| check-install.fixture.jsonl (14) | install SI |
| check-supervise.fixture.jsonl (284) | supervise SI |
| check-update.fixture.jsonl (75) | update SI |
| harness-audio.html | audio-tiles live |
| hotfix-standin.html | hotfix live, checks-module |
| osk-replay-walks.json | run-entries, `osk-netflix/foreground.ps1`, `WindowOskPortTests.cs` |
| slow-page-driver.manifest.json | checks-module, `BrowserHostTests.PageMessages.cs:297` |
| page-deliver-expression.txt | xunit `BrowserHostTests.Transport.cs:17`, web `bundle*.test.ts` |

Only six self-tests replay `.jsonl` fixtures. The others build their data in the script.

## fp-e2e

- `.agents/skills/fp-e2e/SKILL.md` has no `references/` folder.
- Scenarios (18): the ticket's `verify`, the plan's criteria that observe a process, window, screen or log, and the `requirements`.
- A change outside these surfaces is not-applicable (20).
- The stage builds from the worktree HEAD, launches the app, runs the scenarios and records the evidence (24-28). Missing hardware or account state is not-applicable. A lock that does not free, or a machine that another session holds, is could-not-run (27).
- The project rules are in `_bmad/custom/fp-e2e.toml` (read by the lead; this is project context, not research evidence):
  - a real-process smoke test for every UI, host, input, audio, deployment or external-process story;
  - screenshots;
  - JSONL log assertions;
  - `dotnet publish` of a self-contained build;
  - the live checks `tools/check-*.ps1` that the ticket's `verify` names;
  - persistent facts: one session drives the live machine at a time; MediaStation started from a terminal does not take the foreground by itself; the Netflix account is the user's real one.

## Configuration

- Checks that swap the user's `apps.json` and restore it in `finally`: action, errors, reconnect, reload, restart, tracer, the 4 Netflix checks, osk, home-s10 `-Restore`, moonlight-host and moonlight-return.
- Checks that use their own data root or install and hash the user's config: adopt, native-tracer, smoke, install, supervise, update, hotfix and audio-tiles.
