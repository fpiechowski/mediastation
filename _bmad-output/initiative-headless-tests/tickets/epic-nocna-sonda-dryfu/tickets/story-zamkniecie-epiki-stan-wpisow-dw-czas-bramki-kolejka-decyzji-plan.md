---
title: 'Zamknięcie epiki: stan wpisów DW, czas bramki, kolejka decyzji użytkownika i zebranie odroczeń'
type: chore
ticket: '10'
created: '2026-12-23'
status: built
baseline_revision: '51385f4ff2486ca60612469d6b2baf0a2ca3efb5'
route: full
route_source: pinned
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** R4, R6, R11

**Problem:** Epika epic-nocna-sonda-dryfu ma scalone wpisy 7.1-7.9, ale jej wpisy DW mają nieaktualnych właścicieli (7.7, 7.8, 7.9, 7.10, które już nie zadziałają), dwa wpisy bez linii `status:` i jedną osieroconą parę `owner`/`status`; kroki, które czekają na użytkownika (pomiar, rejestracja zadania), nie stoją w jednym miejscu; czas bramki epiki nie jest porównany z bazą.

**Approach:** Tylko dokumenty (zmiana, bez kodu i bez `tools/`): tabela stanu DW w tym planie i zgodny z nią `deferred-work.md`, suma kroków ostatniej bramki z porównaniem, lista kroków użytkownika w Notes epiki, odczyty stanu (`live_run`, zadanie, `install.ps1`) z wynikami i zebranie odroczeń planów 1-9.

## Boundaries & Constraints

**Always:**
- R11, Done when 1: ticket nie wpisuje wyniku pomiaru ani okna godzin; Notes mówią, że Done when 1 (i 2) czeka na użytkownika.
- R4: żadnego zapisu `live_run`, żadnej rejestracji ani zmiany zadania planisty, nic na koncie Netflix, nie czytać profilu.
- Każda zmiana wpisu DW to linia `Update 2026-12-23 (auto), 7.10 (epic-nocna-sonda-dryfu), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): ...` na końcu wpisu; stara treść zostaje (poza usunięciem osieroconej pary, Task 1 f).
- Nowy wpis DW (gdyby powstał) ma nagłówek `### DW-NEW-7.10-<k>: <tytuł>`.

**Never:**
- Kod, `tools/`, testy, `_bmad/custom/fp-lead-core.toml`, `.nimbalyst/trackers/*`, `_bmad-output/backlog/`, plany wpisów 1-9 (tylko odczyt), `AGENTS.md`, architektura (AD-20, AD-23: zmiana to Winston przez Initiative Leada).
- Bramka (`tools/run-gates.ps1`) w tym tickecie: merge gate robi Epic Lead. Żaden `tools/check-*` żywy, żaden `-Register`, żaden `tracker_*`.
- Osobny „Refactor sweep” (Decision 2026-12-12 w Notes epiki).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R6-a | wpis DW epiki zamknięty | DW-469, DW-528, DW-547 `done` | wiersz tabeli „zamknięty”, plik bez zmian | — |
| R6-b | właściciel 7.10, a rozstrzyga żywy bieg | DW-529, 530, 544, 548, 553 | `Update`, `owner: backlog (ticket z pierwszego żywego biegu sondy)`, `status: open` | — |
| R6-c | właściciel scalony ticket, który wpisu nie ruszył | DW-532, 533 (7.7), 554 (7.8), 557 (7.9) | `Update` z dowodem (plan, linia) i nowy właściciel z tabeli | — |
| R6-d | wpis bez linii `status:` | DW-535, DW-556 | dopisana `status: open` | — |
| R6-e | osierocona para po DW-548 | `deferred-work.md` linie 5792-5793 (`owner: ticket 7.5 ...`, `status: open`) przed `### DW-539` | para usunięta; DW-548 zostaje ze swoim `owner`/`status` | sprawdzić `git diff`, że ubyły tylko te 2 linie (+ pusta) |
| R11-a | wynik pomiaru nie istnieje | `tools/drift-probe.config.json` `windowStart: ""`, `windowEnd: ""`, `allowLocked: false` | Notes: lista kroków użytkownika i zdanie, że Done when 1 czeka | żadna liczba pomiaru w Notes |
| R4-a | odczyty stanu | toml, Task Scheduler, `install.ps1` | `live_run = false`; zadania brak; `install.ps1` bez śladu | inny wynik: STOP, `blocked`, nic nie zmieniać |

</intent-contract>

## Code Map

- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- rejestr DW, końce linii **LF**. Wpisy: DW-468 :5026, DW-469 :5036, DW-490 :5237, DW-531 :5623, DW-532 :5633, DW-533 :5643, DW-534 :5653, DW-535 :5663 (brak `status:`, jest tylko `owner: backlog` :5670 i `Update` :5672), DW-528 :5695, DW-529 :5706, DW-530 :5717, DW-536 :5728, DW-544 :5739, DW-545 :5749, DW-546 :5760, DW-547 :5771, DW-548 :5782, osierocona para :5792-5793, DW-553 :5899, DW-554 :5910, DW-555 :5920, DW-556 :5930 (brak `status:`), DW-567 :5979, DW-557 :5989, DW-558 :5999, DW-559 :6009. Numery linii z HEAD `51385f4f`; po edycji się przesuną.
- `_bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md` -- `## Notes` (linie 44-60), końce linii **CRLF**. Linia 58 ma dwa znaki sterujące (BEL na miejscu `` `a `` w `` `after: [epic-kontrakt-strony-headless]` ``, FF na miejscu `` `f `` w `` `false` ``): ślad backticka PowerShell.
- `tools/drift-probe.config.json` -- tylko odczyt: `windowStart`/`windowEnd` puste, `nights` 7, `allowLocked` false, `devicesPath` `/accountaccess`, `devicesMarkers`.
- `tools/live-run.ps1:81-96`, `:117-119` -- tylko odczyt: opis `-Trigger probe`, `-Trigger measure`, marker `measure.done`, `-AllowLocked`.
- `tools/register-drift-probe-task.ps1:1-40` -- tylko odczyt: tryby (podgląd, `-Register` tylko osoba, `-Unregister`), `REFUSED no-window`.
- `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` -- tylko odczyt: AD-20 „Czas bramki” :1191 (baza ok. 1920 s, suma 1917 s z `7.8-merge`), AD-21 :1215, AD-23 :1372-1415 („Pomiar ekranów”: „wynik zapisuje okno godzin sondy w tym AD”).
- `%TEMP%\mediastation-briefs\7.9-merge-gate.log` -- ostatnia `GATE PASS` epiki: 24 linie `PASS`, `EXIT 0 secs 1928`, `MAP covered=33 live-only=254 gap=0`, brak linii mutexu.
- Plany wpisów 1-9 w `tickets/` -- tylko odczyt (zebranie odroczeń, tabela E niżej).

## Tasks & Acceptance

**Execution:**
- [x] `deferred-work.md` -- (a) dopisz linię `Update 2026-12-23 (auto), 7.10 ...` i zmień `owner:` dokładnie wg kolumny „Zmiana” tabeli A (Design Notes); (b) dopisz `status: open` po `owner: backlog` DW-535 (przed pustą linią i jego `Update`) i po ostatniej linii DW-556; (c) usuń osieroconą parę `owner: ticket 7.5 (epic-nocna-sonda-dryfu)` / `status: open` (i jedną z dwóch pustych linii) między DW-548 a `### DW-539` -- zgodność rejestru z tabelą (verify 1).
- [x] `epic-nocna-sonda-dryfu.md` -- na końcu `## Notes` dopisz blok z Design Notes „Blok Notes” (CRLF, jak reszta pliku); w linii 58 zamień BEL na `` `a `` + domknięcie (`` `after: [epic-kontrakt-strony-headless]` ``) i FF na `` `f `` (`` `false` ``) -- lista kroków użytkownika (verify 3), naprawa zapisu.
- [x] ten plan -- w `## Verification` wpisz komendy (d), (a), (b) jak uruchomione, kody wyjścia, wyniki i commit; w tabeli A uzupełnij kolumnę „Po zmianie (HEAD)” -- dowód (verify 1, 2, 4).

**Acceptance Criteria:**
- R6: WHEN dev skończy, the plan shall mieć tabelę A z każdym wpisem DW z listy (a) i z `rg 'owner:.*nocna'`, każdy z wynikiem (zamknięty / Update / bez ticketu + powód), a `deferred-work.md` na HEAD gałęzi shall mieć dla każdego wiersza ten sam `owner:` i `status:` co tabela.
- R6: WHEN Epic Lead uruchomi merge gate, the gate shall dać `GATE PASS` i `MAP ... gap=0` (bez wzrostu względem `7.9-merge`); plan shall mieć sumę kroków `7.9-merge` (1924,8 s) z poleceniem i porównaniem z `AGENTS.md` (1890 s), AD-20 (1917 s) i Notes epiki 6 (1839 s).
- R11: WHEN ktoś czyta Notes epiki, the Notes shall mieć jedną linię na każdy krok użytkownika (c) z poleceniem, plikiem i wykonawcą oraz zdanie, że Done when 1 i 2 czekają na użytkownika, i shall nie mieć żadnej liczby wyniku pomiaru ani okna godzin.
- R4: WHEN dev uruchomi trzy odczyty (d), the plan shall mieć każde polecenie, kod wyjścia i wynik: `live_run = false`, zadania `MediaStation-DriftProbe` brak, `tools/install.ps1` bez nazwy zadania.
- R4: the plan shall mieć każdą pozycję żywą jako `not-applicable`, powód `live checks off`.
- R6: the plan shall mieć tabelę E: każde odroczenie `medium`/`high` planów 1-9 ma swój wpis `### DW-<n>`.

## Implementation Notes

Dev 7.10, attempt 1, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), base `51385f4ff2486ca60612469d6b2baf0a2ca3efb5` (is ancestor of HEAD: exit 0). Docs only; no code, no `tools/`, no test, no gate.

- `deferred-work.md` (LF, 0 CR before and after): new `owner:` and one `Update 2026-12-23 (auto), 7.10 ...` line at the end of DW-529, 530, 532, 533, 536, 544, 545, 548, 553, 554, 557, 567; `status: open` added to DW-535 and DW-556 (each with a short Update line, an addition beyond table A: the rule of the plan says each change of an entry is an Update line); the orphaned `owner: ticket 7.5` / `status: open` pair after DW-548 removed (git diff: 2 lines and 1 blank line less there). DW-468, 469, 490, 528, 531, 534, 546, 547, 555, 558, 559: no change (as table A).
- DW-557 owner text: `user (po `-Register`, krok użytkownika 6 w Notes epiki), potem backlog` (the Update line says why).
- Epic file (CRLF, 60 CR / 60 LF before, 70 / 70 after): the BEL (0x07) and FF (0x0C) of line 58 repaired to `` `after: [epic-kontrakt-strony-headless]` `` and `` `false` ``; the 10 lines of the "Blok Notes" appended at the end of `## Notes` (copied by script from this plan, converted to CRLF). 0 control characters after.
- No new DW entry (table E): no `DW-NEW-7.10-<k>` exists. The `low` item of plan 7.9 (the measurement steps are only in `.SYNOPSIS` and DW-567, not in `AGENTS.md` / `live-run.md`) has no entry; it goes to the handoff as a `process:` line.
- Surprise: the rule of table A for the check `rg 'owner:.*nocna'` after the edit gives 3 lines: DW-469 (done), DW-528 (done), DW-547 (done). As planned.
- Count of own Edge flags in DW-490 (regex `--(remote-debugging-port|user-data-dir|no-first-run|disable-)`): `netflix-dump-screens.mjs` 4 lines, `netflix-probe-common.mjs` 2 lines (the plan stage counted 3 and 1 with another regex); the claim of DW-490 holds either way.

## Plan Change Log

## Review Triage Log

### 2026-12-23 — Review pass
- verdicts: 9 findings — high 0, medium 1, low 7, false 1, maybe-false 0
- findings:
  - `[low]` `[reject]` `## Auto Run Result` still shows the plan stage's `ready-for-dev` block and the dev record sits above it — the section is written at Finalize of this same step (the plan stage's block is replaced there); it names no defect in the diff, only the state of the plan before Finalize.
  - `[low]` `[patch]` Table A row 490 holds the plan stage's counts of own Edge flags (3 and 1), the dev's count is 4 and 2 — row 490 now names the regex and the dev's counts; the claim of the row did not change.
  - `[low]` `[patch]` Table A column "owner / status na HEAD" for DW-555 is shortened (`Epic Lead (DW-535)`) — the cell now holds the literal `owner:` text of the register.
  - `[low]` `[patch]` the new user-step list in the epic Notes overlaps the old Open questions (lines 44-46 and 55-57) and is not marked as the one that rules — one sentence added to the first line of the block: the list collects those questions in one place and rules when the words differ (epic file, CRLF kept, 70 CR / 70 LF).
  - `[medium]` `[patch]` step 2 of the list (`could-not-run locked`, "chyba że krok 7") leads a reader to expect that the config key `allowLocked` also fixes the measurement; `tools/live-run.ps1:95-96` and `:117-119` say that the key has no effect on `-Trigger measure` — step 2 now reads "chyba że krok 7 (sonda) albo `-AllowLocked` w kroku 4 (pomiar)".
  - `[low]` `[reject]` open DW entries (DW-546, 554, 555, 558, 559; 556 `albo Epic Lead`) are owned by `Epic Lead`, a role that ends with the epic — the brief names these decisions as the Epic Lead's, not the dev's; they go under Open in the handoff. A new owner is a decision, not a direct correction of this diff.
  - `[low]` `[reject]` old text in the bodies of DW-544 (`reason`, "wpis 7.10") and DW-567 (`reason`, "albo 7.10") still names 7.10 as a resolver (the reviewer named DW-549, which has no such text) — the rule of the ticket keeps the old text and the Update line of 7.10 at the end of each entry gives the owner that holds; rewriting the old text is more than a direct correction.
  - `[low]` `[patch]` the expected sum is `1924.8`, the shell prints `1924,8` — the Verification command line now says so.
  - `[false]` `[reject]` the Dev record cites `989348551c3a1b334c30a4ee67e3899610c77e04` as a commit that holds this plan, so it cannot carry its own hash — the record says the commit holds the document edits (`deferred-work.md`, the epic file); the plan is committed after it, and the first commit exists (`git rev-parse HEAD` after it printed that hash).
## Design Notes

**Decyzje (auto), 2026-12-23, plan 7.10:** (1) 7.10 to dokumenty przy `live_run = false`, więc nie rozstrzyga wpisów, które czekają na żywy bieg: właściciel „7.10 albo ticket z pierwszego żywego biegu” staje się `backlog (ticket z pierwszego żywego biegu sondy)`. (2) Wpis, którego scalony właściciel (7.7, 7.8, 7.9) nie ruszył, dostaje `Update` z dowodem i właściciela, który zostaje: `backlog` dla `low` w kodzie, `Epic Lead` tam, gdzie decyzja jest jego (DW-554), `user` dla kroku po `-Register` (DW-557). (3) Wpisy z właścicielem `Epic Lead` (DW-546, 555, 558, 559) i `... albo Epic Lead` (DW-556) zostają bez zmiany właściciela: to decyzje Epic Leada, idą pod Open handoffu. (4) Znaki sterujące w linii 58 Notes to błąd zapisu, nie treść: naprawa bez zmiany sensu.

**Tabela A: stan DW (HEAD `51385f4f`; `rg -n 'owner:.*nocna' _bmad-output --glob '**/deferred-work.md'` daje 14 linii: 5042, 5640, 5650, 5702, 5713, 5724, 5735, 5746, 5756, 5778, 5789, 5792, 5906, 5917).**

| DW | sev | owner / status na HEAD | Wynik | Zmiana w `deferred-work.md` | Po zmianie (HEAD) |
|----|-----|------------------------|-------|-----------------------------|-------------------|
| 468 | medium | checki z migracją DW-404 / open | Update (7.3: sondy zmigrowane, checki zostają) | brak | owner: checki z migracją DW-404 / status: open |
| 469 | medium | epic-nocna-sonda-dryfu / done 2026-12-22 | zamknięty (7.2) | brak | owner: epic-nocna-sonda-dryfu / status: done 2026-12-22 |
| 490 | low | backlog / open | bez ticketu: nadal prawda (`rg SERVICE_EDGE_FLAGS\|openServiceProfile` w 4 sondach: brak, exit 1; własne flagi (regex `--(remote-debugging-port|user-data-dir|no-first-run|disable-)`, dev 7.10): `netflix-dump-screens.mjs` 4 linie, `netflix-probe-common.mjs` 2 linie) | brak | owner: backlog / status: open |
| 528 | medium | ticket 7.5 / done 2026-12-22 | zamknięty (7.5) | brak | owner: ticket 7.5 (epic-nocna-sonda-dryfu) / status: done 2026-12-22 |
| 529 | medium | 7.10 albo pierwszy żywy bieg / open | bez ticketu: wymaga żywego zrzutu strony po wylogowaniu | Update; `owner: backlog (ticket z pierwszego żywego biegu sondy)` | owner: backlog (ticket z pierwszego żywego biegu sondy) / status: open / Update 7.10 |
| 530 | low | jw. / open | bez ticketu: wymaga prawdziwych zrzutów | jw. | owner: backlog (ticket z pierwszego żywego biegu sondy) / status: open / Update 7.10 |
| 531 | low | backlog / open | bez ticketu (flak .NET; 7.7-merge) | brak | owner: backlog / status: open |
| 532 | low | epic-nocna-sonda-dryfu (7.7) / open | bez ticketu: plan 7.7 go nie wymienia (0 trafień), routing tylko w planie 7.1 :284 | Update; `owner: backlog` | owner: backlog / status: open / Update 7.10 |
| 533 | low | epic-nocna-sonda-dryfu (7.7) / open | bez ticketu: plan 7.7 go nie wymienia, routing w planie 7.1 :285; bieg nocny jeden, w worktree biegu (AD-21) | Update; `owner: backlog` | owner: backlog / status: open / Update 7.10 |
| 534 | low | backlog / open | bez ticketu | brak | owner: backlog / status: open |
| 535 | low | backlog / (brak `status:`) | bez ticketu (backlog) | `status: open` dopisany | owner: backlog / status: open / Update 7.10 |
| 536 | low | backlog (Epic Lead nada właściciela przy scaleniu 7.5) / open | bez ticketu: 7.5 Update mówi „bez właściciela w 7.5” | Update; `owner: backlog` | owner: backlog / status: open / Update 7.10 |
| 544 | medium (unverified) | 7.10 albo pierwszy żywy bieg / open | bez ticketu: wymaga żywego `/ProfilesGate` i billboardu | Update; `owner: backlog (ticket z pierwszego żywego biegu sondy)` | owner: backlog (ticket z pierwszego żywego biegu sondy) / status: open / Update 7.10 |
| 545 | medium | ticket 7.7 albo backlog dla `tools/cdp.mjs` / open | Update 7.7 już mówi: naprawa `backlog` | Update; `owner: backlog (tools/cdp.mjs)` | owner: backlog (`tools/cdp.mjs`) / status: open / Update 7.10 |
| 546 | low | Epic Lead (decyzja o AD-23) / open | bez ticketu: decyzja Epic Leada (Open) | brak | owner: Epic Lead (decyzja o AD-23) / status: open |
| 547 | low | ticket 7.7 / done 2026-12-22 | zamknięty (7.7) | brak | owner: ticket 7.7 (epic-nocna-sonda-dryfu) / status: done 2026-12-22 |
| 548 | medium (unverified) | 7.10 albo pierwszy żywy bieg / open | bez ticketu: wymaga znaczników okna i tytułu z żywego zrzutu | Update; `owner: backlog (ticket z pierwszego żywego biegu sondy)` | owner: backlog (ticket z pierwszego żywego biegu sondy) / status: open / Update 7.10 |
| — | — | osierocona para :5792-5793 | błąd rejestru (resztka starego właściciela) | usunięta | brak: ubyły dokładnie 2 linie i 1 pusta (git diff) |
| 553 | medium (unverified) | 7.10 albo pierwszy żywy bieg / open | bez ticketu: wzorzec bez pomiaru na koncie | Update; `owner: backlog (ticket z pierwszego żywego biegu sondy)` | owner: backlog (ticket z pierwszego żywego biegu sondy) / status: open / Update 7.10 |
| 554 | medium | ticket 7.8 albo Epic Lead / open | bez ticketu: 7.8 oddał Epic Leadowi (plan 7.8 :46, :135), 7.9 poza zakresem (plan 7.9 :67) | Update; `owner: Epic Lead` | owner: Epic Lead / status: open / Update 7.10 |
| 555 | low | Epic Lead (decyzja o czasie bramki, DW-535) / open | bez ticketu: decyzja Epic Leada (Open) | brak | owner: Epic Lead (decyzja o czasie bramki, DW-535) / status: open |
| 556 | low | pierwszy żywy bieg albo Epic Lead / (brak `status:`) | bez ticketu | `status: open` dopisany | owner: ticket z pierwszego żywego biegu sondy albo Epic Lead / status: open / Update 7.10 |
| 557 | low | ticket 7.9 (krok użytkownika) albo Epic Lead / open | bez ticketu: plan 7.9 go nie wymienia; porównanie po `-Register` to krok 6 listy Notes | Update; `owner: user (po -Register, krok 6 w Notes epiki), potem backlog` | owner: user (po `-Register`, krok użytkownika 6 w Notes epiki), potem backlog / status: open / Update 7.10 |
| 558 | medium | Epic Lead albo pierwszy żywy bieg / open | bez ticketu: krok 8 listy Notes, decyzja Epic Leada (Open) | brak | owner: Epic Lead (zmiana akcji ponad treść ticketu 7.8) albo pierwszy żywy bieg sondy / status: open |
| 559 | low | Epic Lead albo pierwszy żywy bieg / open | bez ticketu: decyzja Epic Leada (Open) | brak | owner: Epic Lead albo pierwszy żywy bieg sondy / status: open |
| 567 | medium (unverified) | user (pierwszy pomiar), potem 7.10 albo ticket naprawczy / open | bez ticketu: wymaga pomiaru (krok 4 listy Notes) | Update; `owner: user (pierwszy pomiar), potem ticket naprawczy (backlog)` | owner: user (pierwszy pomiar), potem ticket naprawczy (backlog) / status: open / Update 7.10 |

Tekst linii `Update` (jeden wzór, z powodem z kolumny „Wynik”): `Update 2026-12-23 (auto), 7.10 (epic-nocna-sonda-dryfu), ran on ALDER (B760 Pro RS/D4, Windows 11 Home): zamknięcie epiki. <powód>. Właściciel: <nowy>. Status bez zmiany.`

**Tabela E: odroczenia planów 1-9.** Każde odroczenie `medium`/`high` ma wpis DW: 7.4 → DW-528, DW-529; 7.5 → DW-544, DW-545, DW-548; 7.7 → DW-553, DW-554; 7.8 → DW-558 (lista `deferred: [DW-557, DW-558, DW-559]` bez pól, ważność z rejestru); 7.9 → DW-567. `low` z wpisem: DW-531..535 (7.1), DW-536 (7.3, w treści planu, frontmatter `[]`), DW-530 (7.4), DW-546, 547 (7.5), DW-555, 556 (7.7), DW-557, 559 (7.8). Plany 7.2, 7.6: `deferred: []`. Jedno `low` bez DW: plan 7.9 (kroki pomiaru tylko w `.SYNOPSIS` i DW-567, nie w `AGENTS.md`/`live-run.md`; plan 7.9 oddał to Process Leadowi) -- `low` nie wymaga wpisu; blok Notes niżej je spisuje. Brak nowego wpisu DW.

**Czas bramki (b).** Polecenie: `$m = Select-String -Path "$env:TEMP\mediastation-briefs\7.9-merge-gate.log" -Pattern '^PASS .* ([0-9.]+) s$'; ($m | % { [double]$_.Matches[0].Groups[1].Value } | Measure-Object -Sum).Sum` → 24 kroki, **1924,8 s** (`selftests` 1089,8 s, `dotnet-test` 142,9 s); wall `EXIT 0 secs 1928`; brak czekania na mutex. Porównanie: `AGENTS.md` 1890 s → +34,8 s; AD-20 (baza z `7.8-merge`, suma 1917 s) → +7,8 s; ostatnia wartość w Notes epiki 6 (6.21, 1839 s sumy) → +85,8 s. Każdy przyrost < 120 s, więc bez osobnej decyzji Epic Leada. Wcześniej w epice: `7.1-merge` 3388 s wall (z mutexem), `7.8-merge` 1920 s wall.

**Blok Notes (dopisać na końcu `## Notes`, CRLF):**

```
- Decision (2026-12-23 (auto), 7.10, zamknięcie; maszyna ALDER; master `51385f4f`): stan DW epiki w tabeli planu 7.10. Wpisy, które czekają na żywy bieg (DW-529, 530, 544, 548, 553), mają właściciela `backlog (ticket z pierwszego żywego biegu sondy)`; DW-532, 533, 536, 545 `backlog`; DW-554 `Epic Lead`; DW-557 `user`, potem `backlog`; DW-567 `user`, potem ticket naprawczy. Decyzje Epic Leada: DW-546, 554, 555, 556, 558, 559. Odroczenia planów 1-9 mają swoje wpisy; brak nowego wpisu.
- Stan Done when (2026-12-23 (auto), 7.10): 3 i 4 dowiedzione w buildzie na fixture'ach i fałszywych faktach (7.1, 7.5-7.7). 1 (pomiar) i 2 (kilka nocy bez nadzoru) czekają na kroki użytkownika niżej. Pomiaru nie było: ta epika nie ma wyniku pomiaru ani okna godzin; `tools/drift-probe.config.json` ma `windowStart` i `windowEnd` puste i `allowLocked` false.
- Krok użytkownika 1: `live_run = true` w `_bmad/custom/fp-lead-core.toml` głównego checkoutu (tylko użytkownik; dziś `false`, skrypt odmawia `REFUSED live-run-off`, exit 2).
- Krok użytkownika 2: noc na ALDER: sen, wygaszacz i blokada tak, by w oknie sondy maszyna nie spała i sesja była zalogowana (zadanie: `LogonType Interactive`, `WakeToRun` i `StartWhenAvailable` nie); blokada albo wygaszacz dają `could-not-run locked`, chyba że krok 7.
- Krok użytkownika 3: zalogowany profil serwisu Netflix MediaStation na ALDER (katalog `profiles\netflix`); bez niego `could-not-run no-profile`. Agent nie czyta profilu.
- Krok użytkownika 4: pomiar ekranów, raz, po krokach 1-3: w głównym checkoucie `powershell -NoProfile -File tools/live-run.ps1 -Trigger measure` (z `-AllowLocked`, tylko osoba, by zmierzyć przy zablokowanym ekranie). Marker `%LOCALAPPDATA%\MediaStation\live-runs\measure.done` blokuje drugi bieg; powtórzenie: użytkownik usuwa marker (np. po poprawce `devicesPath`/`devicesMarkers` z pliku `devices.html` albo `unexpected-devices.html` w `raw\`, DW-567).
- Krok użytkownika 5: z linii `evidence` pomiaru (`devices`, `activeDevices`, `occupiesScreen`, `billboardVideo`, `capturedWhileLocked`, `allowLockedAdvice`) użytkownik wybiera okno godzin; Winston przez Initiative Leada wpisuje `windowStart` i `windowEnd` (`HH:mm`, czas lokalny, różne) do `tools/drift-probe.config.json` i wynik z oknem do AD-23 („Pomiar ekranów”).
- Krok użytkownika 6: po krokach 2 i 5 rejestracja zadania `MediaStation-DriftProbe`: w głównym checkoucie `powershell -NoProfile -File tools/register-drift-probe-task.ps1` (podgląd, `NOT-REGISTERED`), potem to samo z `-Register` (tylko użytkownik; agent nigdy; bez okna `REFUSED no-window`). Potem porównanie `Export-ScheduledTask -TaskPath '\' -TaskName MediaStation-DriftProbe` z wydrukiem (DW-557).
- Krok użytkownika 7: decyzja o `allowLocked` w `tools/drift-probe.config.json` (dziś `false`): `true` tylko, gdy pomiar da `allowLockedAdvice set-true` (zrzut działa przy zablokowanej sesji i wyłączonym monitorze; AD-21, AD-23). Działa tylko dla `-Trigger probe`.
- Krok użytkownika 8: po pierwszym biegu zadania użytkownik mówi, czy okno konsoli `powershell.exe` widać na pulpicie (na UM760 na TV) i czy zmienia wynik (DW-558); zmiana akcji zadania to decyzja Epic Leada i ticket.
```

## Verification

**Commands (tylko odczyt; dev zapisuje każdą z kodem wyjścia, wynikiem i commitem):**
- `Select-String -Path _bmad/custom/fp-lead-core.toml -Pattern 'live_run'` -- expected: jedna linia `28: live_run = false` (plan na HEAD `51385f4f`: tak).
- `@(Get-ScheduledTask -TaskName 'MediaStation-DriftProbe' -ErrorAction SilentlyContinue).Count` i `schtasks /Query /TN MediaStation-DriftProbe` -- expected: `0`; `ERROR: The system cannot find the file specified.`, exit 1 (plan: tak).
- `rg -n 'DriftProbe|drift-probe' tools/install.ps1` -- expected: brak wyjścia, exit 1 (plan: tak).
- `rg -n 'owner:.*nocna' _bmad-output --glob '**/deferred-work.md'` przed i po edycji -- expected przed: 14 linii (Tabela A); po: dokładnie 3 linie, wpisy zamknięte DW-469, DW-528, DW-547 (pozostałe 11: właściciel zmieniony albo para usunięta).
- `rg -n '^owner:.*7\.10' _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected po: brak wyjścia, exit 1.
- Polecenie sumy kroków z Design Notes „Czas bramki” -- expected: `1924.8` (the shell prints the Polish decimal comma: `1924,8`).
- `git diff --stat` i `git diff -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: tylko dopisane `Update`, zmienione `owner:`, 2 linie `status: open`, usunięta para; brak `\r` w pliku LF. Dla pliku epiki: CRLF zachowane (`git diff` bez zmian końców linii w innych wierszach), 0 znaków sterujących (`[regex]::Matches($t,'[\x00-\x08\x0B\x0C\x0E-\x1F]').Count` = 0).
- Bez testów: ticket nie zmienia kodu; bramkę robi Epic Lead (verify 2).

**Live (not-applicable: live checks off):**
- Pomiar ekranów `tools/live-run.ps1 -Trigger measure` -- `not-applicable`, live checks off.
- Sonda `-Trigger probe` na koncie i kilka nocy bez nadzoru (Done when 2) -- `not-applicable`, live checks off.
- `tools/register-drift-probe-task.ps1 -Register` -- `not-applicable`, live checks off (krok użytkownika).
- Testy `Category=Desktop` -- `not-applicable`, live checks off.

### Dev record, attempt 1 (ran on ALDER, B760 Pro RS/D4, Windows 11 Home; read-only commands ran on the tree of base `51385f4f` + the document edits, committed as `989348551c3a1b334c30a4ee67e3899610c77e04`)

Base check: `git merge-base --is-ancestor 51385f4ff2486ca60612469d6b2baf0a2ca3efb5 HEAD` -> exit 0.

(d) read-only state checks (`live_run`, task, installer):

| Command | Exit | Result |
|---------|------|--------|
| `Select-String -Path _bmad/custom/fp-lead-core.toml -Pattern 'live_run'` | 0 | `_bmad\custom\fp-lead-core.toml:28:live_run = false` (one line) |
| `@(Get-ScheduledTask -TaskName 'MediaStation-DriftProbe' -ErrorAction SilentlyContinue).Count` | 0 | `0` |
| `schtasks /Query /TN MediaStation-DriftProbe` | 1 | `ERROR: The system cannot find the file specified.` (task not registered) |
| `rg -n 'DriftProbe\|drift-probe' tools/install.ps1` | 1 | no output (no trace of the task) |

(a) DW state:

| Command | Exit | Result |
|---------|------|--------|
| `rg -n 'owner:.*nocna' _bmad-output --glob '**/deferred-work.md'` before the edit | 0 | 14 lines (5042, 5640, 5650, 5702, 5713, 5724, 5735, 5746, 5756, 5778, 5789, 5792, 5906, 5917) as table A |
| the same after the edit | 0 | 3 lines: 5042 DW-469 (`done`), 5706 DW-528 (`done`), 5787 DW-547 (`done`) |
| `rg -n '^owner:.*7\.10' _bmad-output/initiative-mediastation-mvp/deferred-work.md` after the edit | 1 | no output |
| `git diff --numstat 51385f4f HEAD -- deferred-work.md epic-nocna-sonda-dryfu.md` | 0 | `deferred-work.md` 28 added, 15 removed; epic file 11 added, 1 removed |
| count of `\r` in `git diff 51385f4f HEAD -- deferred-work.md` | 0 | 0 (the file stays LF) |
| `rg 'SERVICE_EDGE_FLAGS\|openServiceProfile'` on `netflix-dump-screens.mjs`, `netflix-watch-bar-probe.mjs`, `netflix-watch-panel-probe.mjs`, `netflix-probe-common.mjs` (DW-490) | 1 | no output; the entry is still true |

End-of-line check of the edited files (counts of CR and LF bytes): `deferred-work.md` CR=0 LF=6040 (LF, as before: CR=0 LF=6027); epic file CR=70 LF=70 (CRLF, as before: 60 / 60); control characters `[\x00-\x08\x0B\x0C\x0E-\x1F]` in the epic file: 0 (before: 2). This plan: LF, as before (CR=0).

(b) Gate time (no gate run in this stage; the Epic Lead runs the merge gate):

- Command: `$m = Select-String -Path "$env:TEMP\mediastation-briefs\7.9-merge-gate.log" -Pattern '^PASS .* ([0-9.]+) s$'; ($m | % { [double]$_.Matches[0].Groups[1].Value } | Measure-Object -Sum).Sum` -> exit 0, 24 `PASS` lines, sum **1924,8 s** (printed with the Polish decimal comma; `selftests` 1089,8 s, `dotnet-test` 142,9 s, `coverage-map` 5,9 s). The log ends `MAP covered=33 live-only=254 gap=0`, `GATE PASS`, `EXIT 0 secs 1928`; it has no mutex wait line.
- Comparison: `AGENTS.md` ("tools/run-gates.ps1 takes about 1890 s of steps") +34,8 s; AD-20 (`architecture-mediastation.md` :1191, sum 1917 s from `7.8-merge`) +7,8 s; the last value in the Notes of epic 6 (`epic-zywy-bieg-raz-na-epike.md` :81, 6.21, 1839 s of steps) +85,8 s. Each rise is below 2 min, so no separate decision of the Epic Lead is needed. Earlier gates of this epic: `7.1-merge` 3388 s wall (with mutex wait), `7.8-merge` 1920 s wall.
- The `GATE PASS` and `MAP ... gap=0` of the merge of this ticket are the Epic Lead's (verify 2).

(e) Table E (the sweep of the deferrals of entries 1-9): checked against the register: DW-528, 529, 544, 545, 548, 553, 554, 558, 567 (`medium`/`high`) and the `low` ones (DW-530, 531-536, 546, 547, 555, 556, 557, 559) all have a `### DW-<n>` entry. No new entry (`DW-NEW-7.10-<k>`) was needed.

No test run, no build, no gate in this stage: the diff has only Markdown files (`deferred-work.md`, the epic file, this plan).

Live (not-applicable: live checks off): the four items above stay `not-applicable`, reason `live checks off`; none ran.
## Auto Run Result

Status: built

Dev stage (bmad-build-auto, route full, review quick), attempt 1, ran on ALDER (B760 Pro RS/D4, Windows 11 Home), base `51385f4ff2486ca60612469d6b2baf0a2ca3efb5`. Documents only: no code, no `tools/`, no test, no gate (the Epic Lead runs the merge gate).

- Summary of the change: the DW register agrees with table A (12 entries got a new `owner:` and an `Update 2026-12-23 (auto), 7.10` line; DW-535 and DW-556 got `status: open`; the orphaned owner/status pair after DW-548 is gone); the epic Notes hold the 8 user steps (live_run, night settings, Netflix profile on ALDER, the measurement run, the window to config and AD-23, the task registration, `allowLocked`, DW-558) and say that Done when 1 and 2 wait for the user, with no measurement result and no window hours; the BEL and FF characters of Notes line 58 are repaired; the state checks (d), the gate sum (b: 1924,8 s, +34,8 s over `AGENTS.md`, +7,8 s over AD-20, +85,8 s over epic 6) and table E (no new DW entry) are in this plan.
- Files changed: `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (LF), `_bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md` (CRLF), this plan (LF). No other file.
- Commits: `989348551c3a1b334c30a4ee67e3899610c77e04` (document edits), `9e1abb34` (plan record, triage log, two Notes patches); the final commit of this plan follows (see the handoff).
- Review (quick, 1 subagent): 9 findings — high 0, medium 1, low 7, false 1. Patches applied: 5 (Table A row 490, Table A row 555 cell, one sentence in the Notes block that makes the list rule, step 2 of the Notes list names `-AllowLocked` for the measurement (medium), the `1924,8` wording). Items deferred: 0 (`deferred: []`; no new DW entry). Rejected: 4 — Auto Run Result stale before Finalize (written now); `Epic Lead` as owner of DW-546, 554, 555, 556, 558, 559 (the Epic Lead's decision, in the handoff Open); old text of DW-544 and DW-567 that names 7.10 (the ticket rule keeps old text, the Update gives the owner); the claim that the Dev record cannot cite a commit (the commit holds the document edits, not the plan).
- Follow-up review recommendation: `false` (no `high` patched; one `medium` patched; patched counts: medium 1, low 4).
- Verification performed: the commands of (d), (a), (b) and the end-of-line checks are in `## Verification`, "Dev record, attempt 1". After the review patches: epic file CR=70 LF=70, 0 control characters; `rg 'owner:.*nocna'` 3 lines; `rg '^owner:.*7\.10'` exit 1. Live items: `not-applicable`, reason `live checks off`.
- Residual risks: (1) DW-546, 554, 555, 556, 558, 559 keep `Epic Lead` in the owner line: the Epic Lead decides them or gives them an owner at the merge. (2) The gate time and `MAP ... gap` of the merge of this ticket come from the Epic Lead's gate (verify 2). (3) Process line: `process: AGENTS.md gate time is 1890 s of steps but AD-20 says 1917 s; the measurement steps are not in AGENTS.md or live-run.md (plan 7.9 low item)`.