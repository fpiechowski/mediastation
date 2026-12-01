# Backlog acceptance

Read by the Backlog Lead when its build is done. `{core}` is `{skill-root}/../fp-lead-core`. The user's verdict on the delivered tickets is theirs alone; this file gets them a plan and a session for it.

Read `uv run {core}/scripts/phase.py --project-root {project-root} --scope backlog`, and act on its `state`:

- `needs-acceptance-plan`: a delegate, title `Acceptance: backlog`, prepares (does not run) a backlog acceptance with `fp-acceptance` for the tickets under `delivered`, its brief naming each ticket's file name; it commits the plan by path. Then the message below.
- `awaiting-acceptance`: a plan already waits for the user's verdict: the message below for it, and no new plan. Tickets delivered since then go into the next plan, after that verdict.
- `clear`: nothing waits; go back to "Handing off".

With `acceptance` headless (`{core}/SKILL.md`, "The mode"), send no message and launch no acceptance session: hand off `Status: partial`, with the reason "waiting for the user's acceptance" and the plan's path.

Otherwise send the user one message they can act on alone (`[status] needs-user`, or `notify_user` as top Lead):

- each delivered ticket with its `merge` SHA from `phase.py`, told as what the product's user can now do;
- the plan's path;
- the `(auto)` decisions in those tickets' leaf files and plans, so the user can overturn one;
- the choice of an interactive or a quick acceptance;
- that the acceptance session opens when they say they are ready.

On the user's word, a delegate runs the plan with `fp-acceptance` in the acceptance they chose, named in its brief so it does not ask again; title `Acceptance: backlog`; its reporting section takes the variant for a session with the user. Relay its title up (`[status] join-session`, or `notify_user` as top Lead). On its handoff: each failed scenario goes to Sofia (`bmad-agent-po`) as a new backlog ticket, which the next run builds; then hand off.
