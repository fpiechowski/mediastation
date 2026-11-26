# Release

A tag `v<semver>` builds the install package and publishes it as a GitHub Release. The workflow is
`.github/workflows/release.yml` (ticket 11.10, AD-13). It is the only CI of the project.

## How to make a release

1. Make sure the commit to release is on the remote branch.
2. Tag it with `v<major>.<minor>.<patch>`, or with a suffix for a prerelease, for example `v1.2.3` or `v1.2.3-rc.1`.
3. Push the tag: `git push origin v1.2.3`.

A tag that is not `v<major>.<minor>.<patch>[-<prerelease>]` stops the workflow in its first step.

A tag with a suffix (`-...`) makes a **prerelease**. GitHub's `releases/latest` skips prereleases, so a test tag such as
`v0.0.0-test.1` never reaches the Updater.

## What the workflow does

It runs on a Windows runner, in this order:

1. Reads the version from the tag (`v1.2.3` gives `1.2.3`).
2. Sets up .NET (from `global.json`) and Node 24.
3. Runs the tests of `MediaStation.Core.Tests`. It does not run `MediaStation.App.Tests`: they need a real desktop.
4. Runs the web tests in `web/`: `npm ci`, `npm run contracts`, `npm run typecheck`, `npm test`.
5. Builds the package with `tools/package.ps1 -Version <version> -OutDir artifacts`.
6. Checks the package with `tools/check-release-package.ps1`.
7. Publishes the release with `gh release create`, with two assets.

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

`package.ps1` prints the path of the zip as its last line, and writes `<zip>.sha256` next to it. It stops with exit code 1 when
`MediaStation.exe` has a `ProductVersion` other than `-Version`, or when the publish has no `page\runtime.js`.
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

## Delete a test release

```powershell
gh release delete v0.0.0-test.1 --cleanup-tag --yes
```

`--cleanup-tag` also deletes the tag on the remote. Delete the local tag with `git tag -d v0.0.0-test.1`.
