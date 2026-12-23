# Locator digest: `src/MediaStation.App`, `tests/MediaStation.App.Tests` @ 6437203c

Paths are relative to the repository root.

## 1. Config load, validation, failure reaction (how)

**Read and validate**
- `src/MediaStation.App/CompositionRoot.cs:201 (LoadConfig) @ 6437203c`: reads `ConfigPreflight.RequiredFiles`, calls `ConfigValidation.Validate` (in Core), and logs each error as `configError {file,path,reason}`. With `checkIcons`, a missing tile icon is only the warning `appIconMissing` (215-230).
- `src/MediaStation.App/Config/ConfigFileReader.cs:22 (Read) @ 6437203c`: `File.ReadAllText`. I/O exceptions become a `ConfigFileState` through `ConfigFileState.FromReadError`.
- `LoadConfig` has three callers, all at start: `CompositionRoot.cs:249` (calibration), `:320` (smoke), `:329` (normal run).

**Normal run with errors**
- `src/MediaStation.App/CompositionRoot.cs:327 (StartRun) @ 6437203c`: builds the snapshot with `ShellSnapshotFactory.FromConfig` (332) and shows the shell window (348). With `Config == null` it returns at 352-355, so the process stays alive with no Orchestrator, input hub, WindowManager, audio router or Updater. The comment at 351 says the shell gets `ConfigError`.
- `src/MediaStation.App/Shell/ShellBridge.cs:205 (LogSnapshotPublished) @ 6437203c`: a snapshot with `ConfigErrors` that reaches a ready page fires `onConfigBlocked`, not the home-screen readiness signal.
- `src/MediaStation.App/Supervise/ReadinessSignal.cs:48 (SignalConfigBlocked) @ 6437203c`: sets the supervisor's config-blocked event. The comment says a supervisor on probation then fails the start at once.
- `src/MediaStation.App/Supervise/VersionFolderStore.cs:146 (ConfigFolderStamp) @ 6437203c`: the supervisor reads the newest write time in `config\`; it does not read the content.

**Other modes**
- `CompositionRoot.cs:250 (StartCalibration)`: exit code from `StartDecision.CalibrationExit`, no window.
- `src/MediaStation.App/Smoke/SmokeMode.cs:50 (ReportAsync) @ 6437203c`: `SmokeFlow.ConfigInvalid`.
- `src/MediaStation.App/Config/CheckConfigMode.cs:21 (Run) @ 6437203c`: `--check-config [folder]` prints the report lines to stdout and exits with its code. It takes no mutex, writes no log and opens no window. An unusable folder name makes every file unreadable (60-67).

**`install.json`** (read before the config files)
- `src/MediaStation.App/CompositionRoot.cs:104-109 (Start) @ 6437203c`: an invalid file ends the process with `ExitCode.InstallInvalid`, before any log or mutex.
- `src/MediaStation.App/Config/InstallFileReader.cs:19 (Read) @ 6437203c`: returns `Text`, `Missing` or `Unreadable`.

**Not in the area:** the rules for malformed JSON, unknown fields and out-of-range values (`ConfigValidation`, in Core), and the drawing of the error screen (`web/shell`).

## 2. Keys of `settings.json` and `input.json` (where)

**No key is defined in this area.** A grep for the config record types found only uses. Full types, defaults and allowed ranges must come from Core.

**`settings.json` keys used here**

| Key | What the area shows | Use (`@ 6437203c`) |
|---|---|---|
| `update.repo` | string, nullable parameter | `src/MediaStation.App/CompositionRoot.cs:400 (StartRun)` |
| `update.channel` | enum `UpdateChannel`: `Release`, `Prerelease` | `src/MediaStation.App/CompositionRoot.cs:529 (StartRun)` |
| `cdpConnectTimeout` | seconds | `src/MediaStation.App/CompositionRoot.cs:656 (CreateWebHost)` |
| `cdpReconnectTimeout` | seconds | `src/MediaStation.App/CompositionRoot.cs:657 (CreateWebHost)` |
| `moonlightExe` | path or null; null means `%ProgramFiles%\Moonlight Game Streaming\Moonlight.exe` (`MoonlightCli.cs:58-64`) | `src/MediaStation.App/CompositionRoot.cs:691 (CreateMoonlightHost)` |
| `startingTimeout` | int seconds; the window wait is this minus 2, clamped to 1–20 s (`src/MediaStation.App/Hosts/HostTimes.cs:28`) | `src/MediaStation.App/CompositionRoot.cs:702, :720` |
| `stoppingTimeout` | seconds; a comment gives default 45 s (`MoonlightHost.cs:67`) | `src/MediaStation.App/Smoke/SmokeMode.cs:61 (ReportAsync)` |

**`input.json` keys**

| Key | What the area shows | Use or sighting (`@ 6437203c`) |
|---|---|---|
| `timing.longPressMs` | int ms | `src/MediaStation.App/CompositionRoot.cs:478 (StartRun)` |
| `timing.repeatIntervalMs` | int ms | `src/MediaStation.App/CompositionRoot.cs:479 (StartRun)` |
| `devices[].signature`, `.source`, `.keys` | sample values `VID_…&PID_…` or `*`; `remote` or `keyboard`; hex VK to action name | `tests/MediaStation.App.Tests/InputConfigFileTests.cs:19-28 (Json)` |
| `devices[].hid` | HID usage codes | `tests/MediaStation.App.Tests/InputHubOskBackTests.cs:233` |
| `gamepad` | button name to action name | `tests/MediaStation.App.Tests/InputHubOskBackTests.cs:239` |
| `gamepadHome` | array of button names | `tests/MediaStation.App.Tests/InputConfigFileTests.cs:26` |

- The whole `InputConfig` goes to `InputPolicy` (`CompositionRoot.cs:628`) and `InputCalibration` (`:257`), both in Core.
- A test loads the sample `tools/samples/config/input.json` (`InputHubOskBackTests.cs:263`), which is outside the area.

## 3. Shell page and host bridge (how)

**Not in the area:** `web/shell` screen selection and focus movement. Only the host side is here.

**Message kinds** (envelope `{v,type,payload}`)

| Direction | Types |
|---|---|
| host to UI | `snapshot`, `action` |
| UI to host | `ready`, `launchApp`, `restartApp`, `closeApp`, `installUpdate` |

- `src/MediaStation.App/Shell/ShellMessageGate.cs:35 (Evaluate) @ 6437203c`: checks origin and version, then accepts the five inbound types (62-73); all others are rejected.
- `src/MediaStation.App/Shell/ShellBridge.cs:131 (OnWebMessage) @ 6437203c`: `ready` returns the latest snapshot, an intent goes to the Orchestrator, a rejection logs `bridgeMessageRejected`.
- `src/MediaStation.App/Shell/ShellBridge.cs:173 (Flush) @ 6437203c`: sends snapshots and actions.
- `src/MediaStation.App/Shell/ShellOutbox.cs:110 (Drain) @ 6437203c`: latest snapshot first, then actions in order. Actions are dropped as `notReady` or `stale`.
- `src/MediaStation.App/Shell/ShellWindow.xaml.cs:39 (OnLoaded) @ 6437203c`: WebView2 setup, virtual hosts for shell and icons, message and navigation wiring (65-72).
- `src/MediaStation.App/Shell/ShellOrigin.cs:23-31 (ShellOrigin) @ 6437203c`: `http://localhost:5173/` in Debug, otherwise `https://shell.mediastation.example/index.html`.
- `src/MediaStation.App/CompositionRoot.cs:406-407 (StartRun)` and `src/MediaStation.App/Orchestrator/OrchestratorLoop.cs:508-517`: the loop publishes the snapshot, then the actions for the shell.

The browser-app page bridge is a separate channel (`Hosts/Browser/BrowserHost.PageMessages.cs` and `.Transport.cs`), not the shell bridge.

## 4. Text input and on-screen keyboard (how)

The keyboard is a native WPF window, not part of the web shell.

**Create**
- `src/MediaStation.App/CompositionRoot.cs:373-388 (StartRun) @ 6437203c`: creates the window once, parked off screen.
- `CompositionRoot.cs:458-487`: `WindowOskPort`, or `WindowlessOskPort` if the window failed.

**Open**
- The decision is in Core and not in the area. Inputs from the area:
  - Actions: `CompositionRoot.cs:617-631` (`ActionPump`, `OrchestratorActionSink`, `InputHub`).
  - Page field focus: `src/MediaStation.App/Hosts/Browser/BrowserHost.PageMessages.cs:135-142 @ 6437203c` posts `PageTextFocusReported`.
- `src/MediaStation.App/Orchestrator/CommandRouter.cs:160-171 (Dispatch) @ 6437203c`: `ShowOsk`, `HideOsk`, `SetOskTarget`, `SendOskAction`. `SendPageOsk` goes to the page (135-139, then `BrowserHost.Transport.cs:135 (SendOsk)` and `:237 (DeliverOskAsync)`).
- `src/MediaStation.App/Platform/Window/WindowOskPort.cs:440 (OnShow) @ 6437203c`: sets the target, presents the panel, asks the WindowManager to show it.

**Drive**
- `src/MediaStation.App/Shell/OskPanelController.cs:359 (Deliver) @ 6437203c`: remote and gamepad actions; drops closed, stale or wrong `showId`. Pointer at `:176 (Pointer)`, hold at `:291 (Tick)`.
- `src/MediaStation.App/Shell/OskPanelModel.cs:183 (Apply) @ 6437203c`: arrows move, OK types, long OK opens variants or repeats delete, Back closes. Layout at 124-125 and `:406 (BuildLayer)`.

**Close**
- `WindowOskPort.cs:746 (Perform)`: posts `OskCloseRequested` (Back or Done). The panel hides only on `HideOsk` (`:231 (Hide)`).
- `WindowOskPort.cs:909 (TargetAccepts)`: `TargetLost` when the target window changed owner or lost the foreground.

**Who receives the text**
- `WindowOskPort.cs:776 (Type)` and `:815 (Delete)`: choose by target kind `Web`, `Foreground` or `None` (`None` types nothing).
- Web: `src/MediaStation.App/Hosts/Browser/BrowserHost.TextSink.cs:30 (InsertText)` uses CDP `Input.insertText`; `:97 (DeleteBackward)` sends a Backspace key pair.
- Foreground window: `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs:67 (TypeText)`, then the shared `InputInjectionQueue` and `SendInput`.
- No web sink: `src/MediaStation.App/Hosts/MissingWebTextSink.cs:13`.

## 5. Update check, choice, apply and channel (how)

**Channel path:** `config.Settings.Update.Channel`, then `CompositionRoot.cs:529`, then `src/MediaStation.App/Update/Updater.cs:67, :79 (Updater)`, then `:312 (SourceUrl)`, `:318 (Decide)`, `:330 (FetchReleaseAsync)`.

**Enable**
- `src/MediaStation.App/Update/UpdaterSetup.cs:16 (Resolve) @ 6437203c`: needs an installed, non-dev build and a valid endpoint. An environment override (`UpdateEndpoint.OverrideVariable`) is read at `CompositionRoot.cs:401`.

**Check and choose**
- `CommandRouter.cs:175-180`: `CheckForUpdate` and `DownloadUpdate` go to the Updater. When a check is triggered is decided in Core.
- `Updater.cs:254 (CheckCoreAsync)` posts `UpdateAvailable`.
- `Updater.cs:315 (Decide)`: `release` uses `releases/latest` with `UpdateOffer.Decide`; `prerelease` uses the release list with `UpdateOffer.Choose`. Rejected versions are excluded (`:369 (ReadRejected)`).
- `src/MediaStation.App/Update/HttpUpdateTransport.cs:31, :59, :89 @ 6437203c`: GET with no `Authorization`, up to 5 redirects.

**Download**
- `Updater.cs:399 (DownloadCoreAsync)`: re-checks the offer, gets the `.sha256` and then the zip into `staging\`, verifies, unpacks beside the running version, and requires the exe.
- `Updater.cs:562 (Place)`: swaps the folder in and posts `UpdateStaged`.

**Apply**
- `src/MediaStation.App/Supervise/ApplyUpdateExecutor.cs:55 (Apply) @ 6437203c`: needs a supervisor and a task name, writes `staging\handoff-<pid>.json`, exits with `ExitCode.ApplyVersion`.
- `src/MediaStation.App/Supervise/SuperviseMode.cs:22 (Start) @ 6437203c`: wires the ports for `SupervisorRun`, where the switch and rollback logic lives (Core).
- `src/MediaStation.App/Supervise/SupervisorHandoffPlatform.cs:66 (ReadRequest), :81 (RepointTask), :88 (StartSupervisor)`.
- `src/MediaStation.App/Platform/System/ScheduledTaskAction.cs:21 (Repoint)`: rewrites the task's single action.
- `src/MediaStation.App/Supervise/VersionFolderStore.cs:50 (Busy), :79 (Delete)`: cleanup of old versions.

**Manual apply**
- `src/MediaStation.App/Supervise/ApplyVersionMode.cs:55 (RunAsync)` (`--apply-version`).
- `src/MediaStation.App/Supervise/ApplyVersionRequestWatcher.cs:70 (Take)`.

## 6. Install, repair, remove, release (how)

**`tools/install.ps1` and the release workflow are outside the area, and nothing here describes their steps.** Related facts in the app:
- `src/MediaStation.App/Config/InstallFileReader.cs:16 (PathBesideVersionFolder) @ 6437203c`: `install.json` sits one level above the version folder.
- `src/MediaStation.App/CompositionRoot.cs:784 (InstallContextFor)`: the parent folder is the install root, the folder name is the version, and `TaskName` comes from `install.json`.
- `src/MediaStation.App/Platform/System/ScheduledTaskAction.cs:53 (Repoint)`: updates the task with an interactive-token logon.
- `src/MediaStation.App/app.manifest:7 (requestedExecutionLevel) @ 6437203c`: `asInvoker`.
- `src/MediaStation.App/MediaStation.App.csproj:87 (Target BuildWeb) @ 6437203c`: publish output includes `shell\`, `page\runtime.js`, driver manifests (84) and font licences (48-49 region).

## 7. Moonlight entry (how)

**Start**
- `src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs:330 (StartCoreAsync) @ 6437203c`: resolves the exe, reports an existing client if any (351), starts the process, waits for the window, and on failure kills the tree.
- `MoonlightHost.cs:777 (FailWith)`: `ClientNotFound` or `WindowNotFound`.

**What is passed**
- `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:230 (BuildArguments)`: `stream <host> <app> --display-mode borderless --mute-on-focus-loss`.
- App mode passes no arguments (`:259 (BuildLaunch)`).
- `:299 (EnvironmentToRemove)`: strips `MEDIASTATION_*`; the working directory is the exe folder.
- `:282 (BuildQuitArguments)`: `quit <host>`.

**Adopt**
- `MoonlightHost.cs:307 (ProbeCore)` and `:443 (TryAdopt)`.
- `MoonlightCli.cs:427 (AdoptionRoots)`, `:500 (AppModeAdoptionRoots)`: match image path and command line.
- `src/MediaStation.App/Hosts/ProcessAppHost.cs:332 (TryAdopt)`.

**Foreground**
- The host never raises windows; it reports `AppWindowAttached` (`ProcessAppHost.cs:315 (ReportStarted)`).
- `src/MediaStation.App/Platform/Window/WindowCommandExecutor.cs:181 (Activate), :266 (TakeForeground)`: direct, then `AttachThreadInput`, then Alt and retry.
- `src/MediaStation.App/Platform/Window/Win32WindowApi.cs:77 (SetForeground)` and 82-108.

**Stop**
- `MoonlightHost.cs:284 (StopSessionAsync), :507 (StopSessionWithQuitAsync)`: `quit` ends on client exit, a host answer, or a vanished stream window. The limit is 30 s (`:56`), the settle time 3 s (`:63`).
- App mode sends `WM_CLOSE` to the Qt window (`:160 (CloseTarget)`).
- `ProcessAppHost.cs:279 (CloseAndKillAsync)`: close, then kill the tree.

**What is read from the client**
- Window classes (`MoonlightCli.cs:469 (PickAppWindow)`).
- Exit code, app mode only (`MoonlightHost.cs:184 (ExitCodeOf)`).
- `%TEMP%\Moonlight-*.log` (`MoonlightCli.cs:138 (ReadClientLogLines)`, `:188 (ReadClientLogLinesSince)`, `:206 (IsQuitAnswered)` for `status_code` 200).

## 8. Run-time writers under the data root, logs excluded (what touches)

Folder names: `src/MediaStation.App/DataPaths.cs:13-46 (DataPaths) @ 6437203c`.

| File | Writer (`@ 6437203c`) | Trigger | Partial-write protection |
|---|---|---|---|
| `config\input.json` and `.bak` | `src/MediaStation.App/Calibration/InputConfigFile.cs:26 (ReplaceText)` | `--calibrate-input --pick-keyboard` (`CompositionRoot.cs:291-292`) | `.tmp`, then `File.Replace` with backup |
| `audio-muted.json` | `src/MediaStation.App/Platform/Audio/AudioMuteJournalFile.cs:47 (Write)`, via `AudioMuteJournal.cs:252 (Write)` | muted set changes or cleanup (`AudioRouterEngine.cs:170 (Sweep)`, `:273 (UnmuteAll)`, `:309, :376 (ClearStaleMutes)`) | `.tmp`, flush to disk, move over |
| `rejected-versions.json` | `src/MediaStation.App/Supervise/VersionFolderStore.cs:128 (Write)` | `SupervisorRun` (Core) | `AtomicFile` |
| probation file | `VersionFolderStore.cs:178 (Write), :189 (Delete)` | `SupervisorRun` (Core) | `AtomicFile` |
| `staging\handoff-<pid>.json` | `ApplyUpdateExecutor.cs:83 (Apply)`; deleted at `SupervisorHandoffPlatform.cs:75` | `ApplyUpdate` command | `AtomicFile` |
| `staging\` apply-version request | `ApplyVersionMode.cs:74 (RunAsync)`; deleted at `:91` or `ApplyVersionRequestWatcher.cs:49, :85` | `--apply-version` | `AtomicFile` |
| `staging\` zip and `.sha256` | `Updater.cs:534 (DownloadAsync)`, `HttpUpdateTransport.cs:77` | `DownloadUpdate` | `.partial`, then move; deleted in `finally` (512-525) |

- `src/MediaStation.App/Supervise/AtomicFile.cs:13 (WriteAllText) @ 6437203c`: writes `.tmp` and moves over, with no explicit disk flush.
- **External writers:** WebView2 writes `webview2\` (`ShellWindow.xaml.cs:43-45`). The browser writes `profiles\<appId>` (`BrowserHost.Launch.cs:50-51`, `BrowserLaunch.cs:184`). The app also creates `config\icons\` (`ShellWindow.xaml.cs:53`).
- The Updater also writes version folders under the install root, not the data root (`Updater.cs:483, :562`).

## 9. Tests and commands (how)

- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj:4, :19, :27 @ 6437203c`: xunit.v3 executable. It references only Core and links selected App source files (from about line 40).
- **Not linked, so not tested by this project:** `ShellBridge`, `ShellMessageGate`, `ShellOutbox`, `ConfigFileReader`, `CheckConfigMode`, `CommandRouter`, `MoonlightHost`, `MoonlightCli`.
- **Config-related tests:** `InputConfigFileTests.cs:15`, `InstallFileReaderTests.cs:7`, and `InputHubOskBackTests.cs:479-491 (LoadSampleInput)`, which validates the sample config and expects no errors. No test of validation errors is here.
- **Focus movement:** no shell-page test is here. On-screen keyboard tests are `OskKeyShapeTests.cs:18` and `OskWindow*Tests.cs`, all `[Trait("Category","Desktop")]`.
- **Other Desktop-trait tests:** `ForegroundTextSinkNotepadTests`, `InputHubPointerProbeTests`, `WindowManagerProbeHarnessTests`.
- **Host–page contracts:** `src/MediaStation.App/Hosts/Browser/BrowserHost.Transport.cs:156-164 (DeliverPrefix, DeliverSuffix) @ 6437203c`: literals exported to `web/contracts/host/host-literals.json` by the `SchemaExport` test category.
- **Only command recorded in the area:** `src/MediaStation.App/MediaStation.App.csproj:91`: `dotnet test --project <Core.Tests> --no-build --no-restore -c <cfg> --filter Category=SchemaExport`, with npm contract and build steps at 93-111. Commands for the other tests are not in the area.

## Searched and not found (`git ls-tree` / `git grep` at `6437203c`, area only)

- Definitions of the config records and keys: `InputConfig|SettingsConfig|AppSettings|Settings\.` gave uses only.
- `install\.ps1|release\.yml|workflow`: the only hit is a mention of `tools/check-install.ps1` in `tests/MediaStation.App.Tests/adr-supervisor-stand-in-startup-hook.md:5`.
- `moveFocus|focus-ring|web/shell`: only comments and build notes, no focus logic.
- Config hot reload: `FileSystemWatcher(` occurs only in `ApplyVersionRequestWatcher.cs:58`, on `staging\`.
