# Release

A tag `v<semver>` builds the install package and publishes it as a GitHub Release. The workflow is
`.github/workflows/release.yml` (ticket 11.10, AD-13). It publishes on a tag. The gate on a push of `master` or `release/*`
and on a pull request is a different workflow, `.github/workflows/ci.yml` (AD-20, see "Continuous integration"). The release
goes to this repository and, when it is set up, to a public releases repository (see "Repositories and settings", AD-33).

A stable release contains only the features that the user accepted. `master` also holds features with no acceptance, so a
release does not always come straight from `master`. On release day a release line `release/x.y` is cut from `master`, and the
merges of tickets with no verdict `accepted` are reverted on it. The source of this method is
`_bmad-output/research-release-strategy/research-release-strategy.md`, sections 6.1 to 6.4 (option a1, the user's decision of
2026-12-05).

Only the user decides a `v<semver>` tag, because the tag publishes a GitHub Release (`AGENTS.md`, "Decisions").

## Versions and channels

| Tag | Made from | GitHub Release | Who gets it |
|-----|-----------|----------------|-------------|
| `vX.Y.0-dev.N` | a commit of `master` (edge) | prerelease | instances on the `prerelease` channel |
| `vX.Y.Z-rc.N` | the tip of `release/X.Y` (a candidate) | prerelease | instances on the `prerelease` channel |
| `vX.Y.Z` | the tested `-rc.N` commit of `release/X.Y`, or a commit of `master` (the short path) | release | instances on both channels |

- The order is SemVer 2.0: `0.4.0-dev.5` < `0.4.0-rc.1` < `0.4.0` < `0.5.0-dev.1` (`dev` sorts before `rc`). After the cut of
  `release/0.4`, the next `-dev.N` tags on `master` are `0.5.0-dev.N`.
- The Updater never goes back to a lower version (see "Update channel" below). An instance on `0.5.0-dev.2` does not get `0.4.1`.
- `master` stays the edge: the Leads merge tickets there as before, and an acceptance does not block a merge.
- `release/*` never merges into `master` (rule P5). A fix starts on `master` (see "Fix a release line").
- Only one release line is open at a time (rule P6). A line is open until it has a stable tag `vX.Y.<n>`. A closed line still
  takes patches.

The channels today (the user's decision, 2026-12-05):

- The user's only instance is on the `release` channel. It gets `v0.3.0`, the current "Latest" release (tagged on `master`
  `61d8fc1`).
- The `prerelease` channel is for tests (`-dev.N` and `-rc.N` tags).
- The stable releases are for future users, after the app goes public.

## The inputs of a release

The release scripts read two records. Without them they can only guess.

- **The merge trailers (rule P1).** Each ticket merge on `master` has the trailers `Ticket: <initiative folder>/<epic folder>/<ref>`
  (`backlog/backlog-<n>` for a backlog ticket) and `Tracker: MED-<n>`. The Epic Lead and the Backlog Lead write them
  (`.agents/skills/fp-lead-core/references/ticket-builds.md`, "The merge message"). A ticket that was never published has no
  `Tracker:` line. Merges before 2026-12-05 have no trailers: the manifest then reads the ticket plans that the merge changes, or
  the merge subject.
- **The verdict table (rule P2).** Each acceptance plan ends with a `## Werdykty` table, one row per ticket:
  `| Tracker | Ticket | Werdykt | Podstawa |`. The value of `Werdykt` is `accepted`, `rejected` or `not-tested`. `fp-acceptance`
  writes it (`.agents/skills/fp-acceptance/SKILL.md`, "Verdicts per ticket"). The scripts read the columns by position and join
  a row by MED-n, else by the `Ticket` value. Only the last `## Werdykty` of a file counts.
- **The path rule (rule P3).** Only a merge that changes `src/**` or `web/**` outside tests is a `product` merge and needs a
  verdict. Other merges (tests, `tools/`, `.github/`, `.agents/`, `_bmad*`) are `infrastructure`: they enter with no acceptance,
  because the gate checks them.

## Release day

Work in a clean main checkout, on the current `master`. Run `git fetch origin` first, so that the remote checks see the current
state of `origin`. The examples cut the line `0.4` after `v0.3.0`.

1. **Build the manifest.**

   ```powershell
   pwsh -NoProfile -File tools/release-manifest.ps1 -To master
   ```

   `-From` is the last `v*` tag reachable from `-To` by default. The script changes nothing. It gives one row per merge on the
   first-parent line of `master`: the class (`product` or `infrastructure`), the ticket, MED-n and the verdict. A product row
   with no verdict is `not-tested`. A product commit made straight on `master` (not a merge) is a row of kind `direct`: look at it
   before a release.

   It also finds the dependencies of each row on an earlier product row (rule P4): `after` in the ticket tree, a `conflict` in a
   trial revert (`git merge-tree`, nothing written), and a `shared-file`. Process files (`_bmad-output/`, `_bmad/`, `.agents/`,
   `AGENTS.md`) do not count. Then each row gets one of three results:

   - `enters`: an infrastructure row, or a product row with `accepted`, and each row it depends on also enters;
   - `waits`: a product row with no `accepted`, or a row with a `conflict` dependency on a row that waits;
   - `needs-decision`: an `after` or `shared-file` dependency on a row that does not enter. The script never decides it. The user
     decides: the row waits, or the user accepts both.

   The table ends with `RELEASE: <e> enter, <w> wait, <d> need a decision` and
   `MANIFEST <from>..<to>: <n> merge(s), <p> product, <k> product not accepted`. Use `-Json` for one JSON object.
   `-NoTicketLookup` skips `tickets.py` (ticket and MED-n then come only from the trailers and the subject).

2. **Short path: every row enters.** When the manifest has no row that waits and no row that needs a decision, and no release
   line is open, tag that commit of `master` with `vX.Y.0` (step 6). There is no release line.

3. **Cut the release line.** Do a dry run first. It does all the work in a temporary worktree under `%TEMP%`, but it does not
   create the branch:

   ```powershell
   pwsh -NoProfile -File tools/cut-release.ps1 -Version 0.4 -At <sha of master> -DryRun
   pwsh -NoProfile -File tools/cut-release.ps1 -Version 0.4 -At <sha of master>
   ```

   The script reads the manifest of `-At` (`release-manifest.ps1 -Json`). You do not give a list of merges to exclude: the
   verdicts decide. To keep a feature out, its verdict is not `accepted`. To let it in, the user records `accepted` in a
   `## Werdykty` table.

   In the temporary worktree the script:

   1. starts at `-At`;
   2. reverts each product merge that waits, newest first (`git revert -m 1 --no-commit`). It restores the process files
      (`_bmad*/`, `.agents/`, `AGENTS.md`, `docs/`), so they stay as on `master`. It makes one commit per merge, with the trailers
      `Release-Line: release/x.y`, `Release-At: <sha>` and `Reverts: <sha>`. It never reverts an infrastructure merge;
   3. runs the gate. The default is `pwsh -NoProfile -File tools/run-gates.ps1 -Ref release-<x.y>` (the whole gate).
      `-GateCommand` sets another command. `-SkipGate` runs no gate: then run the gate yourself before the push;
   4. creates the branch `release/x.y` on the result (not with `-DryRun`). The branch is only a ref: there is no checkout.

   The script stops with exit code 1 and changes nothing when:

   - `-At` is not on `-Master` (default `master`);
   - the manifest has a `needs-decision` row, or a `direct` product commit that does not enter;
   - a revert conflicts in a file that is not a process file;
   - the gate is red;
   - P5: `-Master` names a `release/*` branch, or `master` holds a commit with a `Release-Line:` trailer or a merge of a
     `release/*` branch;
   - P6: another release line is open (local, or on `-Remote` as of the last fetch);
   - a stable tag `vX.Y.<n>` exists already;
   - `release/x.y` exists on the remote but not locally, or it exists locally and this script did not cut it from `-At`.

   A second run on a line that this script cut from the same `-At` does nothing and prints `CUT OK ... (exists)`. The last line
   of the output is `CUT OK release/x.y <sha>`, `CUT DRY-RUN OK ...`, `CUT REFUSED: <reason>` or `CUT ERROR: <reason>`.

4. **Push the line (rule P8).** The script never pushes. `gh release create --verify-tag` needs the tag on `origin`, and local
   `master` is not pushed after each merge.

   ```powershell
   git push origin release/0.4
   pwsh -NoProfile -File tools/cut-release.ps1 -Version 0.4 -CheckRemote
   ```

   `ci.yml` runs the gate on the push. `-CheckRemote` changes nothing. Its last line is `REMOTE OK release/0.4`,
   `REMOTE MISSING: <what>` or `REMOTE ERROR: <reason>`. Wait until that run is green before the tag: then the release
   workflow does not run the gate again. If the push started no run (see "Continuous integration"), do not wait: the
   release workflow runs the gate.

5. **Tag the candidate.** This is a manual step.

   ```powershell
   git tag v0.4.0-rc.1 release/0.4
   git push origin v0.4.0-rc.1
   ```

   The release workflow publishes it as a prerelease (see "What the workflow does"). Install it on a test instance on the
   `prerelease` channel. Then do these two checks:

   - **The configuration check (rule P7).** Run `MediaStation.exe --check-config` of the candidate on the real `config\` folder
     of the user's instance (see "Check the configuration of a candidate"). It must exit with code 0. The configuration is
     strict: a field of a reverted feature is an unknown field, the app shows the config error screen, and the supervisor records
     the version as rejected. A revert of a feature that changed `settings.json`, `apps.json` or `input.json` needs this check most.
   - **The quick acceptance.** The user runs `fp-acceptance` in its quick mode on UM760 with the list of features in the
     candidate. A revert can break an accepted feature in a way that the tests do not see; this check is the guard.

   A failure gets a fix on `master` (see "Fix a release line") and a new candidate `-rc.2`.

6. **Tag the stable release.** This is a manual step. Put the tag on the same commit as the tested candidate:

   ```powershell
   git tag v0.4.0 v0.4.0-rc.1
   git push origin v0.4.0
   pwsh -NoProfile -File tools/cut-release.ps1 -Version 0.4 -CheckRemote
   ```

   The workflow sets "Latest" for a tag without a suffix. Check it with `gh release list`, in each repository that gets the release
   (`--repo <owner/name>`). Run `gh release edit v0.4.0 --latest --repo <owner/name>` only when the workflow did not set it (rule P6).

7. **Keep the manifest.** Save the manifest of the release with it, for example as `_bmad-output/releases/0.4.0.md`.

## Fix a release line

The rule is "upstream first" (rule P5):

1. Build the fix as a normal ticket and merge it into `master`, with the trailers.
2. Copy the merge onto the line: `git switch release/0.4`, then `git cherry-pick -m 1 <merge sha>`.
3. Run the gate (`tools/run-gates.ps1`), push the line, and tag `v0.4.1-rc.1`, then `v0.4.1`, as in steps 4 to 6.

Never merge `release/*` into `master`; `cut-release.ps1` refuses the next cut when `master` holds such a merge. A feature that
was reverted on a line and is accepted later enters the next line from `master` with no extra step. Only to put it into a patch
of the old line, revert the revert commit on that line.

## Tag a release by hand

1. Make sure the commit to release is on `master` or on a `release/*` branch, and that the branch is pushed to the remote
   before the tag.
2. Wait until the `ci.yml` run of the pushed commit is green
   (`gh run list --workflow ci.yml --event push --commit <sha> --repo <owner/name of the code repository>`). The release
   workflow then does not run the gate again. Without a green run it runs the gate first. A commit has no run when its push
   changes only files that start no run (see "Continuous integration"), or when it is below the head of its push.
3. Check the settings of the code repository, because the workflow shows a settings error only at its last step:

   ```powershell
   gh variable list --repo <owner/name of the code repository>
   gh secret list --repo <owner/name of the code repository>
   gh repo view <RELEASES_REPO> --json visibility
   ```

4. Tag the commit with `v<major>.<minor>.<patch>`, or with a suffix for a prerelease, for example `v1.2.3` or `v1.2.3-rc.1`.
5. Push the tag: `git push origin v1.2.3`.

A tag that is not `v<major>.<minor>.<patch>[-<prerelease>]` stops the workflow in its first step. A tag on a commit that is not on
`origin/master` or on an `origin/release/*` branch stops it in its second step. Push the branch first, then the tag. This
check stops mistakes only. It is not access control: a person who can push a `release/*` branch can pass it.

If the tag was pushed before its branch, the workflow fails in step 2. Push the branch, then run the failed workflow again, or
delete the tag (see "Delete a test release") and push it again. A branch and a tag can also go in one atomic push, which
the remote accepts in full or not at all: `git push --atomic origin master v1.2.3`. That push runs the gate two times, in
`ci.yml` and in the release workflow, because no green run exists yet. Do not use it when the minutes are limited.

A tag without a suffix makes the **latest** release. The publish script sets it with `gh release edit --latest` when it makes the
release visible, so the choice does not depend on the rule of GitHub. A tag with a suffix (`-...`) makes a **prerelease**, and never the latest release.

GitHub's `releases/latest` skips prereleases, so on the default `release` channel a test tag such as `v0.0.0-test.1` never
reaches the Updater. An instance with `"update": { "channel": "prerelease" }` in `settings.json` does get it (see "Update
channel" below). A test tag must also be on `master` or on a `release/*` branch.

## What the workflow does

It runs on a Windows runner, in this order:

1. Reads the version from the tag (`v1.2.3` gives `1.2.3`).
2. Checks that the commit of the tag is on `origin/master` or on an `origin/release/*` branch (`git merge-base --is-ancestor`). The
   checkout has the full history for this (`fetch-depth: 0`). A tag on any other commit stops the workflow here, before the gate.
3. Sets up .NET (from `global.json`) and Node 24.
4. Looks for a green run of `ci.yml` of the same commit (`tools/find-green-ci-run.ps1`, with `actions: read`). Only a run of a
   push counts: a run of a pull request tests the merge commit. With a green run, the log gives its number and the gate does not
   run. In every other case, also when the request fails, the log gives the reason and the gate runs.
5. Runs the gate, unless step 4 found a green run: `./tools/run-gates.ps1 -Ref release`. The gate is `tools/run-gates.ps1`, the same
   script that `ci.yml` calls, and the same command repeats this step on a PC. The tests with the trait `Desktop` need a real
   desktop, so the gate leaves them out. Each step of the gate has a time limit of its own (see "Gate time on two cores"): a step
   that hangs is stopped and reported as `FAIL <step>`. When the job fails, is cancelled or reaches its time limit, the next step
   uploads the folder of the gate logs (the step logs, also the partial log of a step that still runs, and the report) as the
   artifact `gate-logs-release-<attempt>`, kept for 7 days (`actions/upload-artifact`, `if: failure() || cancelled()`). On the
   runner the folder is `runner.temp/mediastation-gate/release`.
6. Builds the package with `tools/package.ps1 -Version <version> -OutDir artifacts`.
7. Checks the package with `tools/check-release-package.ps1 -Manual`. A live check refuses to run outside `tools/live-run.ps1` unless a person passes `-Manual` (AD-21), and a tag build is a person's run: the user pushes the tag.
8. Publishes the release with `tools/publish-release.ps1 -Version <version> -CodeRepo <owner/name of this repository> -AssetsDir artifacts`
   (see "What the publish script does").

If a repository that gets the release has a release or a draft of the tag already, step 8 fails and overwrites nothing. To repeat
a release, delete the release and the tag in each repository (see "Delete a test release"), then push the tag again.

## Continuous integration

`.github/workflows/ci.yml` runs the gate (`./tools/run-gates.ps1 -Ref ci`) on a Windows runner. A private repository has a
limited pool of Windows minutes in a month (AD-33), so the workflow starts only when a test can read the change:

- It starts on a push of `master` or `release/*` and on a pull request. A push of another branch does not start it.
- A change of only `_bmad-output/**` or `docs/user/**` does not start it, because no test reads these files. The exception is
  `_bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md`, which the tests read. `CiWorkflowTests` fails when a
  file of `tests/` or `web/`, or a Node script of `tools/`, names a path of the repository that the filter skips. It does not
  read the PowerShell self-tests of `tools/`.
- A newer run of the same pull request, or of the same commit, stops the older run (`concurrency`).
- GitHub looks at the first 3000 changed files of a push. When a larger push starts no run, the release workflow runs the
  gate itself.

The gate on the development PC stays the condition of a merge, so a month with no minutes left stops only a release. Push the
branch, wait for the green run and then push the tag: the release does not run the gate again. When there are no minutes, see
"Publish without the workflow".

## Gate time on two cores

A runner of a private repository has 2 vCPU. **The times in this section are an estimate, not a measurement.** No run of the gate
on two cores exists yet. `RunGatesScriptTests` reads the table and checks the limits of `tools/run-gates.ps1`, `ci.yml` and
`release.yml` against it.

The estimate:

- **Base:** the longest time of each step in these runs:
  - the `ci.yml` runs 49750872416 (2026-12-16), 51779111288 (2026-12-25), 51861799793 (2026-12-25), 52159626217 (2026-12-27, a
    red run) and 52231283453 (2026-12-28, a red run), on the runners of the public repository (4 vCPU);
  - the gates of the ticket merges of 2.7, 2.8, 3.2, 3.3, 3.4, 4.4, 5.1, 6.1, backlog-63, backlog-64 and backlog-66 on ALDER,
    from 2026-12-26 to 2026-12-28 (20 logical processors). No step was longer there than in the runs of `ci.yml`.

  The longest times are from these runs:
  - 52231283453: `dotnet-test`, `npm-contracts`, `npm-typecheck`, `npm-test`, `npm-test-edge` and `selftests`. In this run the
    limit of 30 min stopped `selftests`, so its 1801 s is the lowest possible value;
  - 52159626217: `check-checks-module`, `check-run-entries`, `check-dpad-verdict` and `check-watch-keys-prompt [7]`;
  - 51861799793: `npm-build-shell`;
  - 49750872416: the other steps.
- **Factor for 2 cores: 2.** A step that uses all the cores takes at most 2 times as long on half the cores, and work on one core
  does not become slower. So 2 is the high end for the processor. The factor does not include the smaller memory of the private
  runner (8 GB, not 16 GB). On 2 cores the gate can also become red, not only slower, when a test waits for a fixed time.
- **Margin:** the rules of the limits below give each step 2 times its estimate, which is 4 times the longest time seen.
  The margin of `selftests` is smaller and not known, because its longest run did not end.

The first run of `ci.yml` in the private repository gives the real times. Then put these times in the table and calculate the
limits again with the same rules.

The rules of the limits:

- A step: 2 times its time, rounded up to full 5 minutes, at least 5 minutes. A pure check runs in Windows PowerShell 5.1 and
  in PowerShell 7 with one limit, so both rows take the limit of the slower one.
- `-StepTimeoutMinutes`, the upper bound of a step: the largest limit of a step.
- A job (`timeout-minutes` of `ci.yml` and `release.yml`): 2 times the sum of the steps plus 15 minutes, rounded up to full
  10 minutes. The 15 minutes are the setup, the package and the publication. GitHub stops a job after 360 minutes.

| Step | Time on two cores, estimate (s) | Limit (min) |
|------|---------------------------------|-------------|
| dotnet-test | 1421.8 | 50 |
| dotnet-list-desktop | 6.8 | 5 |
| npm-ci | 28.2 | 5 |
| npm-contracts | 12 | 5 |
| npm-build-shell | 18 | 5 |
| npm-typecheck | 14.2 | 5 |
| npm-test | 124.8 | 5 |
| npm-test-edge | 1263.8 | 45 |
| selftests | 3602 | 125 |
| check-checks-module [5.1] | 480.4 | 20 |
| check-checks-module [7] | 385.4 | 20 |
| check-run-entries [5.1] | 84.2 | 5 |
| check-run-entries [7] | 76.6 | 5 |
| check-dpad-verdict [5.1] | 62.6 | 5 |
| check-dpad-verdict [7] | 50.4 | 5 |
| check-watch-keys-prompt [5.1] | 246.4 | 10 |
| check-watch-keys-prompt [7] | 237.6 | 10 |
| check-dpad-title-steps [5.1] | 13.2 | 5 |
| check-dpad-title-steps [7] | 13.4 | 5 |
| check-dpad-login-step [5.1] | 14.8 | 5 |
| check-dpad-login-step [7] | 15.2 | 5 |
| check-log-append [5.1] | 21.4 | 5 |
| check-log-append [7] | 13 | 5 |
| coverage-map | 17.8 | 5 |
| job (sum of the steps) | 8224 | 290 |

Each time in the table is 2 times the longest time of the step, so half of it is the time of the run. The job limit is
2 × 8224 s + 15 min = 289.1 min, rounded up to 290 min. With these estimates one `ci.yml` run takes about 138 minutes (the sum
of the steps and about 1 minute of setup). The 1200 Windows minutes of a month (AD-33) then hold about 8 such runs. A full
`selftests` step takes longer than its row, so a run can take more minutes than this.

## Publish without the workflow

When the minutes of the month are used up and the account has no payment method, GitHub blocks the runs until the next
month. Build the package on a PC and publish it with the script that the workflow uses. Only the user does this, because it
publishes a release. Run the commands in PowerShell 7, in a clean checkout, with `v1.2.3` as the example. Stop when a command
fails.

1. Check the settings of the code repository (see "Repositories and settings"):

   ```powershell
   gh variable list --repo <owner/name of the code repository>
   gh secret list --repo <owner/name of the code repository>
   gh repo view <RELEASES_REPO> --json visibility
   ```

2. Check that the tag is on `origin` and that its commit is on `origin/master` or on an `origin/release/*` branch. The publish
   script does not check the tag in a private code repository.

   ```powershell
   git fetch --prune origin
   git fetch origin +refs/tags/v1.2.3:refs/tags/v1.2.3
   git branch -r --contains v1.2.3 --list origin/master 'origin/release/*'
   ```

   The second command fails when `origin` does not have the tag, and it replaces an old local tag of the same name. The last
   command must print at least one branch.

3. Cancel the run of the release workflow of this tag, if one still waits. A run that you start later finds the release and
   overwrites nothing.

   ```powershell
   gh run list --workflow release.yml --repo <owner/name of the code repository>
   gh run cancel <run id> --repo <owner/name of the code repository>
   ```

4. Switch the clean tree to the tag. Run the gate, unless this commit has a `GATE PASS` already:

   ```powershell
   git switch --detach v1.2.3
   pwsh -NoProfile -File tools/run-gates.ps1 -Ref release
   ```

5. Build the package and check it. Remove an old folder `artifacts` first, because the publish script also uploads a setup file
   that it finds there:

   ```powershell
   Remove-Item -Recurse -Force artifacts -ErrorAction SilentlyContinue
   npm --prefix web ci
   pwsh -NoProfile -File tools/package.ps1 -Version 1.2.3 -OutDir artifacts
   pwsh -NoProfile -File tools/check-release-package.ps1 -SelfTest
   pwsh -NoProfile -File tools/check-release-package.ps1 -Version 1.2.3 -Zip artifacts/MediaStation-1.2.3-win-x64.zip -Manual
   ```

6. Set the settings of the releases repository in this window only. GitHub does not show a saved secret, so take the token
   from your password store, or make a new one. Keep `GH_TOKEN` empty: the script then uses your `gh` login for the code
   repository.

   ```powershell
   $env:RELEASES_REPO = '<owner/name of the releases repository>'
   $env:RELEASES_TOKEN = Read-Host -MaskInput 'RELEASES_TOKEN'
   $env:GH_TOKEN = $null
   ```

   Without a releases repository, leave both variables empty.

7. Publish. The `finally` block removes the two variables, also when the publication fails:

   ```powershell
   try { ./tools/publish-release.ps1 -Version 1.2.3 -CodeRepo <owner/name of the code repository> -AssetsDir artifacts }
   finally { Remove-Item Env:RELEASES_REPO, Env:RELEASES_TOKEN -ErrorAction SilentlyContinue }
   ```

## Repositories and settings

The release goes to this repository (the code repository) and, when both settings below are there, to a public releases
repository that has no code (AD-33). The names of the settings are in the code repository, under
`Settings` → `Secrets and variables` → `Actions`:

| Setting | Kind | Value |
|---------|------|-------|
| `RELEASES_REPO` | variable | The releases repository, `owner/name`. It is not the code repository. |
| `RELEASES_TOKEN` | secret | A fine-grained token for the releases repository only, with "Contents: Read and write". |

The releases repository needs at least one commit (for example a README), because GitHub makes the tag of a release on its default
branch. It is public: the script stops when it is not, because the app sends no token. The code repository is never changed
by the script besides its release: its settings and its visibility stay.

| State | Where the release goes |
|-------|------------------------|
| Neither setting | This repository only. |
| Only one of the two | Nowhere: the step stops with the name of the missing one. |
| Both, and this repository is public | This repository and the releases repository. |
| Both, and this repository is private | The releases repository only. |

The step also stops when the default `update.repo` of the app (`src/MediaStation.Core/Config/Settings.cs`) is not one of these
target repositories: an app that asks a repository which gets no release would never update again.

## What the publish script does

`tools/publish-release.ps1` sends a closed list of files and makes all the checks before the first change on GitHub. Only the `gh`
calls for the releases repository get `RELEASES_TOKEN`.

1. Checks the settings, the files, the description and the default `update.repo`.
2. Reads which repositories get the release. Stops when the releases repository is not public or is the code repository under an
   old name, and when a target repository has a release or a draft of the tag already.
3. Makes a **draft** with all the files in every target repository. A draft is not visible to users. The title is
   `MediaStation <version>`. The tag of this repository must be on the remote (`--verify-tag`).
4. For a stable version with user documentation: makes a commit in the releases repository with the copy of `docs/user/`, on no
   branch yet. It uploads only the files that changed.
5. Makes each release visible. A version without a suffix becomes the latest release (`--latest`). A version with a suffix is a
   prerelease, and never the latest release.
6. Moves the default branch of the releases repository to the documentation commit.

What leaves this repository, and nothing else:

| File | Note |
|------|------|
| `MediaStation-<version>-win-x64.zip` and `.sha256` | Required. |
| `MediaStation-Setup.exe` | Only when it is in the folder of the package. |
| The text of `docs/release-notes.md` | The description of the release, in every repository. Edit it before the tag, when it must change. It must not name this repository (no links to the code), and it must not be empty. |
| `docs/user/**` | Stable versions only, to the releases repository only. The files of `docs/user/` in the checked-out commit. The copy is exact: a page that is gone from this repository is removed there too. Files outside `docs/user/`, such as the README, stay. Without the folder, nothing changes. |

## The assets

| Asset | Content |
|-------|---------|
| `MediaStation-<version>-win-x64.zip` | The self-contained app. The files are at the top of the zip (no parent folder). The page bundle is in `page/`, the shell in `shell/`. It holds no debug symbols (`.pdb`), no source maps (`.map`) and no source files, so the stack traces in the log of an installed app have no line numbers. |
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
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -Version 0.0.0-test.1 -Manual
```

`package.ps1` first restores `tests/MediaStation.Core.Tests`, because `dotnet publish` builds that project (the schema export of the
`BuildWeb` target) but restores only the App and Core itself, so a manual `dotnet restore` is not needed.
`package.ps1` prints the path of the zip as its last line, and writes `<zip>.sha256` next to it. It removes the `.pdb` and `.map`
files before it makes the zip. It stops with exit code 1 when the restore
or the publish fails, when `MediaStation.exe` has a `ProductVersion` other than `-Version`, or when the publish has no `page\runtime.js` or no `page\website.js`.
`check-release-package.ps1` builds a package by itself when it gets no `-Zip`, and then checks the zip, the `.sha256`, the entries
of the zip (also that there is no debug symbol, source map or source file), the version of the exe and `MediaStation.exe --version`. `-SelfTest` runs it on synthetic data only.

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

## Register, shut down and launch an installation

These three modes work on an installation. They open no window, they take no instance mutex and they work while MediaStation
runs. `tools/install.ps1` uses `--register`. The exe is a `WinExe`, so redirect its output when you start it by hand.

| Mode | What it does |
|------|--------------|
| `--register [--check] [--data-root <path>] [--task-name <name>] [--autostart on\|off]` | Makes or repairs the installation that holds the exe, in this order: the data folders, `install.json`, the "Apps" entry and the Start menu shortcut, the scheduled task. It writes the entry and the shortcut only for the default install folder together with the default task `MediaStation`. The task is the last step, so a failure before it leaves the task as it was. The data root must be a full path. Without `--data-root` the installation uses the default data root, and without `--task-name` the task `MediaStation`: give both again when you repair an installation that has its own. Without `--autostart`, the "at logon" trigger keeps its value, so a start with Windows that the user turned off in the settings stays off. A task that is disabled as a whole in Task Scheduler becomes enabled. `--check` writes nothing: it only says whether the task runs a newer version than this exe. |
| `--shutdown` | Closes the MediaStation processes of the install folder of this exe. It sets a shutdown event, waits 15 s, and then ends the supervisor first and the other processes after it. It kills no process of another folder. The event is one per Windows session, so a MediaStation from another folder that runs in the same session also closes when this folder has processes. |
| `--launch` | Runs the scheduled task, so the app starts under its supervisor. The Start menu shortcut uses it. It also works when the start with Windows is off. |

| Exit code | Meaning |
|-----------|---------|
| `0` | The mode did its work. For `--register --check`: the task does not run a newer version. |
| `1` | `--launch` only: there is no `install.json`, or the task did not start. |
| `2` | The arguments are wrong. Nothing changed. An exe that is older than these modes gives the same code. |
| `10` | `--launch` only: `install.json` is unreadable or invalid. Repair it with `install.ps1`. |
| `20` | `--register --check` only: the task runs a newer version. Nothing changed. |
| `21` | `--shutdown` only: a process of the install folder still runs, and the log names it. An unexpected error gives the same code, with the reason on stderr. |
| `22` | `--register` only: a step failed, or `--check` cannot read the task. The reason is on stderr. A failed step is also in the `registerFailed` log entry, with the name of the step. `--check` writes no log. |

The "Apps" entry has no uninstall command, so Windows may not show it until the installer adds one. After a self-update, the running app points the entry and the shortcut of the default
installation at the new version folder, after the new version is ready.

## Check the configuration of a candidate

Do this check after the tag `v<x.y.z>-rc.N` and before the tag `v<x.y.z>` (step 5 of "Release day", rule P7). The app reads its
configuration strictly. A field of a feature that the candidate does not have is an unknown field. The check tells you this before
the stable tag exists, so the supervisor does not reject the version on the device.

`MediaStation.exe --check-config [<folder>]` reads `apps.json`, `input.json`, `settings.json` and `preferences.json`, validates
them with the same rules as the start of the app, and writes the result on stdout. It takes no instance mutex, writes no log entry, writes nothing
in the folder and opens no window, so it works while MediaStation runs.

A missing technical file is not an error: the app uses its built-in value, and the check says so in a `warning:` line. A folder
that you name in the argument must exist. Without an argument, a missing `config\` folder is a new installation. Read the
`warning:` lines: a file that you expect, but that the check reports as missing, has a wrong name or is in a different folder.

The exe is a `WinExe`, so a console shows nothing when the output is not redirected. Redirect it, and read the exit code:

```powershell
# On the device: check the `config\` folder of the installed app (the data root that `install.json` gives).
& "<install root>\<candidate version>\MediaStation.exe" --check-config | Out-String
$LASTEXITCODE

# On another PC: copy `config\` of the device to a folder outside the repository, and check the copy.
& .\MediaStation.exe --check-config "D:\check\config" | Out-String
$LASTEXITCODE
```

Run the exe of the candidate, not the exe of the version that runs now. Only the candidate knows which fields it rejects.

| Exit code | Meaning |
|-----------|---------|
| `0` | The files are valid for the candidate. The first line is `config ok: <full path of the folder>`. A missing technical file is not an error: the app uses the built-in value, and the output adds a line `warning: <file>: <reason>`. A bad value in `preferences.json` is not an error: the app uses the default of the field, and the output adds a line `warning: preferences.json: <JSON path>: <reason>`. A missing `preferences.json` changes nothing. |
| `6` | At least one of the three technical files is unreadable or invalid, or `preferences.json` cannot be read or parsed, or the folder of the argument does not exist. The output has one line for each error: `<file>: <JSON path>: <reason>`, or `<file>: <reason>` when the error has no path. For a folder that does not exist, the output is one line: `<folder>: <reason>`. The `warning:` lines come after the errors. The reasons are in Polish. The stable tag waits: fix the cause on `master` (see "Fix a release line") and tag a new `-rc.N`. |
| `10` | Only without a folder: `install.json` is unreadable or invalid, so the data root is not known. The output is one line: `install.json: <reason>`. Repair it with `install.ps1`. |
| `2` | The arguments are wrong. |

The config of the device is not read on the development PC. The agents run the check only on fixtures
(`tools/samples/config/` and `tools/samples/config/invalid/`). The user, or the agent of the acceptance, does the check on the
device or on a copy of its `config\` folder.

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

Do this in each repository that got the release:

```powershell
gh release delete v0.0.0-test.1 --repo <owner/name of the code repository> --cleanup-tag --yes
gh release delete v0.0.0-test.1 --repo <RELEASES_REPO> --cleanup-tag --yes
```

`--cleanup-tag` also deletes the tag on the remote. Delete the local tag with `git tag -d v0.0.0-test.1`.

## Clean up after an interrupted publication

A run of the failed workflow again builds the same commit of the tag. It can use only a fix outside the repository, such
as a setting, a token or a permission. A fix of a file (`docs/release-notes.md`, `Settings.cs`, `docs/user/`) needs a new
tag: delete the releases and drafts as below, delete the tag (`git push origin --delete v1.2.3` and `git tag -d v1.2.3`),
then tag the fixed commit and push the tag. When the script stops before it makes a draft, there is nothing else to delete.

When the publish script stops after it made a draft, its message says which repository shows the release, which one can hold a
draft (also a draft without all its files), and whether a documentation commit waits. The script deletes nothing by itself. Use
your own `gh` login with write access to both repositories. The examples use `v1.2.3`.

A run that was cancelled or reached its time limit gives no such message. Then read the lines `publish-release: ...` in the log of
the step: each names a draft, a documentation commit or a visible release that the script made. The step that was at work has no line,
so also look at the state of each repository (a draft shows as `Draft`). Do the same when `gh release edit` failed, because GitHub can
have made the release visible before the error:

```powershell
gh release list --repo <owner/name>
```

**No repository shows the release** (the error came before a release became visible):

1. Delete the draft in each repository that the message names. A draft has no tag yet in the releases repository, and the tag in
   the code repository is the one that you pushed, so do not add `--cleanup-tag`:

   ```powershell
   gh release delete v1.2.3 --repo <owner/name> --yes
   ```

2. Fix the cause. Then run the failed workflow again, or make a new tag (see above).

**One repository shows the release and another has a draft** (the error came when the script made the releases visible). Choose one:

- Finish by hand. Check that the draft has all the files (`gh release view v1.2.3 --repo <owner/name>`), then make it visible with
  `gh release edit v1.2.3 --repo <owner/name> --draft=false --latest` (for a version with a suffix: `--prerelease` in place of
  `--latest`). When the message names a documentation commit, move the branch as below.
- Start again. Delete the release or draft in each repository, then run the failed workflow again:

  ```powershell
  gh release delete v1.2.3 --repo <code repository> --yes
  gh release delete v1.2.3 --repo <releases repository> --yes
  ```

  When the release of the releases repository was visible, add `--cleanup-tag` to its line, so that the tag that GitHub made goes
  too. In the code repository, do not add it, so that the tag that you pushed stays.

  An installed app can have seen the visible release for a short time.

  Do not start again in a repository with immutable releases (a setting of GitHub, off by default) when the release was visible there:
  GitHub does not accept the same tag name again after the release is deleted. Finish by hand, or make a release with a new version.

**The releases are visible, but the documentation is not** (the last step failed). The releases are complete. Move the default branch
of the releases repository to the commit that the message names:

```powershell
gh api --method PATCH repos/<releases repository>/git/refs/heads/<default branch> -f sha=<commit> -F force=false
```

When this fails because the branch moved on, do nothing: the next stable release copies the current `docs/user/`.
