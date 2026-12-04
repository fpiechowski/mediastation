# Digest: web researcher, round 1 — selective release from a master that holds unaccepted work

Returned 2026-12-04 by a web research subagent (general-purpose, Sonnet; 20 tool calls). Copied by the lead with wording kept, layout compacted. All sources accessed 2026-12-04. Fetches were summarised by a small model; quotes marked "(fetch-summarised)" were not checked against the page.

## Q1. Release branch with unaccepted work removed

1. `git revert -m 1 M` makes a new commit W that undoes the data of merge M, not its history, so a later merge of the same branch brings in nothing W reverted. Quotes: "Yes, it undoes the data, but no, it doesn't undo history."; "none of the changes made in A or B will be in the result, because they were reverted by W."; "future merges will see that merge as the last shared state." Source: https://raw.githubusercontent.com/git/git/master/Documentation/howto/revert-a-faulty-merge.adoc — git project (Linus Torvalds, Junio Hamano), 2008-12-19. Confidence high. Class pattern.
2. To re-merge a reverted branch, revert the revert (`git revert W`) first; then "merging the side branch again will not have conflict arising from an earlier revert and revert of the revert." Warning: "do not do 'revert of revert' blindly without thinking." A rebuilt topic branch can be re-merged instead (fetch-summarised). Same source. Confidence high. Class pattern.
3. `git cherry-pick -m <n>` replays a merge commit's change relative to the chosen parent: "Usually you cannot cherry-pick a merge because you do not know which side of the merge should be considered the mainline. This option specifies the parent number (starting from 1)…". Source: https://git-scm.com/docs/git-cherry-pick — git project, undated (current). Confidence high. Class api-behaviour. Inference (not in doc): `-m 1` gives one ordinary commit with the whole feature diff and no history link to the feature branch.
4. Cherry-pick needs a clean tree; on conflict it stops and offers `--continue`, `--skip`, `--quit`, `--abort`; an emptied commit stops the pick (`--empty=stop` default; `drop`, `keep`). Same source. Confidence high. Class api-behaviour.
5. Cherry-picking creates duplicate commits with different SHAs, "which can potentially complicate your project history"; a merge needs `-m`. Source: https://docs.gitlab.com/topics/git/cherry_pick/ — GitLab, undated. Confidence medium-high. Class failure-account (warning).

Not found: a primary source on "lost dependencies" (accepted B needs unaccepted A) — only an inference from 1 and 3.

## Q2. Feature toggles

6. Hodgson's four categories: Release (transitional, "not much longer than a week or two"; hides unfinished code; static), Experiment, Ops (mostly short-lived, some permanent kill switches), Permissioning (long-lived). Release toggles "allow incomplete and un-tested codepaths to be shipped to production as latent code." Source: https://martinfowler.com/articles/feature-toggles.html — Pete Hodgson on martinfowler.com, 2017-10-09 (series Jan–Feb 2016). Confidence high (fetch-summarised quotes). Class pattern.
7. Toggles have a carrying cost: "Savvy teams view their Feature Toggles as inventory which comes with a carrying cost."; "a significant testing burden… a combinatoric explosion of possible toggle states." Mitigation: test the expected production configuration plus its fallback; "Most feature flags will not interact with each other." Same source. Confidence high. Class pattern.
8. Removal: add a removal task when the toggle is created, expiry dates, a "time bomb" test or startup check that fails once a toggle expires, cap the number of toggles; teams "must be proactive in removing feature flags." Same source. Confidence high. Class pattern.
9. Trunk Based Development: flags "get put into codebases over time and often get forgotten"; a "review for delete" date per flag; CI should cover "each meaningful flag permutation"; unit tests cover code that is off in production. Source: https://trunkbaseddevelopment.com/feature-flags/ — Paul Hammant, undated (footer 2017–2026). Confidence medium-high. Class pattern.
10. Branch by Abstraction: five steps (abstraction over old code; second implementation committed switched off; flip; remove old; remove abstraction). "No commit pushed to the shared repository should jeopardize the ability to go live." It "does not suit all 'change' situations." Source: https://trunkbaseddevelopment.com/branch-by-abstraction/ — undated. Confidence medium-high. Class pattern.

## Q3. Promotion models

11. TBD on release branches: cut "just in time"; they "should not receive continued development work"; fix on trunk with a test, then "cherry-pick that to the release branch"; "You should not fix bugs on the release branch in the expectation of cherry-picking them back to the trunk."; "Release branches are not merged back into trunk."; "CD teams do not do release branches"; some release from a tag and branch only when a fix is needed. Source: https://trunkbaseddevelopment.com/branch-for-release/ — undated. Confidence high. Class pattern.
12. Microsoft Release Flow: topic branches to `main` by PR with policies; release branch cut from `main` at sprint end, "never merges back"; fixes in `main` first, then cherry-picked by PR ("The process always starts by making the change in `main` first."; release-only fix means "the bug would recur during the next deployment"); "Microsoft decouples the deployment and exposure of new features by using feature flags." Source: https://learn.microsoft.com/en-us/devops/develop/how-microsoft-develops-devops — Microsoft Learn, ms.date 2022-07-18 (updated 2026-09-04). Confidence high. Class pattern. Finding: Release Flow cuts from all of `main`; flags, not branch surgery, drop unready features.
13. GitLab Flow environment branches (main → test/acceptance → production): "Commits flow downstream to ensure that every line of code is tested in all environments."; "Whenever the 'main' branch is ready to be deployed, users merge it into the production branch." Source: https://about.gitlab.com/topics/version-control/what-is-gitlab-flow/ — GitLab, undated. Confidence medium. Class pattern. Inference: merging main wholesale does not select features.
14. (Unverified wording) Older GitLab Flow docs: "upstream first" — fix on main, cherry-pick to release branch; after announcement only serious fixes. Seen only in a search summary of https://archives.docs.gitlab.com/15.8/ee/topics/gitlab_flow.html (not read). Confidence low-medium. Class pattern.
15. GitHub merge queue checks each PR against the latest target plus PRs ahead, FIFO: "ensuring the branch is never broken by incompatible changes"; "merged in a first-in-first-out order where the required checks are always satisfied." Removing/reordering "will cause a full rebuild"; no wildcard branch rules; CI must handle `merge_group`. Source: https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/configuring-pull-request-merges/managing-a-merge-queue — GitHub, undated. Confidence medium-high. Class api-behaviour. A merge queue guards technical validity, not acceptance.

## Q4. Versioning and channels

16. SemVer 2.0.0: a pre-release ranks below its normal version; numeric identifiers numerically; alphanumeric in ASCII order; numeric < non-numeric; longer list higher when earlier equal. `1.0.0-alpha < 1.0.0-alpha.1 < 1.0.0-alpha.beta < 1.0.0-beta < 1.0.0-beta.2 < 1.0.0-beta.11 < 1.0.0-rc.1 < 1.0.0`; build metadata ignored. Source: https://semver.org/ — SemVer 2.0.0, undated. Confidence high. Class version-semantics. Inference: a highest-SemVer prerelease channel ranks `2.2.0-rc.1` above `2.1.0`, and `2.1.0-rc.1` below `2.1.0`.
17. `GET /repos/{owner}/{repo}/releases/latest` returns "the most recent non-prerelease, non-draft release, sorted by the created_at attribute"; "The created_at attribute is the date of the commit used for the release, and not the date when the release was drafted or published." (fetch-summarised). `make_latest`: `true`/`false`/`legacy`, "Defaults to true for newly published releases."; "Drafts and prereleases cannot be set as latest."; `legacy` picks by creation date, ties to higher SemVer. Source: https://docs.github.com/en/rest/releases/releases — GitHub, undated (current). Confidence high on exclusion and `make_latest`, medium on `created_at`. Class api-behaviour. Inference to check: a patch release from an older branch commit may not become latest without `make_latest=true`.

## Leads

- Current GitLab Flow page for "upstream first" (primary).
- Full howto text on revert-the-revert when the branch is later extended.
- Flag-based gating of unaccepted features with default off (Hodgson release toggles).

## Not found

- Release trains: not searched (budget spent); no source.
- Primary failure account of cherry-picking merges (lost dependencies, duplicates) beyond GitLab's generic warning.
- GitHub page read through a summarising fetch; `created_at` semantics to check against the raw page.
