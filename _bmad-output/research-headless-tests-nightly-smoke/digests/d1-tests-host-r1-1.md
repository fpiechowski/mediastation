# Digest D1b: .NET tests, web tests, browser host, AD and DW (codebase @ 37c4012)

Paths are relative to the repository root. Nothing was run.

## 1. .NET tests

- Both projects use xunit.v3 4.0.2 and `Microsoft.Extensions.TimeProvider.Testing` (`FakeTimeProvider`), and both have `OutputType Exe`.
  - Core.Tests: `net10.0` and YamlDotNet.
  - App.Tests: `net10.0-windows`, `UseWPF`, CsWin32, System.Management.
  - Neither project references MediaStation.App. They link App source files with `<Compile Include ... Link="App\...">`.
- Size: Core.Tests has 183 `.cs` files and about 2974 `[Fact]`/`[Theory]`. App.Tests has 33 files and about 269.
- Core.Tests covers the Orchestrator, the input and audio policies, the supervisor, the updater and the contracts, on port fakes.
  - BrowserHost has 22 partial files `BrowserHostTests.*.cs`. They use the fakes `FakeLauncher : IBrowserProcessLauncher`, `FakeProcess : IHostProcess` and `FakeTransport : ICdpTransport` (`tests/MediaStation.Core.Tests/BrowserHostTests.Support.cs:412,447,516`) and `FakeTimeProvider`.
  - `FakeTransport` has `FailMethod`/`HoldMethod` (`BrowserHostTests.Support.cs:525-528`). A guard test checks that `Runtime.enable` throws (`BrowserHostTests.Cdp.cs:68`).
  - Some tests read source files (`CoreBoundaryTests`, `OskWindowSourceTests`, `SuperviseModeSourceTests`).
  - No Core test needs a desktop, WebView2, Edge, the network or Netflix.
- App.Tests runs real Win32/WPF harnesses and needs a desktop or a window station:
  - STA WPF windows: `OskWindowHarnessTests.cs:55`, `OskWindowHitTestTests.cs:23`, `PointerInputTests.cs:515`, `PowerNotificationsHarnessTests.cs:87`.
  - A real `Win32WindowManagerPort` with a message loop: `WindowManagerProbeHarnessTests.cs:13-26`.
  - `ForegroundTextSinkNotepadTests` starts real Notepad (`:1284`), takes the foreground, uses real `SendInput` (`:22-35`, `:1438`, `:1839`) and installs a `WH_KEYBOARD_LL` hook.
  - `Win32ProcessIdentityTests` and `SuperviseStartInfoTests` start real processes.
  - Network is loopback only (`HttpUpdateTransportTests.cs:10-23`).
  - No test uses WebView2, Edge, CDP or Netflix.
- The only trait is `[Trait("Category","SchemaExport")]` (`SchemaExportTests.cs:12`). There is no live or desktop category. The desktop tests skip at runtime:
  - `SkipWithoutDesktop()` waits 3 s for a non-null `GetForegroundWindow`, then calls `Assert.Skip` (`ForegroundTextSinkNotepadTests.cs:794-800`).
  - "inconclusive ... lost the foreground (DW-310)" skips: `:184, :921, :928, :970, :979, :984`.
  - `WindowManagerProbeHarnessTests.cs:24-26` skips when there is no foreground window.
  - `OskWindowHitTestTests.cs:254` skips when the left mouse button is down.
- `[Collection("ForegroundHarness")]` makes the foreground tests run one at a time (`ForegroundTextSinkNotepadTests.cs:37`).

## 2. web/ tests

- `"test": "vitest run"`, vitest 5.0.5, jsdom 30.1.3 (`web/package.json`). Playwright and Puppeteer are not dependencies. `@vitest/browser-playwright` is only an optional peer dependency (`web/package-lock.json:2243`).
- The default environment is `node`, and the jsdom environment is set per file (`web/vitest.config.ts:3-17`).
- About 1035 `it()`/`test()` calls:
  - `web/page/drivers/netflix`: 24 test files.
  - `web/page/runtime`: 16.
  - `web/shell/src`: 12.
- There are 15 fixtures in `web/page/drivers/netflix/fixtures/`:
  - 11 are sanitized real dumps, for example `<!-- Zrzut oczyszczony: browse, 2026-10-31. -->` ("cleaned dump").
  - 4 are made by hand: `limit.html`, `error.html`, `watch-series-end.html` and `watch-still-watching.html`.
  - Pipeline: `tools/netflix-dump-screens.mjs` (the raw dump stays outside the repo), then `web/scripts/sanitize-fixture.mjs` (allow-list rebuild, `:1-5`), then `fixture-guard.test.ts` / `fixture-guard.ts`.
- `check-watch-prompt.test.ts:5` and `check-recorder.test.ts:8` read the page expressions of `tools/check-netflix-dpad/page-expressions.ps1` and `helpers.ps1` and run them in jsdom.
- `bundle.dom.test.ts:1-16` builds the real IIFE with esbuild, runs it in JSDOM on the Netflix fixtures, and reads the host expression from `tools/fixtures/page-deliver-expression.txt`. `BrowserHostTests.Transport.cs` reads the same file.

## 3. Browser hosting, input, foreground

- Streaming services run in external Edge or Chrome over CDP:
  - `--remote-debugging-port` (`src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:23`) and `--user-data-dir` (`:20`);
  - `--no-first-run`, `--autoplay-policy`, `--kiosk` (`:186-189`);
  - `ProcessBrowserLauncher` (`BrowserProcess.cs:46`);
  - `CdpSession` (`CdpSession.cs:37`) over `WebSocketCdpTransport : ICdpTransport` (`:238-253`).
- WebView2 hosts only the MediaStation shell: `CoreWebView2ShellView : IShellView` (`Shell/CoreWebView2ShellView.cs:6`), `ShellWindow` (`CompositionRoot.cs:317`).
- Input:
  - D-pad, OK and Back: `Runtime.evaluate` fires a `CustomEvent` (`BrowserHost.Transport.cs:153-155,182`). The bundle is installed with `Page.addScriptToEvaluateOnNewDocument` and `Runtime.addBinding` (`BrowserHost.Cdp.cs:110-112`).
  - Trusted keys: `Input.dispatchKeyEvent` from a closed list (`BrowserHost.TrustedKeys.cs:12-36`).
  - OSK text: `Input.insertText` (`BrowserHost.TextSink.cs:14`).
  - `SendInput` only for native or foreground targets and for the Alt unlock (`Platform/Input/KeyInjector.cs:37,75`; `CompositionRoot.cs:428`).
- Foreground:
  - `Win32WindowApi.SetForeground` / `SetForegroundAttached` (`Platform/Window/Win32WindowApi.cs:76-106`).
  - The unlock order is in `WindowCommandExecutor` (`:11,255`).
  - The foreground symbols are banned outside the WindowManager (`src/MediaStation.App/BannedSymbols.txt:1,6,10`).
- Seams for fakes:
  - Core ports in `src/MediaStation.Core/Ports/Ports.cs`: `IAppHostPort` (:17), `IWebTextSink` (:74), `IForegroundTextSink` (:94), `IWindowManagerPort` (:107), `IInputRoutingPort` (:127), `IKeyInjectionPort` (:142), `IOskPort` (:154), `ITimerPort` (:177), `IActionSink` (:188).
  - App-side seams: `IBrowserProcessLauncher` (`BrowserHost.cs:14`), `ICdpTransport` (`CdpSession.cs:18`), `IHostProcess`, `IWindowApi` (`Platform/Window/IWindowApi.cs:37`), `IShellView`, `IUpdateTransport`.
  - The `BrowserHost` constructor takes every dependency as a parameter (`BrowserHost.cs:121-140`).
  - The clock is `TimeProvider` (`CompositionRoot.cs:104`).

## 4. Architecture and deferred work

Architecture file: `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`.

- AD-1 (`:82-111`):
  - a closed list of Edge flags with `--kiosk`;
  - a closed list of CDP methods;
  - `Runtime.evaluate` only as the AD-7 transport, guarded by a literal test (`:89`);
  - `Input.dispatchKeyEvent` only from `BrowserHost.TrustedKeys.cs`, with an ordering test on a fake CDP (`:92-108`);
  - Playwright, `Runtime.enable` and `--remote-allow-origins` are forbidden (`:110`).
- AD-5 (`:163-170`): the foreground handoff by minimization, then the unlock chain. "żadna metoda odblokowania nie jest pewna" (no unlock method is reliable) (`:169`).
- AD-6 (`:191-220`): the page bundle is PageRuntime plus a ServiceDriver. "Silnik zna rzędy i elementy, driver zna selektory" (the engine knows rows and elements, the driver knows selectors) (`:198`). The driver uses only the `DriverApi` (`:197`). The `limit`/`error` rules are at `:213`, and each service folder has one `manifest.json` (`:220`).
- AD-7 (`:222-325`): page protocol v1.
- AD-13 "Testy" (`:639-659`):
  - xunit on port fakes;
  - vitest is the only web runner;
  - the drivers run on sanitized DOM fixtures in jsdom;
  - `limit.html` and `error.html` are made by hand because a real `limit` cannot be triggered unattended;
  - live checks may have their own CDP client on their own browser, port and profile, with `Fetch` interception (`:643-656`);
  - a test hook in the host is rejected (`:656`);
  - smoke is at `:667`, and the version/`PortInUse`/`ProfileInUse` rules at `:679-686`.
- AD-14 (`:690-696`): commands are fire-and-forget, and time enters only through `TimeProvider`.
- AD-15 (`:728-744`): only the WindowManager changes the foreground.
- `:832` says "Nie ma osobnego projektu testów App" (there is no separate App test project). This is out of date: `tests/MediaStation.App.Tests` exists.

Deferred work: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (362 entries).

Open entries:

| Entry | Line | Summary |
|---|---|---|
| DW-86 | :842 | The real Netflix `limit` screen was never measured. |
| DW-126 | :1242 | One keydown reached the page at dpad step 13a in 1 of 66 runs. |
| DW-150 | :1507 | 24 stray keydowns at dpad step 11. |
| DW-156 | :1586 | Dpad step 14 `watch-keys-paused-left` fails now and then. |
| DW-172 | :1761 | A false `paused`/`playing` pair on the `error`, `limit` and end screens. |
| DW-211 | :2179 | A reseek waits the full 10 s. |
| DW-213 | :2203 | Three hand-written `.mjs` CDP clients; one has no `Runtime.enable` guard and no lock. |
| DW-229 | :2384 | `check-netflix-screens` step 4 fails ("nothing to click"). |
| DW-230 | :2394 | `check-netflix-pause` step 9b: `closeReady` timeout. |
| DW-252 | :2659 | A hung renderer makes `Input.insertText` frames pile up. |
| DW-255 | :2692 | Pause step 8e is red once and green once with no code change. |
| DW-262 | :2768 | Dpad step 13 (Back) failed in 2 of 3 E2E runs. |
| DW-312 | :3320 | `SimulateAlt` calls `SendInput` outside the injection queue. |
| DW-313, DW-314, DW-350, DW-360 | | OSK foreground check problems. |
| DW-322 | :3415 | The `check-browserhost-*` checks write the user's `apps.json`. |
| DW-344 | :3618 | `SuperviseStartInfoTests` is sometimes red (conhost). |
| DW-346 | :3636 | The `-SelfTest` cases do not check the exit before `Wait-ForegroundLock`. |
| DW-347 | :3645 | The merge `dotnet test` gate does not count the Notepad skips, so it can be green. |
| DW-348 | :3654 | `SingleInstanceTests` is red in the full run only. |

Done entries:

| Entry | Summary |
|---|---|
| DW-64 | The lock had no wait limit. |
| DW-96 | Red step 5 masked other failures. |
| DW-143 | Checks took the foreground without the lock. |
| DW-184 | Lock ordering in `check-smoke`. |
| DW-258 | Precondition failures exited like FAIL. |
| DW-310, DW-311 | The Notepad tests lost the foreground to an agent window. |
