# Schema of `tools/coverage-map.json`

The coverage map says, for each step of a live check and each desktop test, what covers it. It is defined by AD-22 in `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`. The map test is `tools/test-coverage-map.ps1` (ticket 3.3); it is the last step of the gate, `coverage-map`, and it checks this schema. A rule here that the test does not check yet is marked "not checked yet".

The file is JSON, ASCII only, with no BOM (the map test checks it: `FAIL map: the file has a BOM`, `FAIL map: the file is not ASCII ...`; DW-425, ticket 3.5). Windows PowerShell 5.1 (`ConvertFrom-Json`), PowerShell 7 and Node (`JSON.parse`) all read it.

## File

```json
{ "schemaVersion": 1, "items": [ ... ] }
```

| Field | Type | Rule |
|---|---|---|
| `schemaVersion` | number | Required. It is `1`. A change that a reader of this file in the repository cannot read raises it. A change that every reader reads (for example `run` as a list, ticket 6.4, or a new sentence in a rule) does not. |
| `items` | array | Required. One object for each item, in any order. |

## Item

An item has no field other than the ones below.

| Field | Type | Required | Rule |
|---|---|---|---|
| `id` | string | always | Unique. It never changes, and a removed `id` is never used again (not checked yet: the map test sees only the current file, not its history). Forms: `<check>#<step>` (for example `check-release-package#2`), `desktop:<full class name>`, `desktop:check-checks-module#<case>` (for `desktop:` the map test checks `desktop:` and a text without white space; `desktop:<full class name>` it also checks against the test sources, see "Desktop classes", ticket 3.20; `desktop:check-checks-module#<case>`: the bijection with `$desktopCases`, see "Desktop cases of a check", ticket 3.21). The id comparisons are case-sensitive. `<check>` is the file name of the check without `.ps1`. `<step>` is an element of the `$Steps` of that check, the same text as in its `STEP <id> ...` line. The map test checks that each step of a `$Steps` has one item and each item `<check>#<step>` has a step (a bijection); for `desktop:<full class name>` items it also checks the bijection with the test classes that have the Desktop trait (see "Desktop classes"); for `desktop:check-<check>#<case>` items it checks the bijection with the `$desktopCases` of the check (see "Desktop cases of a check", ticket 3.21). |
| `status` | string | always | `covered`, `live-only` or `gap`. |
| `tests` | array of string | `covered` only | At least one name. It is absent for `live-only` and `gap`. Each name is `<runner>:<id>` (see "Tests"). |
| `reason` | string | `live-only` and `gap` | Why a test does not cover the item. Optional for `covered`; there it names the live rest, the part that no L0-L4 test sees, and a `covered` item with such a reason meets R2 (gap=0). |
| `owner` | string | `gap` only | The epic (`epic-<slug>`) or the ticket ref that closes the gap. The form is `epic-<slug>`, `<n>.<m>` (a ticket of an epic) or `backlog-<n>`. |
| `excluded` | string | no | A `DW-<n>` entry. It marks a step that is a known red step, and only an item `<check>#<step>` with the status `live-only` or `gap` may have it (ticket 6.7, AD-22): on a `covered` item it would hide the regression that the live run must show, and a `desktop:` item has no step. It excludes the whole step (DW-439), in every call of the `run` of the item: there is no field for a sub-step, for the prefix of a problem or for one call. A call whose line of the step is a clean `FAIL` is `excluded` whatever the reason of the failure, so a new failure of a known red step is hidden until the entry is closed. The live run script scores that step `excluded` (the reason is the `DW-<n>`), not FAIL, when the STEP line of the step in a call of the `run` of the item is a clean `FAIL`: `PASS` stays `pass`, the other results stay as they are, and a `fail` with a reason (`no-reason`, `bad-step-line`, `not-selected`, `bad-run`) is an error of the check or of the map and stays `fail`. The check itself still prints `PASS` or `FAIL` in its STEP line: `excluded` is not a result of the STEP line. `check-netflix-dpad` reads the field at its start (`Get-MapExclusions`) and takes it only on a numbered step of its `$Steps`, because its verdict assigns a sub-step (`13e`) to its numbered step; the map test says the same. The rule of the field is one function, `Get-MapItemExclusion` of `tools/check-netflix-dpad/verdict.ps1`, which the check and `tools/live-run.ps1` both read. Lines: `FAIL <id>: excluded is allowed only for a live-only or gap item of a check step` and `FAIL <check-netflix-dpad#step>: excluded of check-netflix-dpad must be on a numbered step (the check reads it at its start)`. |
| `needsPerson` | boolean | no | Only `true`, and only on an item `<check>#<step>` with the status `live-only` or `gap` (ticket 6.7, DW-453; line `FAIL <id>: needsPerson is allowed only for a live-only or gap item of a check step`). The step waits for a person, so the item belongs to the acceptance (L8). |
| `run` | string or list of strings | `live-only` and `gap` | The live check as a person starts it: the file from the root of the repository and its parameters, without a step. For an item `<check>#<step>` it starts with `tools/<check>.ps1`, followed by the end of the text or a space. A list names each call of a step that runs in more than one mode (AD-22): it is not empty, each element is a string that is not empty and has the form of a single `run` (the rule of the prefix holds for each element), and no call is in it twice. The result of the item is the worst result of its calls: `fail`, then `could-not-run`, then `excluded`, then `not-applicable`, then `pass`. Scenario rule of `check-osk-netflix` (ticket 6.5, DW-449): the run of an item `check-osk-netflix#<step>` is the call of the scenario of its step, equal to it (not a prefix; in a list each element is). A step that starts with `F` is `tools/check-osk-netflix.ps1 -Target foreground`, a step that starts with `M` is `tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight`, every other step is `tools/check-osk-netflix.ps1 -Target web` (the rule `$own` of `Get-OskStepResults`). The text of the line is `FAIL <id>: run must select the scenario of the step: <call>` for a string and `FAIL <id>: run element <n> must select the scenario of the step: <call>` for an element of a list (the number counts from 1). A call that breaks the rule of the prefix has only the line of that rule. Switch rule (backlog-41, AD-22 "A step of a mode that does not run", DW-505): the run of an item `<check>#<step>` selects its step. A table `$switchStepRules` in `tools/test-coverage-map.ps1` says, for the steps of `check-netflix-dpad` (`-EpisodePrompts`), `check-home-s10` (`-SkipShellTopPass`, `-Restore`, `-Targets`), `check-browserhost-e2e` (`-Phases`), `check-audio-tiles` (`-NetflixStandIn`, `-MoonlightStandIn`, `-CrashRecovery`), `check-supervise` (`-Netflix`) and `check-update` (`-GitHub`), whether the call must have a switch, must not have it, or must name the step in its list. A switch is matched by the prefix of its name, with no regard to the case, a simplification of how PowerShell binds it (`-SkipShellTop` is `-SkipShellTopPass`; the guard does not check that the prefix is unique, does not prefer the exact name of another parameter, reads the name only, not the value, and does not read a value bound by position); a list value is read from `-<Switch> a` or `-<Switch>:a` (the guard also reads a comma list such as `-<Switch> a,b`, but the run script refuses it as `bad-run`) and its names are compared in the ordinal way, except for `-Phases` of `check-browserhost-e2e`, which the check lower-cases (no regard to the case). An item with `needsPerson: true` is outside the rule. A call that has passed the rule of the prefix is read; the text of the line is `FAIL <id>: run does not select the step: the call has no -<Switch>` (a step that needs the switch), `FAIL <id>: run does not select the step: the call has -<Switch>` (a step that the switch takes away) or `FAIL <id>: run does not select the step: -<Switch> of the call does not name <name>` (a list), and `FAIL <id>: run element <n> does not select the step: ...` for an element of a list (the number counts from 1). The rule gives one line for one call: the first rule of the table that the call breaks. |

## Tests

`<runner>:<id>`. The runner is one of this closed list. The map test checks the runner, a non-empty `<id>` and the form of `<id>` for every runner (below; ticket 3.6 added `vitest`, `vitest-edge` and `node`).

| Runner | `<id>` |
|---|---|
| `dotnet` | `Namespace.Class.Method`: no white space and no bracket, at least two dots (a theory is one name, without its arguments) |
| `vitest`, `vitest-edge` | `<path from web/>#<describe and it names joined with ' > '>`, for example `vitest:shell/src/focus.test.ts#createFocusEngine > move > recover`. The path has no drive letter, no leading `/` and no `\`, then `#` and a name that is not empty (the first `#` splits them). |
| `node` | `<path from the repository root>#<test name>` (the names of the `<testsuite>` and `<testcase>` elements above the test, a subtest has the name of its parent test first, are joined with ' > '), for example `node:tools/netflix-probe-common.test.mjs#resumeFromModel: ...`. Same rules for the path. |
| `selftest` | `<check>#<case>` (`<check>` is `check-[a-z0-9-]+`, `<case>` is not empty): a case of the `-SelfTest` of the check, with the name of its `CASE <result> <case>` line (`Write-CaseResult`); only a `CASE` line makes an inventory record, so a self-test of a live check needs `Write-CaseResult` before its cases can be named here (tickets 3.7 to 3.19 do it; `check-release-package` did it in ticket 3.5) |
| `check` | `<check>#<case>`: a case of a pure check from the table of the gate |

The map test accepts a name only when the gate inventory of the same run has it as executed and passed (see "Inventory").

## Inventory

The gate (`tools/run-gates.ps1`, ticket 3.5, AD-22) writes the inventory of a run in `<LogDir>\inventory\`, and the map test (`tools/test-coverage-map.ps1 -InventoryDir <LogDir>\inventory`) reads it. The files are UTF-8 without a BOM, one JSON object in each line, and they belong to the run: the folder of the run is made new before the first step, so no file of an earlier run is in it.

| File | Written by | Record |
|---|---|---|
| `dotnet.jsonl` | the step `dotnet-test`, from its TRX files | `{"runner":"dotnet","test":"<Namespace.Class.Method>","result":"PASS\|FAIL\|SKIP","rows":<n>}`: one record for each name of a `TestMethod` (`className` + `.` + `name`); a theory has one record for all its rows. `PASS` when every row is `Passed`; `FAIL` when a row has an outcome other than `Passed`, `NotExecuted` and `NotRunnable`; else `SKIP`. |
| `vitest.jsonl` | the step `npm-test`, from its Vitest JSON report (`<LogDir>\npm-test.vitest.json`; ticket 3.6) | `{"runner":"vitest","test":"<path from web/>#<names joined with ' > '>","result":"PASS\|FAIL\|SKIP","rows":<n>}`: one record for each name. `passed` is `PASS`; `failed` and any status not named here is `FAIL`; `skipped`, `pending` and `todo` are `SKIP`. A name that the report has twice is one record (`rows` = 2): `PASS` when every row is `PASS`, `FAIL` when a row is `FAIL`, else `SKIP`. |
| `vitest-edge.jsonl` | the step `npm-test-edge` (L3; since ticket 4.8) | the same form as `vitest.jsonl` with `"runner":"vitest-edge"`. |
| `node.jsonl` | the step `selftests`, from the JUnit report of `node --test` (`<LogDir>\selftests\node-test.junit.xml`; ticket 3.6) | `{"runner":"node","test":"<file from the repository root>#<names of the `<testsuite>` and `<testcase>` elements above it and its own name, joined with ' > '>","result":"PASS\|FAIL\|SKIP","rows":<n>}`: one record for each `<testcase>`; a child `<skipped>` (`skip` or `todo`) is `SKIP`, a child `<failure>` or `<error>` is `FAIL`, else `PASS`. Same rule for a name that is reported twice. |
| `cases.jsonl` | the step `selftests` (the file is made there, also empty), and each step of a pure check (it appends) | `{"runner":"selftest\|check","check":"<check>","edition":"5.1\|7","case":"<case>","result":"PASS\|FAIL\|SKIP"[,"reason":"<reason>"]}`: one record for each line `CASE ...` of the output of a self-test (`selftest`) or of a pure check (`check`) in each edition; `reason` only for `SKIP`. |

A line that starts with `CASE ` but is not a line of `Write-CaseResult`, and a case that one output prints twice, are a `FAIL` of the step that read it. A result of a TRX file that has no `TestMethod` is a `FAIL` of `dotnet-test` and no `dotnet.jsonl` is written. A report that is not there (Vitest JSON or `node --test` JUnit), a report without a test, a Vitest test file without a test (a load error) and a test file outside `web/` are a `FAIL` of the step that reads the report (`npm-test`, `npm-test-edge`, `selftests`).

Skips (ticket 3.6, AD-20, "Skips of every runner"): the gate counts the skips of every runner. A `SKIP` record in `vitest.jsonl` or `node.jsonl` (`skipped`, `pending` or `todo`), and any line `CASE SKIP` of a self-test, are a `FAIL` of the step that read them. A line `CASE SKIP <case>: <reason>` of a pure check is a `FAIL` of its step, except in `check-checks-module` with the reason `-NoDesktop`; there the number of such lines must be the number `n` of the line `NODESKTOP excluded=<n>`. The reason `deferred DW-409` is a `FAIL` like any other since ticket 4.7 (DW-409 is closed): the line `DEFERRED excluded=<n>` must be there, and `n` must be 0. A run of `check-checks-module` with `-NoDesktop` that lacks one of the two lines is a `FAIL` of its step: no line is not 0 (ticket 3.21). The report of the gate has one line `RUNNER <runner> passed=<n> failed=<n> skipped=<n>` for each runner, counted from these files.

Rule of the map test, for each name `<runner>:<id>` of a covered item (all comparisons are ordinal):

- `dotnet:<id>`, `vitest:<id>`, `vitest-edge:<id>` and `node:<id>` pass when the file of the runner has at least one record with `test` = `<id>` and every such record is `PASS`. A record whose `runner` is not the runner of its file is `FAIL inventory: <file> line <n> ...`.
- `selftest:<check>#<case>` and `check:<check>#<case>` (split at the first `#`) pass when the records of `cases.jsonl` with that `runner`, `check` and `case` are `PASS` in `5.1` and in `7` and none has another result.
- A name that is not in the inventory is `FAIL <id>: ... is not in the inventory`; one that did not pass is `... did not pass in the inventory`.
- A runner without an inventory file is `FAIL <id>: no inventory for runner <runner>`: `vitest-edge` has no file when its step `npm-test-edge` did not run, and a run without `-InventoryDir` has none for any runner.
- A line of an inventory file that is not a record is `FAIL inventory: <file> line <n> ...`.

## Desktop classes

Ticket 3.20 (AD-20, AD-22, R1). The tests with the xUnit trait `[Trait("Category", "Desktop")]` open real windows or Notepad and take the foreground, so no gate run executes them. Each such test class has one item `desktop:<full class name>` in the map (for example `desktop:MediaStation.App.Tests.OskKeyShapeTests`), and each item `desktop:<x>` that is not `desktop:check-<check>#<case>` has such a class (a bijection, case-sensitive). A new class with the trait and no item makes the gate red.

The map test reads the classes from the source in the tests folder (`-TestsDir`, default `tests\` of the repository), not from a list. The reader is a port of the reader in `DesktopTraitGuardTests`:

- It reads each `*.cs` file below the folder, in the ordinal order of the relative path with `/`. A path with a segment `bin` or `obj` (any case) is not read. A file without the text `"Desktop"` (with the quotes) is skipped.
- A lexer of C# makes two views of the text: `Code` (the comments and the text of the literals are blanks) and `Full` (only the comments are blanks). It knows `//` and `/* */` comments, char literals, plain, verbatim (`@"..."`), raw (`"""..."""`) and interpolated (`$`, `$@`, `@$`, `$$"""`) strings, with their holes and braces.
- A type of the top level (`class`, `struct`, `interface`, `enum`, `record`; not inside the body of another type) is a Desktop class when its header has `Trait("Category", "Desktop")` (also `Trait(...)` with the `Attribute` suffix and with a namespace prefix). The header is the `Full` text from the last `;`, `{` or `}` of `Code` before the declaration. The class needs no test attribute.
- The full name is the namespace (file-scoped or block, joined with `.`) and the name of the type, without a leading `@`. A class in more than one file (`partial`) is one class.

The map test prints these lines for the Desktop classes (the first two are the two directions of the bijection):

- `FAIL desktop:<name>: the class has the Desktop trait (<path>) but no item in the map`
- `FAIL desktop:<x>: the item has no class with the Desktop trait in the tests`
- `FAIL map: the folder of the tests <dir> does not exist` (and no bijection)
- `FAIL tests: <path> is not readable: <message>` (a file below the tests folder that cannot be read; `<where>` is `tests`)

An item of a Desktop class is `live-only`: the observation needs a real desktop session. Its `reason` says what the class observes, and its `run` is `dotnet test MediaStation.slnx --filter "Category=Desktop"` (the live run of the Desktop tests, L5, one run for every class). The gaps of the reader (a nested class, a trait through a base class or a constant, a generic class) are in `DW-442`: the script of the live run closes them (ticket 6.15). It runs this command itself, with the TRX logger, and judges each class from the rows of that class in the TRX files (the name of a row is the `TestMethod`, `className` and `name`): a row that is not `Passed`, `NotExecuted` or `NotRunnable` is `fail`; more than one skipped row with the text DW-310 or DW-311 is `fail` (AD-20); one skipped row is `could-not-run skipped`; a class with no row, no TRX file or only `NotRunnable` rows is `could-not-run no-test`; the rest is `pass`. A class that ran with no item in the map is a new row `desktop:<class>` in `report.json`, with `mapStatus` null and `fail no-map-item`. The script checks that the `run` of each item `desktop:<class>` is exactly this text (`fail bad-run` otherwise).

## Desktop cases of a check

Ticket 3.21 (AD-22, DW-419). `tools/check-checks-module.ps1` is a pure check without `$Steps`. Its cases need a real desktop (a screenshot, a WinForms window), so the gate runs it with `-NoDesktop` and no gate run executes them. The check lists them in `$desktopCases`, and the map has one item `desktop:<check>#<case>` for each (for example `desktop:check-checks-module#save-evidence-record`). Each item `desktop:check-<check>#<case>` has a case in the `$desktopCases` of its check (a bijection, case-sensitive, ordinal).

- Source: the list `$desktopCases` of a file `tools/check-*.ps1`, read from the AST in the same parse as `$Steps` (the file is never run). The rules of the declaration are the rules of `$Steps` with these differences: the variable is `$desktopCases`, the word of the texts is `case`, and an empty list is allowed. One assignment at the top level (a scope prefix is allowed, the name has no case), a literal `@(...)` of constant strings, each case an id of the form `[0-9A-Za-z][0-9A-Za-z-]*`, no case twice. A local variable in a function is not a declaration.
- Not read: the list `$deferredEdgeCases` of the same check. It is an empty literal `@()` since ticket 4.7: it held the Edge cases that waited for DW-409 (`tools/adr-gate-nodesktop-skips-headless-edge-cases.md`). Its cases have no item `desktop:`: a case in the wrong list is a `FAIL` of the bijection in both directions.
- A check with a syntax error or a bad declaration of `$desktopCases` has no bijection of cases. A bad `$desktopCases` does not change the bijection of the steps of that check, and a bad `$Steps` does not change the bijection of its cases.
- `run` of such an item starts with `tools/<check>.ps1` (the rule of the items `<check>#<step>`). For `check-checks-module` it is `tools/check-checks-module.ps1 -DesktopOnly` (a run without `-NoDesktop` and without `-DesktopOnly` executes the desktop cases too, but also all the other cases). The switch `-DesktopOnly` of `tools/check-checks-module.ps1` (ticket 6.14, AD-22) is the opposite of `-NoDesktop`: it runs only the cases of `$desktopCases` (no Edge case, no AST rule, no other case), prints one `CASE` line for each case that has a result and the line `DESKTOPONLY cases=<n>`, and ends with the verdict. Its `CASE` lines are the source of the result of an item `desktop:check-checks-module#<case>` in the live run of an epic (AD-22); a case with no `CASE` line has no result, and the script of the live run judges it (`could-not-run`), not the check. With `-NoDesktop` or with `-EdgeOnly` the switch is refused: one line with the reason, no `CASE` line, exit code 1. The run does not happen in a build or in the gate (it opens a window and takes a screenshot). Since ticket 6.15 the `run` of these items has the `-DesktopOnly` switch (it tells how a person runs the source of the item, AD-22; the `id` does not change). The script of the live run runs that command itself, in Windows PowerShell 5.1, and judges each item `desktop:check-checks-module#<case>` from its `CASE` line: `CASE PASS` is `pass`, `CASE FAIL` is `fail`, `CASE SKIP` is `could-not-run skipped`, two lines of one case are `fail`, and a case with no line (or a run that stopped) is `could-not-run no-test`. The script checks that the `run` of each such item is exactly this text, and an item `desktop:check-<other>#<case>` has no L5 source (`fail bad-run`).
- An item of a desktop case is `live-only`: each case observes a real screenshot, a real WinForms window or the screen size from WMI.

The map test prints these lines (the first four are the declaration, the last two the bijection):

- `FAIL <check>: the file assigns $desktopCases <n> times at the top level; it must do it once`
- `FAIL <check>: $desktopCases must be a literal @(...) of strings (an array of constant strings, no variable and no expression)`
- `FAIL <check>: the case "<x>" is not an id of the form [0-9A-Za-z][0-9A-Za-z-]*`
- `FAIL <check>: the case "<x>" is in $desktopCases twice`
- `FAIL desktop:<check>#<case>: the case is in $desktopCases of <check> but has no item in the map`
- `FAIL <id>: the item has no case in a $desktopCases declaration`

A wrong `run` of such an item is `FAIL <id>: run must start with tools/<check>.ps1`.

## The STEP line

A live check declares its steps in one literal, `$Steps = @(...)`, a statement of the top level of the script with constant strings only, no double and one assignment. Another assignment of `$Steps` in a live check (a local variable `$steps` in a function, a script block or a statement block; a `+=`; a `Set-Variable`) is a problem, see "Live and pure checks (ticket 3.22)" below; a function parameter `$Steps` is not an assignment. The file name of a check is `check-<lower-case letters, digits and ->.ps1`, so that its items can have an id. It prints one line for each step:

```
STEP <id> PASS|FAIL|NOT-APPLICABLE|COULD-NOT-RUN [<reason>]
```

`Write-StepResult` in `tools/MediaStation.Checks.psm1` prints it (the map test checks that a live check calls it for each step and that it has `$Steps`: ticket 3.22, below), and `Get-StepLineProblems` counts the lines of an output against `$Steps`. A reason is allowed only with `NOT-APPLICABLE` and `COULD-NOT-RUN`. It is `no-hardware:<kind>`, `limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned`, `needs-person`, `not-selected` (a part that the parameters of the call left out), `no-content` (the account has no title, tile or button that the step needs), `foreground-refused` (the system did not give the window the foreground), `no-build` (MediaStation.exe is not built) or `not-under-runner` (a live run outside `tools/live-run.ps1` with no `-Manual`: AD-21, ticket 6.13). A reason is mandatory with these two results; a check that has no reason that fits writes `FAIL` (ticket 6.22). One reason has one result (ticket 6.23): `NOT-APPLICABLE` for `no-hardware:<kind>`, `needs-person`, `not-selected` and `no-content`; `COULD-NOT-RUN` for `limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned`, `foreground-refused`, `no-build` and `not-under-runner`. `Get-StepReasonResult` in the module gives the result of a reason, and `Get-StepLineProblems` rejects a pair outside the two lists. For such a pair, a missing reason or a reason that is not on the list, `Write-StepResult` prints `STEP <id> FAIL` and a `PROBLEM:` line that names the step, the result and the cause (ticket backlog-50, DW-497).

## Live and pure checks (ticket 3.22)

The map test is strict (AD-22, the guard L0). A pure check is a row of `$pureCheckTable` in `tools/run-gates.ps1`. Every other `tools/check-*.ps1` is a live check. The test reads the table with the AST (`<ToolsDir>\run-gates.ps1`, never run): one assignment `$pureCheckTable = @(...)` at the top level of rows `[pscustomobject]@{ Check = '<check>'; ... }` with a constant `Check`. The pure checks are the checks that have no steps.

A problem with the gate script switches the rules of the live and the pure checks off for the run. The other rules run as before. The lines are:

- `FAIL map: the gate script <path> does not exist; the pure checks are the rows of its $pureCheckTable`
- `FAIL map: the gate script <path> has a syntax error: <message>`
- `FAIL map: the gate script <path> has no literal $pureCheckTable at the top level (one assignment of @(...) of [pscustomobject]@{ Check = '<check>'; ... } rows with a constant Check)`
- `FAIL <check>: the pure check is a row of $pureCheckTable but tools/<check>.ps1 does not exist`

Rules of a live check. A file with a syntax error has only its line of the syntax error.

- `FAIL <check>: a live check must assign $Steps at the top level (the pure checks are the rows of $pureCheckTable in tools/run-gates.ps1)`. A bad declaration (twice, not a literal, empty) has only its lines above.
- `FAIL <check>: line <n> sets the variable Steps with <command>; a live check declares its steps only in the literal $Steps`. The command is Set-Variable or New-Variable (also `sv`, `set`, `nv`) with the name `Steps` in `-Name`, `-Name:` or the first positional argument.
- `FAIL <check>: line <n> assigns $Steps again (in a function, a script block or a statement block); a live check assigns $Steps only in its declaration`. Any assignment of `Steps` (also `+=`, with a type, with a scope prefix, any case) that is not a statement of the top level counts. A function parameter `$Steps` and a `foreach` variable are not assignments.
- `FAIL <check>#<step>: the step has no call Write-StepResult -Id '<step>' in tools/<check>.ps1`. A step of a good declaration needs a call with its id as a constant string (any quote, a bare word or a number) in `-Id`, `-Id:` or, with no `-Id`, the first positional argument. The comparison is ordinal. A call with the id in a variable does not count.
- `FAIL <check>: the check has -SelfTest but no case counts its STEP lines (no call of Get-StepLineProblems with -Lines and -Steps in the check or in a script of its -Scripts list)`. A check with a script parameter `SelfTest` needs the call in its file or in a `check-*.ps1` file of the tools folder that a constant list `-Scripts @('<file>.ps1', ...)` of a command in the check names (the call of `run-check-selftests.ps1`). The test does not prove that the call counts the lines of this check.

Rule of a pure check: `FAIL <check>: a pure check (a row of $pureCheckTable) must not assign $Steps at the top level`. The steps of such a file are not in the bijection. `Set-Variable` and an assignment in a function are allowed (`check-dpad-verdict.ps1`).

Rule of every check, live or pure: `FAIL <check>: line <n> uses the variable $ExcludedSteps; the map is the only owner of an exclusion (the field excluded, AD-22)`. The variable `ExcludedSteps` (any scope prefix, any case) and a Set-Variable or New-Variable of that name count. A comment and the text of a single-quoted string do not. A variable inside a double-quoted string counts, because it is a variable.

The lines of one check are in this order: the lines of the declaration of `$Steps` and `$desktopCases`, the old exclusion variable, Set-Variable, the second assignments, a live check without `$Steps` or a pure check with it, `-SelfTest`. The lines `<check>#<step>` without a call come after the bijection of the steps.

A `gap` item has an `owner` and a `reason` (ticket 3.3). The `MAP` line counts the gaps. A `gap` greater than 0 is not a problem. The field `excluded` (`DW-<n>`) is in the schema and in the test since ticket 3.3; since ticket 6.7 it, like `needsPerson`, is allowed only on a `live-only` or `gap` item of a check step.

The two readers of the `$Steps` declaration (ticket 6.7, DW-439): `Read-TopLevelList` of `tools/test-coverage-map.ps1` and `Read-StepsDeclaration` of `tools/check-dpad-verdict.ps1` have one rule, and both run on the rows of `tools/fixtures/steps-declarations.json` (the case `steps-table` of each script). The rule: the declaration is an assignment that is a statement of the begin, process or end block of the script (not of a function or a script block), with or without a scope prefix (`script`, `global`, `local`), a type and any case of the letters.
