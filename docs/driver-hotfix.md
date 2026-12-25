# Driver hotfix

A driver hotfix puts a fixed service driver on the installed MediaStation. It needs no new install and no new version. It does not stop the supervisor.

## When to use it

Use a hotfix when a service driver is wrong and a release must wait. Examples: a changed Netflix selector, or a screen that the driver does not recognize.

The next update replaces the installed `page\` folder. The hotfix is then gone. Put the same fix in the repository (step 12).

## How it works

- The host reads `page\runtime.js` and `page\drivers\<service>\manifest.json` from the disk at each start of a web app.
- The host reads `page\website.js`, the script of a website tile, from the disk at each start of a website tile and when it takes over a running one after a restart of MediaStation. You can replace it in the same way. An open page keeps the old script until its next navigation.
- "Restart" in the AppMenu stops the browser of the app and starts a new one. The new browser reads the files again.
- Only the child process is involved. The supervisor, the instance mutex and the `MediaStation.exe` file do not change.

## What a hotfix cannot change

A hotfix does not change the contracts (AD-16). The installed Core reads a closed list of messages and values.

- The host rejects a message type or a list value that the installed Core does not know. The host writes one `warn` entry, `pageMessageRejected`.
- The host ignores a new field without a trace.
- The `actionResult` target list (`PageActionTarget`) is one of these closed lists. A new target needs a Core release.

Use these replacements in a hotfix:

| New thing in the driver | Replacement in the hotfix |
|---|---|
| New `actionResult` target | `other` |
| New screen | `null` from `recognizeScreen` (after 10 s the host reports `error`) |
| Unknown playback metadata | `null` from `playbackInfo` |

A Core build that does not include ticket 11.9 logs `reason: payload` without a hint for the same case. The `unknownTarget` reason and the hint come with a Core release, not with a hotfix. The line in the page console comes with a hotfix only when the hotfix is built from a tag that has it.

If a driver returns a target that is not in the Core list, the page runtime writes one line to the console of the page: `[MediaStation] actionResult: target outside the Core list; a driver hotfix returns 'other'`. The host then writes one `pageMessageRejected` entry with `reason: unknownTarget` and a `hint` that points to this document. The host does not write the value of the target.

The test `Page_bundle_action_targets_match_the_core_list` keeps the list in `web/page/runtime/action-targets.ts` equal to the `PageActionTarget` enum.

## Procedure

1. Find the installed version. Read the `version` field of the last `start` entry in the log (`%LOCALAPPDATA%\MediaStation\logs\mediastation-<date>.jsonl`, or the logs folder of the data root). A folder with that name must exist in the install root (`%LOCALAPPDATA%\Programs\MediaStation\<version>`). This folder is `<versionDir>`.
2. Check out the tag of that version: `git checkout v<version>`. Never build a hotfix from `master`. The bundle holds the page runtime too, so a build from `master` can need a newer Core.
3. Make one fix in one driver. Do not mix other changes.
4. In `web/`, run these commands in this order:
   - `npm ci`
   - `npm run contracts` (this makes the contract types of the installed Core, so a value that the installed Core does not know does not compile)
   - `npm run typecheck`
   - `npm test`
   - `npm run build:page`
5. Set a new `driverVersion` in `web/page/drivers/<service>/manifest.json`. Use a value that is easy to find in the log, for example `<version>-hotfix.1`.
6. Make a backup of the old files. Copy `<versionDir>\page\runtime.js` and `<versionDir>\page\drivers\<service>\manifest.json` to a folder outside `<versionDir>`.
7. Copy the files into the installed version:
   - `web\page\dist\runtime.js` to `<versionDir>\page\runtime.js`
   - `web\page\drivers\<service>\manifest.json` to `<versionDir>\page\drivers\<service>\manifest.json`

   Write each file next to the old one and then move it over the old one. A start that reads an empty `runtime.js` or a half-written manifest fails with `pageAssetInvalid`. A half-written `runtime.js` is not empty, so the start accepts it and the page breaks.
8. Restart the app: open the AppMenu of the tile (long OK) and choose "Restart". "Restart" works when the app is in the background or has failed. When the app is in the foreground, send Home first. Do not stop the supervisor. All tiles of one service share one manifest and one `runtime.js`, so restart each of them.
9. Check the log. A `pageHello` entry of the tile must have the new `driverVersion`. A `cdpConnected` entry must have the `driverVersion` of the manifest.
10. Do not run `--smoke` while MediaStation runs. `--smoke` needs the instance mutex, so stop MediaStation first.
11. Roll back when the new driver is wrong: copy the backup files back and choose "Restart" again. Check that the old `driverVersion` is back in `pageHello`.
12. Put the same fix in the repository. Port the change from the tag to `master` (the driver on `master` can be different) and open a normal change there. The next update replaces `page\`, so a fix that exists only on the disk is lost.

## Check

`tools/check-hotfix-driver.ps1` proves this path on a separate install. It never uses the installed MediaStation of the user. It writes its evidence to `%LOCALAPPDATA%\MediaStation\logs\hotfix-driver-evidence-<ts>`.

The check changes `page\runtime.js` and the manifest of a test tile in a package that it installs into a temporary folder. It sends "Restart" the same way the AppMenu does. It then asserts from the log that:

- the new `pageHello` has the marker of the hotfix;
- the version folder and the hash of `MediaStation.exe` did not change;
- the supervisor and the child have the same process ids;
- no new `start` entry exists.

Run `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-hotfix-driver.ps1 -SelfTest` to run the scoring without an app.
