# Digest: keys of `apps.json`, `settings.json`, `input.json` @ 6437203c

All three files are defined by C# records in `src/MediaStation.Core/Config/` and checked in two stages by `ConfigValidation.Validate`. No JSON schema file or second definition exists in the tree.

## Rules common to every key (structural stage)

The tables cite these as S1–S6.

- **Files.** All three files are required; a missing file, an unreadable file or invalid JSON is an error. `src/MediaStation.Core/Config/ConfigPreflight.cs:50-55 (ConfigPreflight) @ 6437203c`, `src/MediaStation.Core/Config/ConfigPreflight.cs:77-102 (CheckFile) @ 6437203c`. `settings.json` may be `{}`: `src/MediaStation.Core/Config/Settings.cs:4-5 (Settings) @ 6437203c`.
- **Stages.** Per file: preflight, then strict deserialization (first error only), then semantic rules (all errors). The config loads only with zero errors over the three files. `src/MediaStation.Core/Config/ConfigValidation.cs:57-70 (Validate) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:85-129 (Load) @ 6437203c`.
- **Key names** are camelCase and case-sensitive: `src/MediaStation.Core/Contracts/ContractJson.cs:29 (CreateOptions) @ 6437203c`, `src/MediaStation.Core/Contracts/ContractJson.cs:45 (CreateReadOptions) @ 6437203c`.
- **S1 unknown key**: `UnmappedMemberHandling.Disallow`, reason `nieznane pole`. **[load-bearing]** `src/MediaStation.Core/Config/ConfigValidation.cs:690-695 (ConfigJson.CreateOptions) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:152-155 (StructureError) @ 6437203c`.
- **S2 duplicate key**: `AllowDuplicateProperties = false`, reason `zduplikowany klucz`. `src/MediaStation.Core/Config/ConfigValidation.cs:693 (ConfigJson.CreateOptions) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:156-165 (StructureError) @ 6437203c`.
- **S3 missing required key**: a positional record parameter with no default is required; reason `brak wymaganego pola`. `src/MediaStation.Core/Contracts/ContractJson.cs:34 (CreateOptions) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:166-172 (StructureError) @ 6437203c`.
- **S4 null**: reason `pole nie może być null`. `src/MediaStation.Core/Contracts/ContractJson.cs:33 (CreateOptions) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:177-180 (StructureError) @ 6437203c`. A `null` in `back` or `args` passes the deserializer and is caught by a semantic rule: `src/MediaStation.Core/Config/ConfigValidation.cs:367-368 (CheckBack) @ 6437203c`.
- **S5 wrong type or enum name**: numbers are strict, and an enum is read only as its exact camelCase name (no other case, no comma list, no number). Reason `zła wartość albo typ`. **[load-bearing]** `src/MediaStation.Core/Contracts/ContractJson.cs:32-36 (CreateOptions) @ 6437203c`, `src/MediaStation.Core/Contracts/ContractJson.cs:22 (ReadOptions) @ 6437203c`, `src/MediaStation.Core/Contracts/ContractJson.cs:50 (CreateReadOptions) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:181-184 (StructureError) @ 6437203c`, `tests/MediaStation.Core.Tests/ConfigValidationTests.cs:398-419 (Enum_in_other_case_comma_list_or_number_is_wrong_value) @ 6437203c`.
- **S6 null array element or null root**: reason `oczekiwano obiektu, a nie null`. `src/MediaStation.Core/Config/ConfigValidation.cs:120-124 (Load) @ 6437203c`.

## `apps.json`

Records **[load-bearing]**: `src/MediaStation.Core/Config/AppsConfig.cs:11-105 (AppsConfig, AppEntry, WebApp, MoonlightApp, NativeApp) @ 6437203c`. Semantic rules **[load-bearing]**: `src/MediaStation.Core/Config/ConfigValidation.cs:251-365 (CheckApps) @ 6437203c`.

### Root

| Key | Type; default | Allowed | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `apps` | array of entries; required | any length, also empty (`tests/MediaStation.Core.Tests/ConfigValidationTests.cs:191 @ 6437203c`) | `src/MediaStation.Core/Config/AppsConfig.cs:11 (AppsConfig) @ 6437203c` | S3, S4; null element: `src/MediaStation.Core/Config/ConfigValidation.cs:262-266 (CheckApps) @ 6437203c` | `src/MediaStation.App/CompositionRoot.cs:648 (CreateWebHost) @ 6437203c` |

### Keys of every entry type

| Key | Type; default | Allowed | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `type` | string discriminator; required | `web`, `moonlight`, `native`; need not be the first key | `src/MediaStation.Core/Config/AppsConfig.cs:26-29 (AppEntry) @ 6437203c` | unknown value: `src/MediaStation.Core/Config/ConfigValidation.cs:173-176 (StructureError) @ 6437203c`; missing: `src/MediaStation.Core/Config/ConfigValidation.cs:193-201 (NotSupportedError) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:375-379 (Describe) @ 6437203c` |
| `id` | string; required | kebab-case `^[a-z][a-z0-9]*(-[a-z0-9]+)*\z` (`src/MediaStation.Core/Config/AppIdRule.cs:12 (AppIdRule) @ 6437203c`); unique | `src/MediaStation.Core/Config/AppsConfig.cs:30 (AppEntry) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:271-278 (CheckApps) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:224 (Orchestrator constructor) @ 6437203c` |
| `category` | enum `AppCategory`; required | `video`, `audio`, `game` (`src/MediaStation.Core/Contracts/AppCategory.cs:4-9 (AppCategory) @ 6437203c`) | `src/MediaStation.Core/Config/AppsConfig.cs:30 (AppEntry) @ 6437203c` | S3, S5 | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:224 (Orchestrator constructor) @ 6437203c` |
| `title` | string; required | not empty, not only spaces | `src/MediaStation.Core/Config/AppsConfig.cs:30 (AppEntry) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:235-238 (CheckTitleAndIcon) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:224 (Orchestrator constructor) @ 6437203c` |
| `icon` | string; required | a bare file name in `config/icons`: not blank, no `..`, none of `/ \ : * ? " < > \|` and no character 0–31 (`src/MediaStation.Core/Config/ConfigValidation.cs:226-227 (InvalidIconChars) @ 6437203c`) | `src/MediaStation.Core/Config/AppsConfig.cs:30 (AppEntry) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:240-248 (CheckTitleAndIcon) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:22-27 (LoadedConfig.IconOf) @ 6437203c`, called at `src/MediaStation.Core/Orchestrator/Orchestrator.cs:224 @ 6437203c` |

A missing icon file is a warning, not a config error; the snapshot then carries `icon: null`. `src/MediaStation.App/CompositionRoot.cs:215-230 (LoadConfig) @ 6437203c`.

### `type: "web"`

| Key | Type; default | Allowed | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `service` | string; required | kebab-case, same rule as `id` | `src/MediaStation.Core/Config/AppsConfig.cs:57 (WebApp) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:284-289 (CheckApps) @ 6437203c` | `src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs:161 (LoadPageAssets) @ 6437203c` |
| `browser` | enum `BrowserKind`; required | `edge`, `chrome` (`src/MediaStation.Core/Config/AppsConfig.cs:14-18 (BrowserKind) @ 6437203c`) | `src/MediaStation.Core/Config/AppsConfig.cs:58 (WebApp) @ 6437203c` | S3, S5 | `src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs:43 (StartCoreAsync) @ 6437203c` |
| `cdpPort` | int; required | 9220–9239 (`src/MediaStation.Core/Config/ConfigValidation.cs:40-41 (ConfigValidation) @ 6437203c`); unique | `src/MediaStation.Core/Config/AppsConfig.cs:59 (WebApp) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:291-299 (CheckApps) @ 6437203c` | `src/MediaStation.App/Hosts/Browser/BrowserHost.Launch.cs:51 (StartCoreAsync) @ 6437203c` |
| `pointer` | enum `PointerPolicy`; default `blocked` | `blocked`, `allowed` (`src/MediaStation.Core/Contracts/SetInputRouting.cs:23-27 (PointerPolicy) @ 6437203c`) | `src/MediaStation.Core/Config/AppsConfig.cs:62 (WebApp) @ 6437203c` | S5 | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:377 (Describe) @ 6437203c` |

A `web` entry has no `back` key (`src/MediaStation.Core/Config/AppsConfig.cs:48 (WebApp) @ 6437203c`), so `back` there falls under S1.

### `type: "moonlight"`

| Key | Type; default | Allowed | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `host` | string or null; default absent | not empty, not only spaces; present only together with `app` | `src/MediaStation.Core/Config/AppsConfig.cs:76 (MoonlightApp) @ 6437203c` | pair: `src/MediaStation.Core/Config/ConfigValidation.cs:306-312 (CheckApps) @ 6437203c`; empty: `src/MediaStation.Core/Config/ConfigValidation.cs:315-318 (CheckApps) @ 6437203c` | `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:265-267 (BuildLaunch) @ 6437203c` |
| `app` | string or null; default absent | as `host` | `src/MediaStation.Core/Config/AppsConfig.cs:77 (MoonlightApp) @ 6437203c` | pair: same lines; empty: `src/MediaStation.Core/Config/ConfigValidation.cs:320-323 (CheckApps) @ 6437203c` | `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:265-267 (BuildLaunch) @ 6437203c` |
| `back` | string; default `key:Escape` | `home`, or `key:<name>` with name `Escape`, `Backspace` or `BrowserBack`, matched exactly (`src/MediaStation.Core/Config/BackAction.cs:24-29 (KeyNames) @ 6437203c`) | `src/MediaStation.Core/Config/AppsConfig.cs:85 (MoonlightApp) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:369-384 (CheckBack) @ 6437203c`; shape `^(home\|key:[A-Za-z0-9]+)\z` at `src/MediaStation.Core/Config/ConfigValidation.cs:212 (BackPolicy) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:378 (Describe) @ 6437203c` |
| `pointer` | enum `PointerPolicy`; default `allowed` | `blocked`, `allowed` | `src/MediaStation.Core/Config/AppsConfig.cs:87 (MoonlightApp) @ 6437203c` | S5 | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:378 (Describe) @ 6437203c` |

With both `host` and `app` absent (a JSON `null` counts as absent) the entry is in app mode. `IsAppMode` is computed and is not a file key: `src/MediaStation.Core/Config/AppsConfig.cs:80-82 (MoonlightApp.IsAppMode) @ 6437203c`.

### `type: "native"`

| Key | Type; default | Allowed | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `exe` | string; required | not empty, not only spaces | `src/MediaStation.Core/Config/AppsConfig.cs:96 (NativeApp) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:340-343 (CheckApps) @ 6437203c` | `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:169 (StartCoreAsync) @ 6437203c` |
| `args` | array of string; default `[]` | any strings; no null array, no null element | `src/MediaStation.Core/Config/AppsConfig.cs:99 (NativeApp) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:345-359 (CheckApps) @ 6437203c` | `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:170 (StartCoreAsync) @ 6437203c` |
| `back` | string; default `home` | as `moonlight` `back` | `src/MediaStation.Core/Config/AppsConfig.cs:102 (NativeApp) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:361 (CheckApps) @ 6437203c`, then `CheckBack` 369-384 | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:379 (Describe) @ 6437203c` |
| `pointer` | enum `PointerPolicy`; default `allowed` | `blocked`, `allowed` | `src/MediaStation.Core/Config/AppsConfig.cs:104 (NativeApp) @ 6437203c` | S5 | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:379 (Describe) @ 6437203c` |

Validation does not check that `exe` is a full path. The host has a start-time check at `src/MediaStation.App/Hosts/Native/NativeAppHost.cs:113 (TryAbsoluteExe) @ 6437203c` (seen as a grep hit only).

### Rules that span entries

- `id` is unique over all entries, ordinal comparison: `src/MediaStation.Core/Config/ConfigValidation.cs:254 (CheckApps) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:275-278 (CheckApps) @ 6437203c`.
- `cdpPort` is unique over the `web` entries: `src/MediaStation.Core/Config/ConfigValidation.cs:255 (CheckApps) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:296-299 (CheckApps) @ 6437203c`.
- At most one `moonlight` entry is in app mode: `src/MediaStation.Core/Config/ConfigValidation.cs:256 (CheckApps) @ 6437203c`, `src/MediaStation.Core/Config/ConfigValidation.cs:325-333 (CheckApps) @ 6437203c`.
- The order of entries is the order of tiles in the `category` tab (the code's own doc): `src/MediaStation.Core/Config/AppsConfig.cs:9 (AppsConfig) @ 6437203c`.
- `CheckApps` has no rule for a minimum number of entries, or for unique `title`, `icon` or `service`.

## `settings.json`

Record **[load-bearing]**: `src/MediaStation.Core/Config/Settings.cs:8-58 (Settings, UpdateSettings, UpdateChannel) @ 6437203c`. Semantic rules **[load-bearing]**: `src/MediaStation.Core/Config/ConfigValidation.cs:583-638 (CheckSettings) @ 6437203c`. Every key is optional.

| Key | Type; default | Allowed / range | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `ratingPendingDays` | int (days); 7 | > 0, no upper bound | `src/MediaStation.Core/Config/Settings.cs:11 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:585 (CheckSettings) @ 6437203c` | **none** (see "Not found") |
| `startingTimeout` | int (s); 30 | 1–600; must be greater than `cdpConnectTimeout` | `src/MediaStation.Core/Config/Settings.cs:14 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:586 @ 6437203c`, `:591 (CheckSettings) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:216 (Orchestrator constructor) @ 6437203c` |
| `stoppingTimeout` | int (s); 45 | 1–600 | `src/MediaStation.Core/Config/Settings.cs:17 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:587 @ 6437203c`, `:592 (CheckSettings) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:217 (Orchestrator constructor) @ 6437203c` |
| `cdpConnectTimeout` | int (s); 15 | > 0 and less than `startingTimeout`; no cap of its own | `src/MediaStation.Core/Config/Settings.cs:20 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:588 @ 6437203c`, `:610-617 (CheckSettings) @ 6437203c` | `src/MediaStation.App/CompositionRoot.cs:656 (CreateWebHost) @ 6437203c` |
| `cdpReconnectTimeout` | int (s); 30 | 1–600 | `src/MediaStation.Core/Config/Settings.cs:23 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:589 @ 6437203c`, `:593 (CheckSettings) @ 6437203c` | `src/MediaStation.App/CompositionRoot.cs:657 (CreateWebHost) @ 6437203c` |
| `foregroundSettleMs` | int (ms); 300 | 100–2000 | `src/MediaStation.Core/Config/Settings.cs:26 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:596-601 (CheckSettings) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:213 (Orchestrator constructor) @ 6437203c` |
| `pauseConfirmMs` | int (ms); 500 | 100–2000 | `src/MediaStation.Core/Config/Settings.cs:29 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:603-608 (CheckSettings) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:215 (Orchestrator constructor) @ 6437203c` |
| `windowResultTimeout` | int (s); 5 | 1–600 | `src/MediaStation.Core/Config/Settings.cs:32 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:590 @ 6437203c`, `:594 (CheckSettings) @ 6437203c` | `src/MediaStation.Core/Orchestrator/Orchestrator.cs:214 (Orchestrator constructor) @ 6437203c` |
| `moonlightExe` | string or null; null | not blank; a full Windows path, drive or UNC (`src/MediaStation.Core/Config/WindowsPaths.cs:12 (WindowsPaths) @ 6437203c`) | `src/MediaStation.Core/Config/Settings.cs:38 (Settings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:619-630 (CheckSettings) @ 6437203c` | `src/MediaStation.App/CompositionRoot.cs:691 (CreateMoonlightHost) @ 6437203c` |
| `update` | object; `{}` with the defaults below | keys `repo`, `channel` | `src/MediaStation.Core/Config/Settings.cs:40 (Settings) @ 6437203c` | S1, S4 (`tests/MediaStation.Core.Tests/ConfigValidationTests.cs:573 @ 6437203c`) | see the two rows below |
| `update.repo` | string; `fpiechowski/mediastation` | `owner/name` matching `^[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?/(?!\.\z)(?!.*\.\.)[A-Za-z0-9._-]+\z` (`src/MediaStation.Core/Config/ConfigValidation.cs:223 (GitHubRepo) @ 6437203c`) | `src/MediaStation.Core/Config/Settings.cs:47 (UpdateSettings) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:632-637 (CheckSettings) @ 6437203c` | `src/MediaStation.App/CompositionRoot.cs:400 (StartRun) @ 6437203c` |
| `update.channel` | enum `UpdateChannel`; `release` | `release`, `prerelease` (`src/MediaStation.Core/Config/Settings.cs:54-58 (UpdateChannel) @ 6437203c`) | `src/MediaStation.Core/Config/Settings.cs:50 (UpdateSettings) @ 6437203c` | S5 | `src/MediaStation.App/CompositionRoot.cs:529 (StartRun) @ 6437203c` |

Helpers: `> 0` is `src/MediaStation.Core/Config/ConfigValidation.cs:640-646 (CheckPositive) @ 6437203c`; `≤ 600` is `src/MediaStation.Core/Config/ConfigValidation.cs:670-676 (CheckAtMost) @ 6437203c` with `src/MediaStation.Core/Config/ConfigValidation.cs:48 (MaxTimeoutSeconds) @ 6437203c`.

Notes on what the code does with the values:

- **Absent `moonlightExe`**: the client path is `<ProgramFiles>\Moonlight Game Streaming\Moonlight.exe`. The file's existence is checked at host start, not by validation. `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:35-42 (DefaultExecutable) @ 6437203c`, `src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs:58-63 (ResolveExecutable) @ 6437203c`.
- **`startingTimeout` in the hosts**: the window wait is `startingTimeout − 2` clamped to 1–20 s. `src/MediaStation.App/Hosts/HostTimes.cs:28-29 (Timeout) @ 6437203c`, called at `src/MediaStation.App/CompositionRoot.cs:702 (CreateMoonlightHost) @ 6437203c` and `src/MediaStation.App/CompositionRoot.cs:720 (CreateNativeHost) @ 6437203c`.
- **Adoption window**: `cdpConnectTimeout + 3 × cdpReconnectTimeout`. `src/MediaStation.Core/Orchestrator/Orchestrator.cs:218 (Orchestrator constructor) @ 6437203c`.
- **Doc and code differ**: the summary on `Settings` names three keys capped at 600 s (`src/MediaStation.Core/Config/Settings.cs:5-6 @ 6437203c`); `CheckSettings` caps four, adding `cdpReconnectTimeout` (`src/MediaStation.Core/Config/ConfigValidation.cs:591-594 @ 6437203c`).

## `input.json`

Records **[load-bearing]**: `src/MediaStation.Core/Config/InputConfig.cs:10-149 (InputConfig, InputTiming, InputGamepad, InputDevice, GamepadButton) @ 6437203c`. Semantic rules **[load-bearing]**: `src/MediaStation.Core/Config/ConfigValidation.cs:386-494 (CheckInput) @ 6437203c`, `:501-550 (CheckHid) @ 6437203c`, `:556-576 (CheckGamepad) @ 6437203c`, `:655-668 (CheckRepeatFitsHold) @ 6437203c`.

Enum values used below:

- `ActionKind`: `up`, `down`, `left`, `right`, `ok`, `back`, `home`, `keyboard`. `src/MediaStation.Core/Contracts/Action.cs:4-14 (ActionKind) @ 6437203c`.
- `ActionSource`: `remote`, `keyboard`, `gamepad`. `src/MediaStation.Core/Contracts/Action.cs:25-30 (ActionSource) @ 6437203c`.
- `GamepadButton`: `dpadUp`, `dpadDown`, `dpadLeft`, `dpadRight`, `start`, `back`, `leftThumb`, `rightThumb`, `leftShoulder`, `rightShoulder`, `a`, `b`, `x`, `y`. `src/MediaStation.Core/Config/InputConfig.cs:133-149 (GamepadButton) @ 6437203c`.

### Root

| Key | Type; default | Allowed | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `devices` | array of device; required | any length, also empty (`tests/MediaStation.Core.Tests/ConfigValidationTests.cs:191 @ 6437203c`) | `src/MediaStation.Core/Config/InputConfig.cs:10 (InputConfig) @ 6437203c` | S3; null element: `src/MediaStation.Core/Config/ConfigValidation.cs:396-400 (CheckInput) @ 6437203c` | `src/MediaStation.Core/Input/InputPolicy.cs:154 (InputPolicy constructor) @ 6437203c` |
| `gamepadHome` | array of `GamepadButton`; required | at least 2 different buttons, no repeat | `src/MediaStation.Core/Config/InputConfig.cs:10 (InputConfig) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:478-493 (CheckInput) @ 6437203c`; S5 | `src/MediaStation.Core/Input/GamepadPolicy.cs:38-41 (GamepadPolicy constructor) @ 6437203c` |
| `gamepad` | object; the defaults of the `gamepad` table | the 14 button keys | `src/MediaStation.Core/Config/InputConfig.cs:13 (InputConfig) @ 6437203c` | null: `src/MediaStation.Core/Config/ConfigValidation.cs:558-562 (CheckGamepad) @ 6437203c`; S1 | `src/MediaStation.Core/Input/GamepadPolicy.cs:33-36 (GamepadPolicy constructor) @ 6437203c` |
| `timing` | object; the defaults of the `timing` table | the 3 timing keys | `src/MediaStation.Core/Config/InputConfig.cs:16 (InputConfig) @ 6437203c` | S1 | `src/MediaStation.Core/Input/InputPolicy.cs:148-152 (InputPolicy constructor) @ 6437203c` |

### `devices[]`

| Key | Type; default | Allowed | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `signature` | string; required | not blank; unique without regard to case; `*` only as the whole signature | `src/MediaStation.Core/Config/InputConfig.cs:117 (InputDevice) @ 6437203c`; `*` at `:129 (WildcardSignature) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:402-424 (CheckInput) @ 6437203c` | `src/MediaStation.Core/Input/InputPolicy.cs:169-171 (InputPolicy constructor) @ 6437203c` |
| `source` | enum `ActionSource`; required | `remote`, `keyboard`, `gamepad`; with signature `*` only `keyboard` | `src/MediaStation.Core/Config/InputConfig.cs:117 (InputDevice) @ 6437203c` | S5; wildcard: `src/MediaStation.Core/Config/ConfigValidation.cs:411-417 (CheckInput) @ 6437203c` | `src/MediaStation.Core/Input/InputPolicy.cs:171 (InputPolicy constructor) @ 6437203c` |
| `keys` | object, VK code → `ActionKind`; required | key `0xNN` (`^0x[0-9A-Fa-f]{2}\z`), 0x01–0xFE, no code twice in one device without regard to case; value any `ActionKind` | `src/MediaStation.Core/Config/InputConfig.cs:117 (InputDevice) @ 6437203c`; pattern at `src/MediaStation.Core/Config/ConfigValidation.cs:219 (VirtualKey) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:426-465 (CheckInput) @ 6437203c`; S4, S5 | `src/MediaStation.Core/Input/InputPolicy.cs:161-166 (InputPolicy constructor) @ 6437203c` |
| `hid` | object or null, `0x<page>:0x<usage>` → `ActionKind`; default absent | only on a `remote` device that is not `*`; page `0x000C` only; usage not `0x0000`, `0x0223`, `0x0224`; value only `keyboard`; one key per Action in a device | `src/MediaStation.Core/Config/InputConfig.cs:123 (InputDevice.Hid) @ 6437203c`; pattern at `src/MediaStation.Core/Config/ConfigValidation.cs:213-217 (HidKey) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:501-550 (CheckHid) @ 6437203c` | `src/MediaStation.Core/Input/InputPolicy.cs:173-182 (InputPolicy constructor) @ 6437203c` |

### `timing`

| Key | Type; default | Allowed / range | Defined | Rejects | One use |
|---|---|---|---|---|---|
| `longPressMs` | int (ms); 600 | > 0, no upper bound | `src/MediaStation.Core/Config/InputConfig.cs:23 (InputTiming) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:473 (CheckInput) @ 6437203c` | `src/MediaStation.Core/Input/InputPolicy.cs:150 (InputPolicy constructor) @ 6437203c` |
| `repeatDelayMs` | int (ms); 400 | > 0 and < 60000 | `src/MediaStation.Core/Config/InputConfig.cs:26 (InputTiming) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:474 @ 6437203c`, `:658-661 (CheckRepeatFitsHold) @ 6437203c` | `src/MediaStation.Core/Input/InputPolicy.cs:151 (InputPolicy constructor) @ 6437203c` |
| `repeatIntervalMs` | int (ms); 120 | > 0; `repeatDelayMs + repeatIntervalMs` < 60000 | `src/MediaStation.Core/Config/InputConfig.cs:29 (InputTiming) @ 6437203c` | `src/MediaStation.Core/Config/ConfigValidation.cs:475 @ 6437203c`, `:662-667 (CheckRepeatFitsHold) @ 6437203c` | `src/MediaStation.Core/Input/InputPolicy.cs:152 (InputPolicy constructor) @ 6437203c` |

The 60000 bound is `src/MediaStation.Core/Input/InputPolicy.cs:105 (MaxRepeatHoldMs) @ 6437203c`. `longPressMs` and `repeatIntervalMs` also go to the on-screen keyboard panel: `src/MediaStation.App/CompositionRoot.cs:477-479 (StartRun) @ 6437203c`.

### `gamepad`

Each key is `ActionKind` or `null`. An absent key takes the default; an explicit `null` turns the button off (`src/MediaStation.Core/Config/InputConfig.cs:33-34 (InputGamepad) @ 6437203c`). All 14 keys share one rejecting rule and one use:

- Rejects: S5 for a bad name; a button that is in `gamepadHome` must not have a mapping, `src/MediaStation.Core/Config/ConfigValidation.cs:565-575 (CheckGamepad) @ 6437203c`.
- Use: `src/MediaStation.Core/Config/InputConfig.cs:81-108 (InputGamepad.Mappings) @ 6437203c`, read at `src/MediaStation.Core/Input/GamepadPolicy.cs:35 (GamepadPolicy constructor) @ 6437203c`.

| Key | Default | Defined (`src/MediaStation.Core/Config/InputConfig.cs:<line> (InputGamepad) @ 6437203c`) |
|---|---|---|
| `dpadUp` | `up` | 39 |
| `dpadDown` | `down` | 42 |
| `dpadLeft` | `left` | 45 |
| `dpadRight` | `right` | 48 |
| `start` | null | 51 |
| `back` | null | 54 |
| `leftThumb` | null | 57 |
| `rightThumb` | null | 60 |
| `leftShoulder` | null | 63 |
| `rightShoulder` | null | 66 |
| `a` | `ok` | 69 |
| `b` | `back` | 72 |
| `x` | null | 75 |
| `y` | `keyboard` | 78 |

### Rules that span devices or sections

- `signature` is unique over devices, without regard to case: `src/MediaStation.Core/Config/ConfigValidation.cs:389 @ 6437203c`, `:407-410 (CheckInput) @ 6437203c`.
- One VK code in two devices must map to the same kind: `src/MediaStation.Core/Config/ConfigValidation.cs:390 @ 6437203c`, `:450-464 (CheckInput) @ 6437203c`.
- A `gamepadHome` button must have no `gamepad` mapping, and the defaults count. A combination with `a`, `b`, `y` or a d-pad button therefore needs an explicit `null` for that button: `src/MediaStation.Core/Config/ConfigValidation.cs:565-575 (CheckGamepad) @ 6437203c`.

## Looked for and not found

- **A consumer of `ratingPendingDays`.** `git grep -n -i -E "ratingPendingDays|rating_pending|RatingPending" 6437203c -- .` with the brief's exclusions gives only the definition (`Settings.cs:11`), the validation (`ConfigValidation.cs:585`), tests (`tests/MediaStation.Core.Tests/ConfigValidationTests.cs:127, 146, 158, 1327, 1707`) and the sample (`tools/samples/config/settings.json:2`). **[load-bearing]** The locator is confirmed: the value is validated and never read.
- **A schema file or second definition of the keys.** `git ls-tree -r --name-only 6437203c` filtered for `schema` gives only `tools/coverage-map.schema.md` and `tests/MediaStation.Core.Tests/SchemaExportTests.cs` (not opened). Files named `apps.json`, `input.json`, `settings.json` exist only under `tools/samples/config/`.
- **A null guard for `timing`.** `CheckInput` reads `config.Timing.LongPressMs` at `ConfigValidation.cs:473` with no guard, while `gamepad` has one at 558-562. `git grep -n -E '"timing": *null' 6437203c -- tests` gives nothing. Whether the deserializer lets `"timing": null` reach that line is not determined from the code read.
- **An upper bound** for `ratingPendingDays` or `longPressMs`, and a cap of its own for `cdpConnectTimeout`: none in `CheckSettings` or `CheckInput`.
- **A minimum count** for `apps` or `devices`: none.

## File budget

The cap of 15 files was reached:

- `AppsConfig.cs`, `Settings.cs`, `InputConfig.cs`, `ConfigValidation.cs`, `AppIdRule.cs`, `WindowsPaths.cs`, `BackAction.cs`, `ConfigPreflight.cs`
- `Action.cs`, `AppCategory.cs`, `SetInputRouting.cs`, `ContractJson.cs`
- `InputPolicy.cs` (lines 100-182), `GamepadPolicy.cs` (lines 14-46), `CompositionRoot.cs` (lines 196-244, 385-403, 470-482, 518-531, 636-724)

Beyond the cap I saw only `git grep` hits and short excerpts:

- Use-site lines in `Orchestrator.cs`, `Orchestrator.Home.cs`, `BrowserHost.Launch.cs`, `MoonlightCli.cs`, `MoonlightHost.cs`, `NativeAppHost.cs`, `HostTimes.cs`, `SmokeMode.cs`, `ShellSnapshotFactory.cs`, `InputTarget.cs` and `StrictEnumConverter.cs`. The enclosing symbol for each comes from a signature grep, not from reading the method.
- `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` lines 392-420 and 566-580.

Left unread: the three sample files under `tools/samples/config/` (so the sample values are not compared with the defaults), the body of `StrictEnumConverter.cs`, and the bodies of the use-site methods.
