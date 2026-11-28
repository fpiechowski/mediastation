# Setup of a new initiative (step 0)

Read by the Initiative Lead (`fp-initiative-lead`) when `phase.py` reports phase 0 with the reason "initiative not set up". `{core}` is `{skill-root}/../fp-lead-core`. Done when the initiative file and its epic folders are committed, the user has confirmed its "Done when", and `phase.py` reports phase 1.

1. The idea and the initiative's "Done when" are the user's. Without the idea in your brief, ask for it (`[status] needs-user`, or `notify_user` as top Lead, as `{core}/SKILL.md` "The user" says) and end your turn.
2. From the idea, one delegate per document, one after another, each brief naming the documents before it: brief (Mary, `bmad-agent-analyst`, "create a brief"; the `bmad-product-brief` skill no longer exists), spec (`bmad-agent-po`, "create a spec"), UX (`bmad-ux`) when the initiative has a UI, architecture (`bmad-architecture`). `bmad-forge-idea` or `bmad-deep-recon` comes first when the idea rests on an untested risk. When it is unclear which skill comes next, a `bmad` delegate (its help) says. Their sessions take the tag `wf-setup`.
3. Sofia (`bmad-agent-po`) writes the initiative and slices it into epics in `tickets.toml`, committed by path.
4. Send the user the initiative's "Done when" for confirmation, the same way as step 1, and end your turn until they confirm or change it. A change goes to Sofia, who records it in the initiative file with its date.
