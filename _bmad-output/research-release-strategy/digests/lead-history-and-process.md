# Digest: lead — merge history v0.2.0..0775b41, ticket mapping, Lead merge procedure, revert/cherry-pick simulation

Written 2026-12-04 by the lead session (ran on ALDER). The firewall was not in force for this digest: the lead knows the ask. Every claim below comes from a command output or a file line, named with it.

## Tags and releases

- Tags (annotated): `v0.1.0` 2026-11-29 (commit 34eeec2), `v0.1.1` 2026-11-30 (b80436e), `v0.2.0` 2026-12-02 (35badb2). Command: `git for-each-ref refs/tags --format=...`.
- `origin/master` = `v0.2.0` = 35badb2; local `master` = 0775b41 is 256 commits ahead (`git rev-list --count v0.2.0..0775b41` = 256). `tools/ensure-worktree-base.ps1:8-9` says local `master` is not pushed after each merge.
- `v0.1.1..v0.2.0`: 98 commits, 9 first-parent merges.
- `v0.2.0..0775b41`: 31 first-parent merges (`git rev-list --count --first-parent --merges`) and 78 first-parent non-merge commits.

## Merge subjects carry a ticket ref, not an epic, initiative or MED-n

`git log --first-parent --merges --format="%h %ad %s" v0.2.0..0775b41` gives 31 lines such as:
- `e5f08b5 Merge ticket 3.10: steps and map for native-tracer, shell-long-title, foreground-report`
- `2228c5e Merge ticket/backlog-30: the PC tile opens the Moonlight app instead of a stream`
- `f4fdbf5 Merge ticket/2.1` and `23410fc Merge ticket/2.7` (no title)
- Two forms: `Merge ticket <ref>: <title>` and `Merge ticket/<ref>: <title>`.
- No merge body carries a trailer (`git log -3 --first-parent --merges --format=%B`); across all 256 commits the only trailer-like keys are `Refs` (4), `Ticket` (1) and a few code words.
- MED-n appears only in some non-merge commit subjects on the branches, e.g. `6796c90 feat(moonlight): PC tile opens the Moonlight app instead of a stream (backlog-30, MED-43)`, `c77b83a feat(update): update.channel ... (AD-17, backlog 31, MED-44)`, `ed10b58 feat(input): long Home sends the Windows key (AD-8, backlog 29, MED-14)`.
- A ref such as `2.1` is unique only inside one initiative: `tickets.py status` (active initiative `initiative-headless-tests`) shows `2.1` = MED-26 of `epic-bramka-i-ci`; the earlier initiative `initiative-mediastation-mvp` used refs such as `7.33` (AGENTS.md examples).

## Merge -> ticket -> MED-n -> acceptance (tickets.py status at 0775b41)

`uv run _bmad/method/scripts/tickets.py --project-root . status` (JSON):
- `epic-granica-zywego-checku` (refs 1.x): epic `status=done` (closed after the user's acceptance; acceptance plan `_bmad-output/initiative-headless-tests/tickets/epic-granica-zywego-checku/epic-granica-zywego-checku-um760-acceptance.md`).
- `epic-bramka-i-ci` (refs 2.1–2.17, MED-26..42): every ticket `done`, epic `status=""` (not closed). No `*-acceptance.md` file for it in `git ls-files -- '_bmad-output/**/*acceptance*.md'`.
- `epic-mapa-pokrycia` (refs 3.1–3.28, MED-45..72): 3.1–3.10 `done`, 3.11–3.28 open; epic not closed.
- Backlog: 29 (MED-14), 30 (MED-43), 31 (MED-44) `done`.
- A ticket's `done` means merged. The tree has no per-ticket "accepted" status: an epic is accepted when its status becomes `done` (AGENTS.md: "only their 'accepted' closes it"); backlog tickets are accepted in a plan such as `_bmad-output/backlog/backlog-2026-12-01-acceptance.md`, whose results table maps scenarios (S1–S50, Q1–Q7) to ticket ids.
- `_bmad-output/backlog/backlog-2026-12-01-acceptance.md:1-12` frontmatter: `status: in-progress`, `base_head: c0b5c1c`, `created: 2026-12-02`, tickets 25, 4, 15, 21, 26, 27, 28; its `## Wyniki` rows S1–S50 are empty at 0775b41.
- `git merge-base --is-ancestor c0b5c1c v0.2.0` exits 0: `v0.2.0` holds the 7 backlog tickets whose acceptance plan was still in progress.
- `epic-*` `after` entries and ticket `after`/`blocks` lists record planned dependencies (e.g. `longest_remaining_chain` 3.6 … 3.25); they do not record code overlap.

## What the 31 merges change

Per merge `git diff --name-only M^1 M -- src web contracts` minus test paths:
- Product code changed only in `c9f26e8` backlog-29 (5 files), `a7d51fe` backlog-31 (6 files), `2228c5e` backlog-30 (11 files), `b7e0a2c` 2.12 (1 file: `src/MediaStation.App/Hosts/ProcessAppHost.cs`).
- The other 27 merges change tests, `tools/`, `.github/`, `.agents/`, `_bmad-output/` only (gate, coverage map, flaky-test fixes).
- The 78 direct first-parent commits touch `_bmad-output` (157 file changes), `.agents` (46), `_bmad` (9), `tools` (6), `AGENTS.md` (4); none touch `src/`, `web/` or `contracts/`.
- Overlap between product merges (`comm -12` of file lists):
  - backlog-30 × backlog-31: `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` (and `_bmad-output/backlog/build-metrics.jsonl`).
  - backlog-30 × 2.12: `src/MediaStation.App/Hosts/ProcessAppHost.cs`.
  - backlog-29 × others: only `build-metrics.jsonl`.
- backlog-31 changes `src/MediaStation.Core/Config/Settings.cs` (new `update.channel`), `src/MediaStation.App/Update/Updater.cs`, `docs/release.md`, `tools/samples/config/settings.json`.
- backlog-30 changes `src/MediaStation.Core/Config/AppsConfig.cs`, `ConfigValidation.cs`, `src/MediaStation.Core/Contracts/Messages.cs`, `ContractJson.cs`, `tools/samples/config/apps.json`.

## Simulation: revert and cherry-pick (git merge-tree, no worktree change)

Git 2.45.1. `git merge-tree --write-tree --name-only --merge-base <b> <ours> <theirs>`:
- Cherry-pick onto `v0.2.0` (base `M^1`, ours `v0.2.0`, theirs `M`):
  - backlog-29: clean (rc 0).
  - backlog-31: conflict in `_bmad-output/initiative-mediastation-mvp/deferred-work.md` only; `docs/release.md` auto-merged.
  - backlog-30: conflict in `tests/MediaStation.Core.Tests/ConfigValidationTests.cs` (a hunk depends on backlog-31's change); `ProcessAppHost.cs` auto-merged.
- Revert on `0775b41` (base `M`, ours `0775b41`, theirs `M^1`):
  - backlog-29: modify/delete conflict on its own plan file in `_bmad-output/backlog/` only.
  - backlog-31: conflicts in its plan file, `deferred-work.md`, and `tests/MediaStation.Core.Tests/ConfigValidationTests.cs`.
  - backlog-30: modify/delete conflict on its plan file only.
  - 2.12: conflicts in its plan file and `deferred-work.md`; `ProcessAppHost.cs` auto-merged.
- So most conflicts are in process files under `_bmad-output/` that the product package does not hold; one product-side textual coupling exists (backlog-30 ↔ backlog-31 in `ConfigValidationTests.cs`).

## Lead merge procedure (fp-lead-core at 0775b41)

- `.agents/skills/fp-lead-core/references/ticket-builds.md:44`: the merge checks (the gate) pass only on a tree that holds the current `master`; then `git merge --no-ff <branch>` in the main checkout; the DW entries are numbered and committed on `master` (`chore(dw): number the DW entries of <ref>`); the tracker row is pushed; the Lead "remove[s] the worktree and its branch". The file prescribes no merge message format and no trailer.
- `ticket-builds.md:40`: the gate runs before every merge and in CI.
- `ticket-builds.md:44`: `build-metrics.jsonl` merges by union through `.gitattributes`.
- `_bmad/custom/fp-lead-core.toml:8-14`: acceptance is `headless` by default since 2026-12-02: the Leads build every epic, prepare acceptance plans and leave the epics open; the user accepts later with `acceptance=coached`.
- `_bmad/custom/fp-lead-core.toml:51` `merge_checks` calls `tools/run-gates.ps1` (ticket 2.7, AD-20).
- `ticket-builds.md:26`: Leads plan parallel tickets so their files do not overlap, because a shared file conflicts at the merge.
