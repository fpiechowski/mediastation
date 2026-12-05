# Release

A tag `v<semver>` builds the install package and publishes it as a GitHub Release. The workflow is
`.github/workflows/release.yml` (ticket 11.10, AD-13). It publishes on a tag. The gate on every push and every pull request
is a different workflow, `.github/workflows/ci.yml` (AD-20).

## How to make a release

1. Make sure the commit to release is on `master` or on a `release/*` branch, and that the branch is pushed to the remote
   before the tag.
2. Tag it with `v<major>.<minor>.<patch>`, or with a suffix for a prerelease, for example `v1.2.3` or `v1.2.3-rc.1`.
3. Push the tag: `git push origin v1.2.3`.

A tag that is not `v<major>.<minor>.<patch>[-<prerelease>]` stops the workflow in its first step. A tag on a commit that is not on
`origin/master` or on an `origin/release/*` branch stops it in its second step. Push the branch first, then the tag. This
check stops mistakes only. It is not access control: a person who can push a `release/*` branch can pass it.

If the tag was pushed before its branch, the workflow fails in step 2. Push the branch, then run the failed workflow again, or
delete the tag (see "Delete a test release") and push it again. A branch and a tag can also go in one atomic push, which
the remote accepts in full or not at all: `git push --atomic origin master v1.2.3`.

A tag without a suffix makes the **latest** release. The workflow sets it with `gh release create --latest`, so the choice does
not depend on the rule of GitHub. A tag with a suffix (`-...`) makes a **prerelease**, and never the latest release.

GitHub's `releases/latest` skips prereleases, so on the default `release` channel a test tag such as `v0.0.0-test.1` never
reaches the Updater. An instance with `"update": { "channel": "prerelease" }` in `settings.json` does get it (see "Update
channel" below). A test tag must also be on `master` or on a `release/*` branch.

## What the workflow does

It runs on a Windows runner, in this order:

1. Reads the version from the tag (`v1.2.3` gives `1.2.3`).
2. Checks that the commit of the tag is on `origin/master` or on an `origin/release/*` branch (`git merge-base --is-ancestor`). The
   checkout has the full history for this (`fetch-depth: 0`). A tag on any other commit stops the workflow here, before the gate.
3. Sets up .NET (from `global.json`) and Node 24.
4. Runs the gate: `./tools/run-gates.ps1 -Ref release`. The gate is `tools/run-gates.ps1`, the same script that `ci.yml` calls, and the
   same command repeats this step on a PC. The tests with the trait `Desktop` need a real desktop, so the gate leaves them out.
5. Builds the package with `tools/package.ps1 -Version <version> -OutDir artifacts`.
6. Checks the package with `tools/check-release-package.ps1`.
7. Publishes the release with `gh release create`, with two assets. A version without a suffix gets `--latest`. A version with a
   suffix gets `--prerelease` and no `--latest`.

If the release for the tag exists already, step 7 fails and overwrites nothing. To repeat a release, delete the release and the
tag (see "Delete a test release"), then push the tag again.

## The assets

| Asset | Content |
|-------|---------|
| `MediaStation-<version>-win-x64.zip` | The self-contained app. The files are at the top of the zip (no parent folder). The page bundle is in `page/`, the shell in `shell/`. |
| `MediaStation-<version>-win-x64.zip.sha256` | The SHA-256 of the zip, in the format of `sha256sum`. |

The `.sha256` file is one line: 64 lower-case hex characters, two spaces, the name of the zip, and LF. It is ASCII, with no BOM.
To verify a download:

```powershell
$line = (Get-Content MediaStation-1.2.3-win-x64.zip.sha256 -TotalCount 1)
$line.Substring(0, 64) -ceq (Get-FileHash MediaStation-1.2.3-win-x64.zip -Algorithm SHA256).Hash.ToLowerInvariant()
```

## Build the package on a PC

The workflow and every local check use the same script:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/package.ps1 -Version 0.0.0-test.1 -OutDir $env:TEMP\pkg
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -Version 0.0.0-test.1
```

`package.ps1` first restores `tests/MediaStation.Core.Tests`, because `dotnet publish` builds that project (the schema export of the
`BuildWeb` target) but restores only the App and Core itself, so a manual `dotnet restore` is not needed.
`package.ps1` prints the path of the zip as its last line, and writes `<zip>.sha256` next to it. It stops with exit code 1 when the restore
or the publish fails, when `MediaStation.exe` has a `ProductVersion` other than `-Version`, or when the publish has no `page\runtime.js`.
`check-release-package.ps1` builds a package by itself when it gets no `-Zip`, and then checks the zip, the `.sha256`, the entries
of the zip, the version of the exe and `MediaStation.exe --version`. `-SelfTest` runs it on synthetic data only.

## Read the version of an installed app

`MediaStation.exe --version` writes the version on stdout and exits with code 0. It takes no instance mutex, reads no
`install.json`, writes no log entry and opens no window, so it works while MediaStation runs.

The exe is a `WinExe`, so a console shows nothing when the output is not redirected. Redirect it:

```powershell
(& .\MediaStation.exe --version | Out-String).Trim()
```

Or read the file property, which holds the same text:

```powershell
(Get-Item .\MediaStation.exe).VersionInfo.ProductVersion
```

`FileVersion` is a number of four parts, so for `0.0.0-test.1` it is `0.0.0.0`. The version of the tag is in `ProductVersion`.

## The Updater

The running app finds, downloads and applies new versions itself (tickets 11.13 and 11.14, AD-4, AD-17). It checks for a release,
downloads it, verifies it and unpacks it (11.13), shows the update button on the home screen and switches to the new version
after one OK (11.14).

- **Where it looks.** `settings.json` → `update.repo` (default `fpiechowski/mediastation`, only `owner/name`) and `update.channel`
  (`release` or `prerelease`, default `release`; any other value makes the config invalid). On the `release` channel the Updater asks
  `https://api.github.com/repos/<owner>/<name>/releases/latest`. The repo is public, so it sends no token and no `Authorization`
  header. On the `release` channel a release is offered when it is not a draft or a prerelease, its tag is `v<semver>`, the version is higher than the running one,
  the version is not in `rejected-versions.json` (written by the supervisor after a rollback, ticket 11.12), and the release has both
  assets: `MediaStation-<version>-win-x64.zip` and `<zip>.sha256`. The address of each asset in the release must be under
  `https://github.com/<owner>/<name>/releases/download/`. GitHub then redirects the download to its own storage host, and the
  Updater follows up to 5 redirects (it never follows a redirect from `https` to `http`).
  An unreadable `rejected-versions.json` means no offer (`updateCheckNoUpdate` with `rejectedUnreadable`, and a `rejectedVersionsUnreadable` warning).
- **Update channel.** `update.channel` is read at start, so a change needs a restart of MediaStation. On the `prerelease` channel the Updater asks one
  page of the list of releases, `https://api.github.com/repos/<owner>/<name>/releases?per_page=30` (the last 30 releases, no paging),
  and offers the highest version that is higher than the running one, from the releases that pass the same checks as above, except that a
  prerelease is allowed. A draft is never offered, on any channel. The order of the versions is SemVer 2.0 (`1.2.0` is higher than `1.2.0-rc.1`),
  so a release wins over its own prerelease. The version never goes back: an instance on `1.3.0-rc.1` that is switched to `release` stays there
  until a release higher than `1.3.0-rc.1` comes out. The download asks the same source as the check and decides with the same rule. The
  `updateCheck` log entry has the fields `api` (the address asked), `current` and `channel` (`release` or `prerelease`). With no offer,
  `updateCheckNoUpdate` has the `reason` of the release with the highest version.
- **When.** At start and once every 24 hours. A network error, a 404 (no release) or a bad answer only writes a log entry
  (`updateCheckFailed`, `updateCheckNoRelease`, `updateCheckNoUpdate` with a `reason`). A check never changes anything on disk.
- **When it stays off.** Only an installed build checks. An exe without `install.json` (a build in `bin\`), a build against the Vite dev
  server (Debug) and an install folder whose name is not a version never ask the network. The app logs `updateChecksDisabled` once with the
  `reason` (`notInstalled`, `devServer`, `currentVersionInvalid`, `apiOverrideInvalid`, `repoInvalid`).
- **Download.** After the `installUpdate` Intent the Updater asks the source of the channel again (`releases/latest`, or the list on the `prerelease` channel; the version must still be the offer), downloads
  the `.sha256` and the zip to `<data root>\staging\`, compares the sha256 of the zip with the file, unpacks to
  `<install root>\.<version>.partial-<guid>` and moves the folder to `<install root>\<version>\`. A wrong sum is
  `commandFailed` with `updateChecksumMismatch`: no unpacking, no version folder, no file left in `staging\`. Any other failure is
  `updateDownloadFailed` with a `reason` in the `updateDownloadFailed` entry. The folder of the running version is never touched.
- **Limits.** The release JSON may be 1 MiB, the list of releases (`prerelease` channel) 4 MiB, the `.sha256` file 4 KiB and the zip 1 GiB. A check has 30 seconds and a download 15 minutes. Only one operation
  runs at a time: a check during a download is skipped (`updateCheckSkipped`), and a second download is refused (`updateDownloadFailed` with `reason: busy`).
  A leftover `.<version>.partial-<guid>` or `.<version>.stale-<guid>` folder in the install root (after a crash) is removed at the start of the next download.
- **The offer stays** until the app restarts, even when the release is withdrawn later (DW-330). A download then fails with `reason: releaseChanged` and a `cause`.
- **The `.sha256` file** is one line: `<64 hex>  <zip name>` (the `sha256sum` format that `tools/package.ps1` writes). It protects against
  a damaged download, not against a replaced release (DW-329).
- **`MEDIASTATION_UPDATE_API`** is for the live check only. It must be a loopback origin with a port (`http://localhost:<port>`,
  `http://127.0.0.1:<port>`, `http://[::1]:<port>`). The Updater then asks that server and takes assets only from the same origin. Any
  other value turns the Updater off (`apiOverrideInvalid`), so a test never reaches GitHub by accident. `settings.json` cannot change the API.
- **The button and the one OK** (ticket 11.14). The home screen shows the update button in the header only when the snapshot has
  `update.available` (no newer release, no button). The button never takes the focus by itself: the user presses Up from the tab row to
  reach it, and Down goes back to the tabs. OK on the button in the phase `idle` or `failed` sends the `installUpdate` Intent. The
  button then shows `downloading` ("Pobieram aktualizację…"). When `UpdateStaged` arrives, the Orchestrator sends one `ApplyUpdate` with
  the path of the new version folder and the phase is `applying` ("Uruchamiam nową wersję…"). OK is ignored in these two phases.
  `ApplyUpdate` makes the child exit with code 15, and the supervisor hands off to the new version, which starts on its own home screen
  with the focus as after a cold start (running apps stay in the background). A failed download (wrong sum, no network) gives the phase
  `failed`: the offer stays, the line under the button says that the download failed, no version folder is left and the running version
  keeps working. A rejected `ApplyUpdate` (for example `notSupervised`, when the exe was started by hand without a supervisor) also gives
  `failed` with the same line (DW-332), and the unpacked version folder stays on disk until the next download replaces it. The next OK
  always tries again from the download.
- **Check.** `tools/check-update.ps1` installs two versions with `-DataRoot`, serves a fake `releases/latest` from a local server and
  runs the real `MediaStation.exe` against it. Run A starts the exe of N with `--supervise`, reads the home screen through CDP (the
  button, its text, the focus), sends the keys Up, Up and Enter through the InputHub and checks the log of the whole handoff: the child of N
  ends with exit code 15, the supervisor hands off, the task points to N+1 and the child of N+1 shows a home screen with no button. The other
  runs are a wrong sum (the error state and a retry on the next OK), the same version, a rejected version and no server. With `-GitHub` it
  also does one real read-only request to the public API.

## Delete a test release

```powershell
gh release delete v0.0.0-test.1 --cleanup-tag --yes
```

`--cleanup-tag` also deletes the tag on the remote. Delete the local tag with `git tag -d v0.0.0-test.1`.
