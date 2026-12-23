# Digest: shell page (`web/shell`) — screen choice, focus, bridge, state, run-time libraries

Commit `6437203c`. All citations are `path:line (symbol) @ 6437203c`. Code was read, not run.

## 1. Which screen the page shows

- **[load-bearing]** The page picks the screen from one host field, `snapshot.screen`. `'placeholder'` gives `<Placeholder>`, `'configError'` gives `<ConfigErrorScreen errors={snapshot.configErrors}>`, and the default branch is a `never` check — `web/shell/src/App.tsx:43-53 (App) @ 6437203c`.
- Before the first snapshot, `snapshot` is `null` and the page shows an empty `<div className="screen" />` — `web/shell/src/App.tsx:38-41 (App) @ 6437203c`.
- The host enum has two values, `Placeholder` and `ConfigError` — `src/MediaStation.Core/Contracts/ShellSnapshot.cs:6-10 (ShellScreen) @ 6437203c`. Enums go out as camelCase strings — `src/MediaStation.Core/Contracts/ContractJson.cs:36 (ContractJson) @ 6437203c` (grep hit).
- Host side, `ConfigError`: when the config result has errors, the start snapshot carries `ConfigError`, the errors, no apps, `focusRequest` null, `shellOsk` false and `UpdateSnapshot.None` — `src/MediaStation.Core/Config/ShellSnapshotFactory.cs:16-26 (FromConfig) @ 6437203c`. It is built once with `rev: 0` and given to the bridge as its first snapshot — `src/MediaStation.App/CompositionRoot.cs:332,341 @ 6437203c` (grep hits; enclosing symbol not read).
- Host side, `Placeholder`: every Orchestrator snapshot has `ShellScreen.Placeholder` and an empty error list — `src/MediaStation.Core/Orchestrator/Orchestrator.cs:317-336 (Snapshot) @ 6437203c`.
- The guard checks `screen` only as a string — `web/shell/src/bridge.ts:84 (isSnapshot) @ 6437203c`. An unknown string reaches the default branch, which returns the value — `web/shell/src/App.tsx:48-52 (App) @ 6437203c`.
- Inside the placeholder screen, three parts depend on state:
  - an empty-state text when the active tab has no tiles — `web/shell/src/Placeholder.tsx:57-59 (Placeholder) @ 6437203c`;
  - the AppMenu overlay when `focus.menu !== null` — `web/shell/src/Placeholder.tsx:66-72 (Placeholder) @ 6437203c`;
  - the update button when `updateButtonView(update)` is not null — `web/shell/src/Header.tsx:44,57-64 (Header) @ 6437203c`.

## 2. Focus on directional input

**Model.**
- **[load-bearing]** `FocusState.zone` is `'tabs' | 'tiles' | 'update'`. The other fields are `activeTab`, `focusedAppId`, `memory` (last tile per tab, by `appId`), `appliedSeq` and `menu: { appId, item } | null` — `web/shell/src/focus.ts:23-42 (FocusState) @ 6437203c`.
- The start state is zone `tiles`, tab `video`, no tile, no menu — `web/shell/src/focus.ts:50-57 (initialFocusState) @ 6437203c`.
- The tabs are fixed: `['video', 'audio', 'game']` — `web/shell/src/focus.ts:11 (CATEGORIES) @ 6437203c`.
- The AppMenu is a fourth, modal focus layer with two items, `restartApp` and `closeApp` — `web/shell/src/focus.ts:45-48 (MENU_ITEMS) @ 6437203c`.

**Flow.** A bridge `action` calls `applyAction(focusRef.current, appsRef.current, action, updateRef.current)`. The page stores the result in a ref and in React state, and sends the Intent if there is one — `web/shell/src/App.tsx:28-33 (App) @ 6437203c`.

**Reducer** — **[load-bearing]** `web/shell/src/focus.ts:137-186 (applyAction) @ 6437203c`:
- Order: open menu first, then zone `update`, then the switch on `kind` — `:143-146`.
- `left`/`right` in `tabs`: the neighbour tab becomes active; no wrap at the ends — `:150-153`.
- `left`/`right` in `tiles`: the neighbour tile of the active tab, found by `appId`; with no focused tile, the first tile; no wrap — `:154-156`.
- `up`: from `tiles` to `tabs` (`focusedAppId` becomes null); from `tabs` to `update` only when `update.available` — `:158-162`.
- `down`: only from `tabs`, to the remembered tile of the tab, else the first tile; an empty tab changes nothing — `:163-167`.
- `ok`: only in `tiles`.
  - `long` opens the menu on a `background` or `failed` tile.
  - `press` on `failed` opens the menu.
  - `press` on `notRunning` or `background` gives the Intent `launchApp`.
  - Other states and `repeat` do nothing — `:168-182`.
- `back`, `home`, `keyboard`: no change — `:183-184`.
- The reducer does not check the phase of a directional action.

**Zone `update`** — `web/shell/src/focus.ts:193-205 (applyUpdateAction) @ 6437203c`: `down` goes to `tabs`; `ok` `press` with an offer in phase `idle` or `failed` gives the Intent `installUpdate`; all else does nothing.

**Menu** — `web/shell/src/focus.ts:208-228 (applyMenuAction) @ 6437203c`: `up`/`down` move between the items, clamped; `ok` `press` closes the menu and gives the item's Intent; `back`/`home` `press` close it.

**Snapshot-driven focus** — `web/shell/src/focus.ts:111-113 (applySnapshot) @ 6437203c` runs three steps in order:
- `reconcileMenu` closes the menu when `shellOsk` is true, the app is gone, its state is not `background`/`failed`, or any app is `foreground` — `web/shell/src/focus.ts:96-105 (reconcileMenu) @ 6437203c`.
- `reconcileUpdate` moves zone `update` to `tabs` when the offer is gone — `web/shell/src/focus.ts:116-118 (reconcileUpdate) @ 6437203c`.
- `applyFocusRequest` applies each `seq` once. Target `default` is the first tile in tab order; an `appId` is that tile and its tab; an unknown `appId` leaves the focus, but uses up the `seq` and closes the menu — `web/shell/src/focus.ts:78-89 (applyFocusRequest) @ 6437203c`.

**Drawing.** Focus is CSS classes from state, not DOM focus.
- Update button: `!shellOsk && zone === 'update'` — `web/shell/src/Placeholder.tsx:41 (Placeholder) @ 6437203c`.
- Tab pill: `active && zone === 'tabs' && !shellOsk` — `web/shell/src/Placeholder.tsx:45 (Placeholder) @ 6437203c`.
- Tile: `!shellOsk && zone === 'tiles' && menu === null && appId === focusedAppId` — `web/shell/src/Placeholder.tsx:62 (Placeholder) @ 6437203c`.
- Menu item: `shellOsk ? -1 : focus.menu.item` — `web/shell/src/Placeholder.tsx:70 (Placeholder) @ 6437203c`.
- The tile row moves by the CSS variable `--row-offset` — `web/shell/src/Placeholder.tsx:32-39 (Placeholder) @ 6437203c`, `web/shell/src/layout.ts:21-29 (rowOffset) @ 6437203c` (grep hit).
- The update button is a `<span>`; the comment says DOM focus never lands on it — `web/shell/src/Header.tsx:37-38 (Header) @ 6437203c`.

## 3. The bridge

**Transport.** `window.chrome.webview` with `postMessage` and a `message` listener — `web/shell/src/bridge.ts:23-33 (WebViewBridge) @ 6437203c`. The envelope is `{ v, type, payload }` — `web/shell/src/bridge.ts:15-19 (Envelope) @ 6437203c`. The version is 1 on both sides — `web/shell/src/bridge.ts:13 (PROTOCOL_VERSION) @ 6437203c`, `src/MediaStation.Core/Contracts/Envelope.cs:12 (Envelope) @ 6437203c` (grep hit).

**[load-bearing] Page → host, five kinds:**

| Type | Payload | Citation |
|---|---|---|
| `ready` | `null` | `web/shell/src/bridge.ts:180-181 (connectBridge) @ 6437203c` |
| `launchApp` | `{ appId }` | `web/shell/src/bridge.ts:120,123-137 (sendIntent, sendFocusIntent) @ 6437203c` |
| `restartApp` | `{ appId }` | same |
| `closeApp` | `{ appId }` | same |
| `installUpdate` | `{}` | same |

The host gate accepts exactly these five — `src/MediaStation.App/Shell/ShellMessageGate.cs:62-74 (Evaluate) @ 6437203c`.

**[load-bearing] Host → page, two kinds:**

| Type | Payload | Citation |
|---|---|---|
| `snapshot` | `rev, screen, configErrors, apps, focusRequest, shellOsk, update` | `src/MediaStation.App/Shell/ShellBridge.cs:153,180 (OnWebMessage, Flush) @ 6437203c`; fields `src/MediaStation.Core/Contracts/ShellSnapshot.cs:76-83 (ShellSnapshot) @ 6437203c` |
| `action` | `kind, phase, source, tsMono` | `src/MediaStation.App/Shell/ShellBridge.cs:187 (Flush) @ 6437203c`; read at `web/shell/src/bridge.ts:161-168 (connectBridge) @ 6437203c` |

- Action kinds are `up, down, left, right, ok, back, home, keyboard`; phases are `press, repeat, long` — `web/shell/src/bridge.ts:95-105 (ACTION_KINDS, ACTION_PHASES) @ 6437203c`, `src/MediaStation.Core/Contracts/Action.cs:4-36 (ActionKind, ActionPhase, Action) @ 6437203c` (grep hits).
- Nested snapshot records: `src/MediaStation.Core/Contracts/ShellSnapshot.cs:33-40 (AppSnapshot)`, `:46-50 (FocusRequest)`, `:65-69 (UpdateSnapshot) @ 6437203c`.

**Call stack, page → host:**
- `connectBridge` adds the listener and posts `ready` — `web/shell/src/bridge.ts:179-181 (connectBridge) @ 6437203c`
  - `core.WebMessageReceived` → `_bridge.OnWebMessage` — `src/MediaStation.App/Shell/ShellWindow.xaml.cs:67 @ 6437203c` (grep hit)
    - `_gate.Evaluate(json, source)` — `src/MediaStation.App/Shell/ShellBridge.cs:146 (OnWebMessage) @ 6437203c`
    - `Ready`: `_outbox.MarkReady()`, then the latest snapshot goes to the page, with log `shellReady` — `src/MediaStation.App/Shell/ShellBridge.cs:148-160 (OnWebMessage) @ 6437203c`
    - `IntentAccepted`: `_postIntent(intent)` — `src/MediaStation.App/Shell/ShellBridge.cs:163-165 (OnWebMessage) @ 6437203c`
      - Orchestrator dispatch: `InstallUpdate => OnInstallUpdate()`, `LaunchApp => OnLaunchApp`, `CloseApp => OnStop(restart: false)`, `RestartApp => OnStop(restart: true)` — `src/MediaStation.Core/Orchestrator/Orchestrator.cs:253-257 @ 6437203c` (grep hits)
    - `Rejected`: log `bridgeMessageRejected` — `src/MediaStation.App/Shell/ShellBridge.cs:166-168,237-243 (OnWebMessage, Reject) @ 6437203c`

**Call stack, host → page:**
- `bridge.Publish` and `bridge.PublishAction` are handed over — `src/MediaStation.App/CompositionRoot.cs:406-407 @ 6437203c` (grep hits)
  - Both write to the outbox and schedule one `Flush` on the UI thread — `src/MediaStation.App/Shell/ShellBridge.cs:108-125 (Publish, PublishAction, ScheduleFlush) @ 6437203c`
    - `Drain` gives the pending snapshot first (latest wins), then the Actions in order — `src/MediaStation.App/Shell/ShellOutbox.cs:110-157 (Drain) @ 6437203c`
    - `view.PostWebMessageAsJson(json)` — `src/MediaStation.App/Shell/ShellBridge.cs:259 (TrySend) @ 6437203c`
      - Page listener → `onSnapshot` or `onAction` — `web/shell/src/bridge.ts:155-177 (connectBridge) @ 6437203c`
        - Snapshot: refs for apps and update, `applySnapshot`, `setFocus`, `setSnapshot` — `web/shell/src/App.tsx:21-27 (App) @ 6437203c`

**Which Actions the host forwards** — `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs:66-78 (OnAction, IsShellAction) @ 6437203c`:
- Home `press` always goes to the Shell.
- In mode `shell`: arrows `press`/`repeat`, Ok `press`/`long`, Back `press`.
- Home `long` gives one `SendKey` and no Action — `:29-32 (OnAction)`.
- Keyboard `press` in mode `shell` opens the on-screen keyboard and returns before the forward — `:39-50 (OnAction)`.
- In mode `osk`, `OnOskAction` takes every Action — `:34-37 (OnAction)`.
- A Back exit from an app sends the Shell an Action `home` — `:153-163 (LeaveByBack)`.

**Checks that reject, page side:**
- Not an envelope, or `v !== 1`: warning, dropped — `web/shell/src/bridge.ts:157-160 (connectBridge) @ 6437203c`.
- `action` with a bad payload (kind, phase, `source` not a string, `tsMono` not a number): warning, dropped — `web/shell/src/bridge.ts:107-118,162-165 (isAction, connectBridge) @ 6437203c`.
- Any type other than `action` or `snapshot`: ignored with no warning — `web/shell/src/bridge.ts:169 (connectBridge) @ 6437203c`.
- A snapshot that fails `isSnapshot`: warning, dropped — `web/shell/src/bridge.ts:79-92,170-173 (isSnapshot, connectBridge) @ 6437203c`. It checks:
  - app fields, with `type` in `web/moonlight/native` (`:44-57`);
  - `focusRequest` (`:59-63`);
  - `update`, with `phase` in `idle/downloading/applying/failed` (`:68-77`);
  - `category` and `state` only as strings, and `configErrors` only as an array.
- `rev < lastRev`: dropped; an equal `rev` passes — `web/shell/src/bridge.ts:153,174 (connectBridge) @ 6437203c`.
- No `window.chrome.webview`: warning, nothing sent, no listener — `web/shell/src/bridge.ts:124-128 (sendIntent)`, `:147-151 (connectBridge) @ 6437203c`.
- A `focusRequest` with the applied `seq`: ignored — `web/shell/src/focus.ts:80 (applyFocusRequest) @ 6437203c`.
- No `#root`: throws `Error` — `web/shell/src/main.tsx:35-36 @ 6437203c`.

**Checks that reject, host side:**
- `readJson()` throws `ArgumentException`: rejected — `src/MediaStation.App/Shell/ShellBridge.cs:136-144 (OnWebMessage) @ 6437203c`.
- Gate — `src/MediaStation.App/Shell/ShellMessageGate.cs (Evaluate, ParseIntent) @ 6437203c`:
  - unreadable JSON `:38-45`;
  - null envelope `:47-50`;
  - source not the shell origin `:52-55`;
  - `v != 1` `:57-60`;
  - unknown type, which includes `snapshot` and `action` from the page `:73`;
  - payload not an object `:80-83`;
  - bad payload `:86-93`;
  - null intent or empty `appId` `:95-98`.
- An Action is dropped as `notReady` (no `ready` since start or since the last main-frame navigation) or `stale` — `src/MediaStation.App/Shell/ShellOutbox.cs:142-149 (Drain) @ 6437203c`. The age limit is 1000 ms — `src/MediaStation.App/Shell/ActionAge.cs:10,16-19 (ActionAge) @ 6437203c` (grep hit). The log entry is `shellActionDropped` — `src/MediaStation.App/Shell/ShellBridge.cs:189-196 (Flush) @ 6437203c`.
- A snapshot waits in the slot until `ready` — `src/MediaStation.App/Shell/ShellOutbox.cs:126-130 (Drain)`, `:90-98 (MarkReady) @ 6437203c`.
- A URI the policy does not allow is cancelled (`navigationBlocked`); an allowed main-frame navigation clears `ready` — `src/MediaStation.App/Shell/ShellBridge.cs:85-99 (OnNavigationStarting) @ 6437203c`.
- A send with no view returns false; `COMException` or `InvalidOperationException` gives `shellSendFailed` and no throw — `src/MediaStation.App/Shell/ShellBridge.cs:252-272 (TrySend) @ 6437203c`.
- Null arguments throw `ArgumentNullException` — `src/MediaStation.App/Shell/ShellBridge.cs:55-59,74,133 @ 6437203c`, `src/MediaStation.App/Shell/ShellMessageGate.cs:30 @ 6437203c`, `src/MediaStation.App/Shell/ShellOutbox.cs:53-54,69 @ 6437203c`.
- A message type named `snapshot` or `ready` throws `InvalidOperationException` (reserved names) — `src/MediaStation.Core/Contracts/MessageTypes.cs:101-104 @ 6437203c` (grep hit).

## 4. State the page keeps and state from the host

**The page keeps** (in memory only):
- **[load-bearing]** `FocusState`: zone, active tab, focused `appId`, per-tab memory, `appliedSeq`, open menu — `web/shell/src/App.tsx:11,14 (App) @ 6437203c`. The file comment says the state is ephemeral and does not go back to the host — `web/shell/src/focus.ts:1-2 @ 6437203c`.
- The last snapshot, plus ref copies of `apps` and `update` — `web/shell/src/App.tsx:10,15-16 (App) @ 6437203c`.
- `lastRev` — `web/shell/src/bridge.ts:153 (connectBridge) @ 6437203c`.
- The clock, refreshed on each minute — `web/shell/src/Header.tsx:19-32 (useNow) @ 6437203c`. The user name is a constant, `USER_NAME = 'Eliza'` — `web/shell/src/headerInfo.ts:4 @ 6437203c` (grep hit).
- `failedIcon` for each tile — `web/shell/src/Tile.tsx:16 (Tile) @ 6437203c` (grep hit).
- Stage scale CSS variables from the window size, and the class `pointer-active` with a 2000 ms timer — `web/shell/src/main.tsx:12-33 (fitStage) @ 6437203c`, `web/shell/src/stage.ts:18-25 (stageFit) @ 6437203c`.

**The host supplies:**
- All of the snapshot: `rev`, `screen`, `configErrors`, `apps[]` (`appId, category, state, title, icon, type, contentTitle`), `focusRequest` (`target, seq`), `shellOsk`, `update` (`available, version, phase`) — `src/MediaStation.Core/Contracts/ShellSnapshot.cs:33-83 @ 6437203c`.
- Each input Action.
- The host sets `_focus` at start (`default`) and on failures (an `appId`) — `src/MediaStation.Core/Orchestrator/Orchestrator.Startup.cs:75,101 @ 6437203c`, `src/MediaStation.Core/Orchestrator/Orchestrator.Failures.cs:113,203 @ 6437203c` (grep hits). Each snapshot repeats the last one — `src/MediaStation.Core/Orchestrator/Orchestrator.cs:316,333 (Snapshot) @ 6437203c`.
- `shellOsk` is `_osk is { AppId: null }` — `src/MediaStation.Core/Orchestrator/Orchestrator.cs:334 (Snapshot) @ 6437203c`.

**Derived on the page from the snapshot, with no state of its own:** tiles per tab and the "running" dot — `web/shell/src/focus.ts:14-21 (tilesOf, tabsWithBackground) @ 6437203c`.

## 5. Run-time libraries

- **[load-bearing]** `dependencies` in `web/package.json:21-26 @ 6437203c`:
  - `react` 19.3.1
  - `react-dom` 19.3.1
  - `@fontsource-variable/roboto-flex` 5.3.0
  - `@fontsource/material-symbols-rounded` 5.3.9
- Imports: `StrictMode` from `react`, `createRoot` from `react-dom/client`, and the two font CSS files — `web/shell/src/main.tsx:1-6 @ 6437203c`.
- The other non-test sources import only `react` (`useState`, `useEffect`, `useRef`, type `CSSProperties`).
- Each import from `../../contracts/generated/*` is `import type` (for example `web/shell/src/bridge.ts:5-11 @ 6437203c`), so no contract module runs.
- There is no router, no state library and no bridge library. The bridge is the WebView2 host object `window.chrome.webview` — `web/shell/src/bridge.ts:29-33 @ 6437203c`.
- Build only (`devDependencies`): `vite` 8.3.4 and `@vitejs/plugin-react` 6.1.2 — `web/package.json:27-38 @ 6437203c`, `web/shell/vite.config.ts:1-2,23-35 @ 6437203c` (target `es2022`, `base: './'`, output `dist`, dev port 5173).
- The CSP allows scripts from `'self'` and images from `'self'` and `https://icons.mediastation.example` — `web/shell/index.html:8 @ 6437203c` (grep hit). The tile icon origin is the same — `web/shell/src/tileView.ts:5 (ICONS_ORIGIN) @ 6437203c` (grep hit).

## File budget

The budget of 15 files is used. Opened with `git show 6437203c:<path>`:
- `web/shell/src/App.tsx`, `bridge.ts`, `focus.ts`, `Placeholder.tsx`, `main.tsx`, `Header.tsx`, `stage.ts`
- `web/package.json`, `web/shell/vite.config.ts`
- `src/MediaStation.Core/Contracts/ShellSnapshot.cs`
- `src/MediaStation.App/Shell/ShellBridge.cs`, `ShellMessageGate.cs`, `ShellOutbox.cs`
- `src/MediaStation.Core/Orchestrator/Orchestrator.Home.cs`
- `src/MediaStation.Core/Orchestrator/Orchestrator.cs`, lines 296-345 only

Every citation marked "grep hit" comes from `git grep -n … 6437203c`, not from a full read. Left unread:
- `web/shell/src/layout.ts`, `AppMenu.tsx`, `updateButton.ts`, `Tile.tsx`, `ConfigErrorScreen.tsx`, `tileView.ts`, `headerInfo.ts`, `configErrors.ts`, `tokens.css`, `web/shell/index.html`
- `src/MediaStation.Core/Contracts/Envelope.cs`, `MessageTypes.cs`, `ContractJson.cs`, `Action.cs`
- `src/MediaStation.App/Shell/ActionAge.cs`, `ShellWindow.xaml.cs`, `ShellNavigationPolicy.cs`, `ShellOrigin.cs`, `CoreWebView2ShellView.cs`
- `src/MediaStation.App/CompositionRoot.cs`, `src/MediaStation.Core/Config/ShellSnapshotFactory.cs`
- `Orchestrator.Update.cs`, `Orchestrator.Startup.cs`, `Orchestrator.Failures.cs`, and the rest of `Orchestrator.cs`

## Looked for and not found, or not confirmed

- **No other channel or input handler.** `git grep -n -E "useState|useEffect|useRef|useReducer|addEventListener|onClick|onKey|tabIndex|\.focus\(|localStorage|sessionStorage|fetch\(|postMessage" 6437203c -- web/shell/src web/shell/index.html` (tests left out) gives only the hits cited above. There is no `onClick`, `onKey`, `tabIndex`, `.focus(`, `localStorage`, `sessionStorage` or `fetch(`. The only listeners are the bridge `message`, `resize` and `mousemove`.
- **No third screen value.** `git grep -n "ShellScreen\." 6437203c -- src` gives two hits: `ShellSnapshotFactory.cs:21` and `Orchestrator.cs:330`.
- **No other run-time package.** `git grep -n -E "from '[^.]" 6437203c -- web/shell/src` (tests left out) gives only `react` and `react-dom/client`. `git grep -n -E "^import '|contracts/"` gives the two font CSS files, `./tokens.css` and type-only contract imports.
- **Host type string `action` not confirmed in code.** I did not read `MessageTypes.NameOf`. The evidence is `ContractJson.cs:69-71` (the name comes from `MessageTypes.NameOf`), `MessageTypes.cs:100` (camelCase of the type name), the page check `message.type === 'action'` at `bridge.ts:161`, and the gate comment at `ShellMessageGate.cs:22`.
- **Not confirmed:** whether an Orchestrator publishes snapshots when the config has errors (code around `CompositionRoot.cs:332-407` not read).
- **Not confirmed:** what `OnOskAction` sends to the Shell in mode `osk`. Only the doc comment at `Orchestrator.Home.cs:18-19,22-23` says the Shell gets nothing.
- **Generated contract types are not in the tree.** `git ls-tree -r --name-only 6437203c -- web/contracts` lists only `host-literals.d.ts` and `host-literals.test.ts`; `web/contracts/generated/*` is absent at the commit.
