# Digest: analyzer A — release, CI gate, update channels (commit 0775b41)

Returned 2026-12-04 by a codebase analyzer subagent (general-purpose, Sonnet). Copied by the lead with wording kept; long lists slightly compacted. Budget: 15 files used. Not opened: `tools/run-all-check-selftests.ps1`, `tools/test-coverage-map.ps1`, `ContractJson`, `GitHubRelease.ParseList`, `UpdateEndpoint.IsAllowedAsset`, the `SupervisorRun` rollback code. Load-bearing claims marked **[LB]**.

## Q1. Release build and publish

- **Trigger.** Only a push of a tag matching `v*` starts it. `.github/workflows/release.yml:7-9 (on) @ 0775b41` **[LB]**. Job on `windows-latest`, 60-minute limit, `contents: write` (`release.yml:11-17`).
- **Version source.** The tag is the only source (`release.yml:25`).
  - `release.yml:31-34 (Read the version from the tag) @ 0775b41` **[LB]** applies `-cnotmatch '^v(\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?)$'`. A non-matching tag fails with exit 1; a match writes `version=<tag minus v>`.
  - `tools/package.ps1:63-64 (dotnet publish) @ 0775b41` **[LB]** passes `-p:Version=$Version` and `-p:IncludeSourceRevisionInInformationalVersion=false`.
  - Nothing else sets the version: no `Version` property in `src/MediaStation.App/MediaStation.App.csproj`, no `Directory.Build.props`.
- **Step order** (`release.yml:22-80`): checkout; read version; .NET from `global.json`; Node 24; gate `./tools/run-gates.ps1 -Ref release` with `exit $LASTEXITCODE` on failure (`release.yml:53-54`); package `tools/package.ps1 -Version $VERSION -OutDir artifacts` (`release.yml:59`); `check-release-package.ps1 -SelfTest` then the real check on the zip (`release.yml:65-68`); publish.
- **What is built.** Self-contained `win-x64` Release publish of `src\MediaStation.App` (`package.ps1:63-64`); zip entry by entry (`:80-87`); sha256 one line without BOM (`:98-100`); `.partial` renamed (`:101-102`).
- **Upload.** `release.yml:76-79 (Publish the GitHub Release) @ 0775b41` **[LB]** runs `gh release create $GITHUB_REF_NAME` with `MediaStation-<v>-win-x64.zip` and `.zip.sha256`; flags `--verify-tag --title "MediaStation <v>" --generate-notes`.
- **Prerelease marking.** `release.yml:78 @ 0775b41` **[LB]** adds `--prerelease` when the version string contains `-`.
- **An existing release makes `gh` fail**; nothing is overwritten (`release.yml:70` comment; `docs/release.md:31`). Seen only in comment and doc.

Checks that stop the release: tag format `release.yml:31`; `run-gates.ps1` non-zero `release.yml:54`; `package.ps1` bad `-Version` `:44`, restore `:61`, publish `:65`, no exe `:66`, `ProductVersion` mismatch `:68`, no `page\runtime.js` `:69`; `check-release-package.ps1` six steps (exit 1 FAIL, 2 could-not-run, header `:39`): sha256 `:87,:92,:93`, zip entries `:246`, versions `:259-266`, `--version` prints version and exits 0 within 30 s `:282-285`, no `start` log entry `:295`; job timeout 60 min.

## Q2. CI gate

- **Triggers.** `.github/workflows/ci.yml:6-9 (on) @ 0775b41` **[LB]**: `push` with `branches: ['**']` and `pull_request` with no filter. No `tags:` key, so a tag push triggers only `release.yml` (by GitHub filter semantics, not code).
- **CI steps** (`ci.yml:23-59`): checkout, .NET, Node 24; "Show the Edge version" exits 1 if `msedge.exe` missing (`ci.yml:49-52`); `./tools/run-gates.ps1 -Ref ci`. No Edge test step yet: `Invoke-EdgeStep` is an empty placeholder (`run-gates.ps1:904-906`).
- **Gate steps.** `$stepTable` (`tools/run-gates.ps1:154-163`): `dotnet test MediaStation.slnx --filter "Category!=Desktop"` (TRX); `dotnet-list-desktop`; `npm ci`; `npm run contracts`; `npm run typecheck`; `npm test` (JSON reporter); `selftests`; `coverage-map`. 14 pure-check steps (7 checks × PS 5.1 and 7; `:181-189`) run after `selftests`, before `coverage-map` (`:152-153`).
- **What fails a step** (`Invoke-GateStep`, `run-gates.ps1:757-897`): process does not start (`:781`), timeout 60 min default (`:132`, `:782`), non-zero exit (`:783`); `dotnet-test` no/unparseable TRX (`:786`), any failed test (`:790`); `dotnet-list-desktop` no `Discovered <n> tests` (`:805-807`); `npm-test` missing report, empty test file, any skipped/pending/todo (`:810-824`); `selftests` DW-217 line (`:826`), node skip/todo (`:838`), any `CASE SKIP` (`:851`); pure checks any skip except allowed reasons `-NoDesktop`, `deferred DW-409` (`:172`, `:879-883`, `:866-872`, `:890`); `coverage-map` no `MAP covered=… live-only=… gap=…` (`:858-864`). Every step runs regardless of earlier failures (header `:9`).
- **Verdict.** `run-gates.ps1:1311-1312 @ 0775b41` **[LB]** prints `GATE PASS`, exit 0, only if all steps OK and TRX failed=0 and skipped=0; else `GATE FAIL`, exit 1 (`:1320`). Mutex timeout (120 min) or bad log folder: `GATE FAIL` with no steps run (`:1264-1278`).

## Q3. Update check by channel

- **Channel setting.** `src/MediaStation.Core/Config/Settings.cs:44-58 (UpdateSettings, UpdateChannel) @ 0775b41` **[LB]**: `Channel` defaults to `UpdateChannel.Release`; `Repo` defaults to `"fpiechowski/mediastation"`. `CompositionRoot.cs:513` passes the channel to `Updater`. `docs/release.md:99`: read at start. Invalid values make the config invalid per `docs/release.md:90-91` only (enum converter not read).
- **Source per channel.** `src/MediaStation.App/Update/Updater.cs:312 (SourceUrl)` and `Updater.cs:318-320 (Decide)` **[LB]**: `release` asks `UpdateEndpoint.cs:43` (`/releases/latest`) and evaluates only `releases[0]` with `UpdateOffer.Decide`; `prerelease` asks `UpdateEndpoint.cs:46` (`/releases?per_page=30`) and calls `UpdateOffer.Choose`.
- **`UpdateOffer.Decide` order** (`src/MediaStation.Core/Update/UpdateOffer.cs:37-81`): draft → `draft` (`:37`); prerelease on Release channel → `prerelease` (`:42`); tag must start with `v` and `VersionFolder.IsValidName` → `badTag` (`:47`); `VersionOrder.Compare(version, current) <= 0` → `notNewer` (`:53`); rejected list null → `rejectedUnreadable` (`:58`); version in rejected list → `rejected` (`:63`); zip or sha missing → `noAssets` (`:71`); asset URL not allowed → `assetUrlRejected` (`:76`).
- **`Choose`** (`UpdateOffer.cs:98-107`) **[LB]**: runs `Decide` with the Prerelease channel on every release, keeps the highest accepted version; tie → first (`:103`); no offer → reason of the highest valid-tag release, else `badTag` (`:112-121`). A rejected top version falls through to the next acceptable one on `prerelease`; on `release` no fallback beyond `releases[0]`.
- **Older or equal.** `notNewer` on both channels, also when current is a prerelease (`UpdateOffer.cs:28-29`, `:53`). The offer never goes back.
- **Comparison.** `src/MediaStation.Core/Update/VersionOrder.cs:13-52 (Compare)` **[LB]**: core numeric (`:23-30`, `:87-94`); no suffix beats same core with suffix (`:33-35`), so `1.2.0 > 1.2.0-rc.1`; suffix identifiers compared one by one, numeric numerically (`rc.2 < rc.10`), numeric < alphanumeric, alphanumeric ordinal (`:68-84`); shorter list older when shared equal (`:51`). `VersionFolder.cs:22` accepts `^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?\z`; no `+build`. `Compare` throws on invalid names (`:54-59`); current version validated by `UpdateGate.cs:30` (`currentVersionInvalid`).
- **Rejected versions.** `RejectedVersions.cs:25` names `rejected-versions.json`; supervisor writes it on rollback (`:19-21`). `Updater.cs:369-395 (ReadRejected)` **[LB]**: no file → empty list; IO/parse failure → `rejectedVersionsUnreadable`, null, no offer. Exact case-sensitive match (`UpdateOffer.cs:63`); `RejectedVersions.Add` case-insensitive (`RejectedVersions.cs:106`). `ClearOnReady` (`RejectedVersions.cs:127-140`) removes the running version's entry when ready, and `configErrors` entries when a config file was written after the rejection.
- **Download.** `Updater.cs:437-442` re-fetches and re-decides; a different result fails with `releaseChanged`.
- **Log.** `updateCheck` carries `api`, `current`, `channel` (`Updater.cs:256-261`).

## Looked for, not found

- No `workflow_dispatch`, no other workflow files (`git ls-tree .github`), and no step in `release.yml` that checks the tag's branch or that CI passed for the commit.
- No code path where `release` considers any release other than `releases[0]`.
