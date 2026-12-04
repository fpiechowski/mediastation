# Quick

Outcome: the user's verdict on the epic, recorded in the acceptance plan, from their own test of the app. You do not present, press, launch or check anything live: the user works through the app alone from one message you write, then tells you whether it all works. The plan's readers are the same as after an interactive run (Sofia closing the epic, `bmad-build` fixing a defect), so every point's result quotes the user and every defect is a failed row they can act on without this session.

`A` below is `uv run {skill-root}/scripts/acceptance.py`.

## The plan

For a backlog acceptance (frontmatter `epic: backlog`): the sources are each ticket's leaf file (its acceptance criteria stand for the Done when) and its plan (`## Verification` stands for the Behavior verification); there is no retrospective, no `deferred-work.md` and no epic to close. A failed point goes to Sofia (`bmad-agent-po`) as a new backlog ticket; "accepted" closes nothing, the plan's `verdict` ends it.

Read the sources an interactive plan cites (the epic's Done when, the retrospective's acceptance list and Behavior verification, `deferred-work.md` entries deferred to this acceptance); the scope is the same, what only the acceptance machine can show. An interactive plan already prepared in the file is the best source: its What we accept carries over, and each Demo segment becomes a point.

- No plan yet: write it with the frontmatter of an interactive plan (`epic`, `type: acceptance-plan`, `machine`, `base_head`, `created`, `status`) and `mode: quick`, then a title, What we accept (for a stakeholder, what the product's user can now do, no log vocabulary), Sources, and the quick pass.
- A plan exists: keep every line of it and append the quick pass at the end, so filled results, halt notes and prepared scenarios stay as they were; `A meta <plan> --set mode=quick`.

The quick pass, in the plan's language: a heading with the date, HEAD and machine; a points table `| # | Feature | How it should work | How to test | Done when |` with one row per feature the product's user would recognise by name (Q1…, in the order they are to try them); the acceptance criterion in a sentence or two; then a results table `| # | Result | Evidence |` with an empty row per point, last in the file; only `## Werdykty` comes after it. The script reads the last `#` table as the results and, in a `mode: quick` plan, the last five-column table above it as the points. How to test names the start state, the presses on the device the user holds as its buttons are labelled, and what they should see when it works. `A next <plan>` lists what the script cannot read; fix it until `problems` is empty.

Build the app at HEAD off stage (`{workflow.build_command}`), as an interactive run's preparation does: a stale build has the user accept something other than the epic. When the build fails, the message is that failure and what would unblock it, instead of the points.

## The message

One message in the user's language, plain text they can follow away from the conversation:

1. what the epic delivered, briefly, feature by feature;
2. how each feature should work, point by point, with its Q number so they can answer by number;
3. how to test each one themselves: where to start, what to press, what they should see.

Close it by asking them to come back when done and say whether everything works, and for anything that does not, which point and what they saw. Set `A meta <plan> --set status=in-progress` and end your turn.

## The verdict

When the user answers:

- Fill every point from their words, the date and HEAD in the result: `A fill <plan> Q<n> --result "pass (<date>, HEAD <sha>) user: <their words, short>" --evidence "user: \"<their words, quoted>\""`. A point that does not work is `fail` the same way, plus a new entry in `deferred-work.md` in its existing format, origin naming the plan and point, its id in the result. A point they did not try is `n/a` with that reason. "Everything works" settles every point; a point their answer leaves open gets one short question naming it.
- The verdict is theirs: `accepted` when they accept the epic, `not accepted` otherwise; a failed point with no word on acceptance gets one question. `A meta <plan> --set verdict=<accepted | not accepted> --set status=executed`, then a "User verdict" line with the date and their words quoted verbatim under the results table.
- End the plan with `## Werdykty` (`{skill-root}/SKILL.md`, "Verdicts per ticket"). Then run `{workflow.on_complete}` when it is set.
- Hand over and stop: "accepted" goes to Sofia (`bmad-agent-po`), who closes the epic, with the plan named; each failed point goes to `bmad-build` with the point, the user's words and its deferred-work entry. Diagnosis is theirs, not this session's.
