# Schema of `tools/coverage-map.json`

The coverage map says, for each step of a live check and each desktop test, what covers it. It is defined by AD-22 in `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`. The map test is `tools/test-coverage-map.ps1` (ticket 3.3); it is the last step of the gate, `coverage-map`, and it checks this schema. A rule here that the test does not check yet is marked "not checked yet".

The file is JSON, ASCII only, with no BOM (the map test checks it: `FAIL map: the file has a BOM`, `FAIL map: the file is not ASCII ...`; DW-425, ticket 3.5). Windows PowerShell 5.1 (`ConvertFrom-Json`), PowerShell 7 and Node (`JSON.parse`) all read it.

## File

```json
{ "schemaVersion": 1, "items": [ ... ] }
```

| Field | Type | Rule |
|---|---|---|
| `schemaVersion` | number | Required. It is `1`. A change of this schema raises it. |
| `items` | array | Required. One object for each item, in any order. |

## Item

An item has no field other than the ones below.

| Field | Type | Required | Rule |
|---|---|---|---|
| `id` | string | always | Unique. It never changes, and a removed `id` is never used again (not checked yet: the map test sees only the current file, not its history). Forms: `<check>#<step>` (for example `check-release-package#2`), `desktop:<full class name>`, `desktop:check-checks-module#<case>` (for `desktop:` the map test checks only `desktop:` and a text without white space; the two forms: not checked yet, tickets 3.20 and 3.21). The id comparisons are case-sensitive. `<check>` is the file name of the check without `.ps1`. `<step>` is an element of the `$Steps` of that check, the same text as in its `STEP <id> ...` line. The map test checks that each step of a `$Steps` has one item and each item `<check>#<step>` has a step (a bijection); for `desktop:` items it checks only this schema (the bijection with their source: not checked yet, tickets 3.20 and 3.21). |
| `status` | string | always | `covered`, `live-only` or `gap`. |
| `tests` | array of string | `covered` only | At least one name. It is absent for `live-only` and `gap`. Each name is `<runner>:<id>` (see "Tests"). |
| `reason` | string | `live-only` and `gap` | Why a test does not cover the item. Optional for `covered`. |
| `owner` | string | `gap` only | The epic (`epic-<slug>`) or the ticket ref that closes the gap. The form is `epic-<slug>`, `<n>.<m>` (a ticket of an epic) or `backlog-<n>`. |
| `excluded` | string | no | A `DW-<n>` entry. It marks a step that is a known red step. The live run script scores that step `excluded`, not FAIL. The check itself still prints `PASS` or `FAIL` in its STEP line: `excluded` is not a result of the STEP line. |
| `needsPerson` | boolean | no | Only `true`. The step waits for a person, so the item belongs to the acceptance (L8). |
| `run` | string | `live-only` and `gap` | The live check as a person starts it: the file from the root of the repository and its parameters, without a step. For an item `<check>#<step>` it starts with `tools/<check>.ps1`, followed by the end of the text or a space. |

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
| `vitest-edge.jsonl` | the step `npm-test-edge` (L3; a later epic adds it, so the file does not exist before) | the same form as `vitest.jsonl` with `"runner":"vitest-edge"`. |
| `node.jsonl` | the step `selftests`, from the JUnit report of `node --test` (`<LogDir>\selftests\node-test.junit.xml`; ticket 3.6) | `{"runner":"node","test":"<file from the repository root>#<names of the `<testsuite>` and `<testcase>` elements above it and its own name, joined with ' > '>","result":"PASS\|FAIL\|SKIP","rows":<n>}`: one record for each `<testcase>`; a child `<skipped>` (`skip` or `todo`) is `SKIP`, a child `<failure>` or `<error>` is `FAIL`, else `PASS`. Same rule for a name that is reported twice. |
| `cases.jsonl` | the step `selftests` (the file is made there, also empty), and each step of a pure check (it appends) | `{"runner":"selftest\|check","check":"<check>","edition":"5.1\|7","case":"<case>","result":"PASS\|FAIL\|SKIP"[,"reason":"<reason>"]}`: one record for each line `CASE ...` of the output of a self-test (`selftest`) or of a pure check (`check`) in each edition; `reason` only for `SKIP`. |

A line that starts with `CASE ` but is not a line of `Write-CaseResult`, and a case that one output prints twice, are a `FAIL` of the step that read it. A result of a TRX file that has no `TestMethod` is a `FAIL` of `dotnet-test` and no `dotnet.jsonl` is written. A report that is not there (Vitest JSON or `node --test` JUnit), a report without a test, a Vitest test file without a test (a load error) and a test file outside `web/` are a `FAIL` of the step that reads the report (`npm-test`, `selftests`).

Skips (ticket 3.6, AD-20, "Skips of every runner"): the gate counts the skips of every runner. A `SKIP` record in `vitest.jsonl` or `node.jsonl` (`skipped`, `pending` or `todo`), and any line `CASE SKIP` of a self-test, are a `FAIL` of the step that read them. A line `CASE SKIP <case>: <reason>` of a pure check is a `FAIL` of its step, except in `check-checks-module` with the reason `-NoDesktop` or `deferred DW-409`; there the number of such lines must be the number `n` of the line `NODESKTOP excluded=<n>` (for `-NoDesktop`) or of the line `DEFERRED excluded=<n>` (for `deferred DW-409`; no line means 0). The report of the gate has one line `RUNNER <runner> passed=<n> failed=<n> skipped=<n>` for each runner, counted from these files.

Rule of the map test, for each name `<runner>:<id>` of a covered item (all comparisons are ordinal):

- `dotnet:<id>`, `vitest:<id>`, `vitest-edge:<id>` and `node:<id>` pass when the file of the runner has at least one record with `test` = `<id>` and every such record is `PASS`. A record whose `runner` is not the runner of its file is `FAIL inventory: <file> line <n> ...`.
- `selftest:<check>#<case>` and `check:<check>#<case>` (split at the first `#`) pass when the records of `cases.jsonl` with that `runner`, `check` and `case` are `PASS` in `5.1` and in `7` and none has another result.
- A name that is not in the inventory is `FAIL <id>: ... is not in the inventory`; one that did not pass is `... did not pass in the inventory`.
- A runner without an inventory file is `FAIL <id>: no inventory for runner <runner>`: `vitest-edge` has no file until its step exists, and a run without `-InventoryDir` has none for any runner.
- A line of an inventory file that is not a record is `FAIL inventory: <file> line <n> ...`.

## The STEP line

A live check declares its steps in one literal, `$Steps = @(...)`, a statement of the top level of the script with constant strings only, no double and one assignment (a local variable `$steps` inside a function is not a declaration). The file name of a check is `check-<lower-case letters, digits and ->.ps1`, so that its items can have an id. It prints one line for each step:

```
STEP <id> PASS|FAIL|NOT-APPLICABLE|COULD-NOT-RUN [<reason>]
```

`Write-StepResult` in `tools/MediaStation.Checks.psm1` prints it (the map test does not check yet that a check calls it for each step, and it does not check yet a check that has no `$Steps`: ticket 3.22), and `Get-StepLineProblems` counts the lines of an output against `$Steps`. A reason is allowed only with `NOT-APPLICABLE` and `COULD-NOT-RUN`. It is `no-hardware:<kind>`, `limit`, `no-session`, `no-profile`, `lock`, `busy`, `locked`, `user-returned` or `needs-person`.
