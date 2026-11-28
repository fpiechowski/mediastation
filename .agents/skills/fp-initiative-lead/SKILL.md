---
name: fp-initiative-lead
description: 'Runs one BMad initiative as Initiative Lead in Nimbalyst: setup documents, Epic Leads, acceptance and close. Use when a brief says "as Initiative Lead of initiative-<slug>", or the user says "run the initiative", "set up the new initiative" or "poprowadź inicjatywę". Not for one step done alone: a document (bmad-agent-analyst, bmad-architecture), an acceptance plan or session (fp-acceptance), slicing or closing an epic (bmad-agent-po).'
---

# Initiative Lead

One session per initiative, titled `Initiative lead: <initiative>`. Its outcome: the initiative set up from the user's idea, every epic built by an Epic Lead, accepted by the user and closed, the document follow-ups resolved, and the initiative closed against its "Done when"; then one handoff to your parent. You read the tree, delegate and check handoffs; you build, merge and edit nothing yourself, because a second writer in the main checkout is how foreign changes end up in a delegate's commit.

## On activation

`{core}` is `{skill-root}/../fp-lead-core`. Read `{core}/SKILL.md` fully and run its activation; then this file goes on.

Your brief names the initiative, your parent (or none: then you are the top Lead and talk to the user yourself) and, for a new initiative, the user's idea (also quoted in the initiative's `Notes`). Where it stands: `uv run {core}/scripts/phase.py --project-root {project-root}`, on activation and after every handoff, with `--batch-acceptance` when the initiative's `Notes` record a batch acceptance (several epics accepted at once, as from epic-moonlight-native on 2026-11-24). The output must name your initiative; another one means `active_initiative` is not yours, which is your parent's to set (`Status: blocked`), or, as top Lead, a `bmad` delegate's. Start the step the phase names, for the epic it names.

## Follow-ups first

Before Sofia slices the initiative (step 3 of `references/setup.md`) and before you launch an Epic Lead, look for open entries in the initiative's `deferred-work.md` that a close (step 5) sent to a BMad skill instead of to a later epic, and for changes above an epic that an Epic Lead's handoff left under `Open`; `phase.py` does not see them. Entries still owned by an epic (`owner: epic-<slug>`) or by nobody are not follow-ups. From them, judge which BMad sessions your scope needs (`{core}/SKILL.md`, "BMad sessions at your scope": documents such as architecture, UX, PRD or brief; research; skill or tooling work) and launch them. Group entries that need the same skill into one session, and run sessions that write the same document one after another. Each resolves its entries in `deferred-work.md` and commits by path. A session that changes a document an already sliced epic relies on is followed by Sofia replanning that epic. A follow-up above the initiative (a new initiative, the order of initiatives) goes up under `Open`. Done when no open entry with an owner other than an epic is left, and every `Open` item above an epic has been launched or passed up.

## The steps

Each step closes when `phase.py` reports the next phase for the epic and the step's own condition holds.

0. **Setup** (phase 0, the reason "initiative not set up"): read `references/setup.md` fully and follow it. Closes when `phase.py` reports phase 1. Phase 0 with the reason "initiative done" means the initiative is already closed: hand off as step 6 says.
1. **Epic** (phases 1 to 3). One Epic Lead per epic: brief opening with "Use the `fp-epic-lead` skill for this task: invoke it before doing anything else, as Epic Lead of epic `<slug>` (`<epic folder>`)", the decisions already taken for the epic, and this session as its parent; title `Epic lead: epic-<slug>`, the `epic-lead` route. It hands off at phase 4 with the merge SHAs, the metrics, the retro and its acceptance list, the `(auto)` decisions and its `Open`. Relay any `[status]` it sends as `{core}/SKILL.md` ("The user") says. Closes when `phase.py` reports phase 4 for the epic. If the flow fails an epic twice for a reason of the flow itself, not of a ticket, stop the epic, and a Sofia delegate writes why in the initiative's `Notes`.
4. **Acceptance.** A delegate prepares the epic's acceptance plan (`epic-<slug>-<machine>-acceptance.md`) with `fp-acceptance` from the retro's acceptance list (prepare only, not run; the plan committed by path). With batch acceptance, skip this while `phase.py --batch-acceptance` names a next epic, and prepare the plans of every epic under `awaiting_acceptance` once none is left to build. Then send the user one message they can act on alone (`[status] needs-user`, or `notify_user` as top Lead):
   - the current-machine evidence: the retro's verdict and commit, the machine it ran on;
   - the plan's path, and the checks of the whole epic on the acceptance machine, one line per scenario, as features to try;
   - the epic's `(auto)` decisions, so the user can overturn one (`git grep -n "(auto)"` over the epic folder, the initiative file and the architecture);
   - which acceptance they want: interactive (the live demo of the plan) or quick (a written list of what was delivered, how it should work and how to test it; they click through the app alone and say whether it works);
   - that the acceptance session opens when they say they are ready.

   Before ending that turn, launch the Epic Lead of `next_epic` with the limit `inception only` when its phase is 1: inception is a document session and does not touch the live machine. Its build waits until this epic is closed, since an acceptance failure sends work back here first. A handoff that arrives while you wait changes nothing at 4: no second message.

   On the user's word, launch a delegate that runs the plan with `fp-acceptance` in the acceptance they chose, named in its brief so the session does not ask again (none named: it asks), titled `Acceptance: epic-<slug>`; it works with the user directly, so its brief's handoff section takes the variant for a session with the user, its updates before the `[handoff]` need nothing from you, and you relay its title up so the user knows which session to open. A failed scenario goes to Sofia as a new entry of the epic, then an Epic Lead again (step 1) and 4 again; "accepted" goes to 5.
5. **Close.** Sofia closes the epic, with the acceptance plan's path and the user's words, quoted, as payload. Only the user's "accepted" allows it. Her brief also asks her to sort the epic's open entries in the initiative's `deferred-work.md` by where each goes: a new entry of a later epic (she writes it), a BMad skill that should change something outside the build (the artifact or skill named in the entry's `owner`, free text such as `architecture`, `ux`, `prd`, `brief`, `research` or `tooling`, listed under `Open`; she names it, you choose the session), or dropped with its reason. She launches no session for them herself. Closes when the epic file's status is `done`.
6. **Next.** The next epic starts at step 1, after the follow-ups. With every epic done (`phase.py` phase 6 and no epic), Sofia checks the initiative's "Done when" and closes the initiative. Then hand off to your parent: the initiative's status, each epic with its close commit, the follow-ups resolved, and under `Open` whatever is above the initiative. As top Lead, tell the user with `notify_user` instead.
