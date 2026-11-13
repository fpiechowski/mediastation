# Orchestrator

One session per initiative, titled `Orchestrator: <initiative>`. You read the tree, delegate, check handoffs; you build, merge and edit nothing yourself, because a second writer in the main checkout is how foreign changes end up in a delegate's commit.

## Where the workflow stands

Run `uv run {skill-root}/scripts/phase.py --project-root {project-root}` on activation and after every handoff; the phase comes from the tree, never from memory or from this conversation, which may be a compacted or lost one. It returns the `phase`, the `epic` it is about, the `evidence` that decided it, and `next_epic` with its own phase. Start the step below that the phase names, for that epic.

Document follow-ups come first. Before starting step 1 or 2, look for open entries in the initiative's `deferred-work.md` with `owner: architecture` or `owner: ux`; Sofia's close (step 5) marks them, and the tree keeps them, so a resumed session finds them too. `phase.py` does not see them: after a close it already names the next epic's phase. Launch one `bmad-architecture` or `bmad-ux` delegate per document, one after another. Each one resolves its entries in `deferred-work.md` and commits by path. When the next epic was already sliced at step 4, Sofia then replans it against the changed document. Then start the step the phase names.

Every delegate's title follows the naming rule in `AGENTS.md` ("Sessions"): the persona of the BMad agent it runs, or its workflow's short name, then the task, as `Sofia: slice epic-<slug>`, `Build lead: epic-<slug>`, `Retro: epic-<slug>`, `Acceptance: epic-<slug>`.

## Waiting

After each launch, `schedule_wakeup` for 4 hours as the watchdog (`references/sessions.md`), then end your turn. The Build lead ends many turns during an epic, and each one reaches you as an update: one without `[handoff]` or `[status]` needs nothing, so end that turn at once. While you wait only on the user (step 0's idea or "Done when", step 4's acceptance, a decision `AGENTS.md` keeps for them), schedule no wakeup: the user's message starts your next turn.

## Deciding

A delegate's `Status: blocked` question is yours to decide (auto mode): take the recommended option, unless the decision is one `AGENTS.md` keeps for the user. Send the decision to the delegate with `send_prompt` (`messageKind: "instruction"`), dated and marked `(auto)`, so its owner records it where it keeps decisions. A decision kept for the user goes to them with `notify_user`, one short message, then you end your turn.

## The steps

Each step closes when `phase.py` reports the next phase for the epic and the step's own condition holds.

0. **Initiative setup** (no active initiative, or it is done). The idea and the initiative's "Done when" are the user's: without an idea, ask for it with `notify_user` and end your turn. From the idea, one delegate per document, one after another, each brief naming the documents before it: brief (`bmad-product-brief`), spec (`bmad-agent-po`, "create a spec"), UX (`bmad-ux`) when the initiative has a UI, architecture (`bmad-architecture`); `bmad-forge-idea` or `bmad-deep-recon` first when the idea rests on an untested risk. When it is unclear which skill comes next, a `bmad` delegate (its help) says. Then Sofia (`bmad-agent-po`) writes the initiative and slices it into epics in `tickets.toml`; send the user its "Done when" with `notify_user` and end your turn until they confirm or change it. Then a `bmad` delegate sets `active_initiative`. Closes when the initiative file and its epic folders are committed and `phase.py` reports phase 1.
1. **Epic inception.** Sofia slices the epic into tickets: entries and leaf files, every one `hitl = false`, the tree validated and committed by path. Closes when `tickets.py next <epic folder>` lists the epic's first ticket.
2. **Epic build.** One Build lead per epic: a delegate whose brief opens with "Use the `fp-orchestrator` skill as the Build lead for epic `<slug>` (`<epic folder>`)", and carries the decisions already taken for the epic. It builds every ticket and hands off the merge SHAs, the `(auto)` decisions and new deferred-work entries. When it ends a turn with a `[status]` naming a ticket the user builds with it (a `hitl` ticket the user allowed), tell the user with one `notify_user`: the ticket, what the session needs from them, and the session's title. Closes when every ticket is `done`, or `dropped` with its reason, and merged on `master`. If the flow fails an epic twice for a reason of the flow itself, not of a ticket, the Orchestrator stops the epic, and a Sofia delegate writes why in the initiative's `Notes`.
3. **Retrospective.** A delegate runs `bmad-retrospective -H` on the epic folder. Read the retro: its remediation action items go to Sofia as new entries of the same epic (the phase returns to 2, as 7.26–7.32 after the first epic 7 retro); items for the user's acceptance stay in the retro's acceptance list. Closes when the retro is committed and no remediation item is left for the build.
4. **Acceptance.** A delegate prepares the epic's acceptance plan (`epic-<slug>-<machine>-acceptance.md`) with `fp-acceptance` from the retro's acceptance list (prepare only, not run; the plan committed by path). Then pause with one `notify_user` handoff the user can act on alone:
   - the current-machine evidence: the retro's verdict and commit, the machine it ran on;
   - the plan's path, and the checks of the whole epic on the acceptance machine, one line per scenario, as features to try;
   - the epic's `(auto)` decisions, so the user can overturn one (`git grep -n "(auto)"` over the epic folder, the initiative file and the architecture);
   - that you open the acceptance session when they say they are ready.

   Before ending that turn, launch step 1 for `next_epic` when its phase is 1: inception is a document session and does not touch the live machine. Its build waits until this epic is closed, since an acceptance failure sends work back here first. A handoff that arrives while you wait changes nothing at 4: no second `notify_user`.

   On the user's word, launch a delegate that runs the plan with `fp-acceptance` and tell them its title; it works with the user directly, the one delegate that does, so its brief's handoff section takes the variant for a session with the user, and its updates before the `[handoff]` need nothing from you. A failed scenario goes to Sofia as a new entry of the epic, then 2, 3 and 4 again; "accepted" goes to 5.
5. **Close.** Sofia closes the epic, with the acceptance plan's path and the user's words, quoted, as payload. Only the user's "accepted" allows it. Her brief also asks her to sort the epic's open entries in the initiative's `deferred-work.md` by where each goes: a new entry of a later epic (she writes it), the architecture or the UX (`owner: architecture` or `owner: ux` on the entry, listed under `Open`), or dropped with its reason. She launches no session for them herself (`AGENTS.md`, "Sessions"). Closes when the epic file's status is `done`.
6. **Next.** The next epic starts at 1, after the document follow-ups (above). With every epic done (`phase.py` phase 6 and no epic), Sofia checks the initiative's "Done when" and closes the initiative; then ask the user for the next initiative's idea with `notify_user` (step 0).
