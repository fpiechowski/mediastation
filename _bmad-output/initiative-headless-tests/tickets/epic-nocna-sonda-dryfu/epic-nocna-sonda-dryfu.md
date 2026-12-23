---
type: epic
tracker_id: "MED-23"
remote: "nimbalyst://MED-23"
tracker_status: backlog
title: "Nocna sonda dryfu UI Netflixa"
parent: initiative-headless-tests
covers: [R6, R4, R11]
after: []
assignee: ""
refined: true
risk: high
---

# Nocna sonda dryfu UI Netflixa

## Description

AD-23: zadanie `MediaStation-DriftProbe` biegnie raz na noc na maszynie agenta (dziś głównie ALDER), przez skrypt żywego biegu. Edge z oknem, `--kiosk`, `--mute-audio`, tryb `account-read` klienta CDP: tylko odczyt stron przeglądania, bez `/watch`, bez nowego logowania. Ocena offline: oczyszczenie zrzutu, L3 na świeżym zrzucie, sygnał `KEPT_UIA`. Wynik: `pass`, `drift`, `could-not-run` lub `error`; noc bez raportu to `missed`. Ekran `limit` lub „konto w użyciu” daje `could-not-run`, nie FAIL. Jednorazowy pomiar ekranów (R11, decyzja (b)) biegnie wcześniej tym samym skryptem i wyznacza okno godzinowe sondy; wynik zapisuje się w Notes.

## Outcome

Domownicy nie trafiają na zepsuty driver, bo zmiana UI Netflixa pokazuje się w raporcie następnego ranka; sygnałem jest R6 inicjatywy.

## Done when

1. Pomiar ekranów (jeden, bez odtwarzania) biegnie po sprawdzeniu bezczynności, a wynik wyznacza okno godzinowe sondy (R11).
2. Sonda biegnie bez nadzoru kilka nocy z rzędu, nie startuje przy użytkowniku (`Get-IdleVerdict`), trzyma `foreground.lock` i nie commituje (R4).
3. Ekran `limit` i „konto w użyciu” kończą się `could-not-run`; noc bez raportu to `missed`.
4. Celowo zepsuty driver albo fixture daje `drift` i czerwony raport następnego ranka (R6).

## Boundaries

Zadanie planisty, skrypt sondy, ocena offline, raport i powiadomienie; pomiar ekranów. Nie: żywy bieg epiki (epic-zywy-bieg-raz-na-epike), drivery HBO Max i Disney+ (osobna inicjatywa), runner GitHub (ADR-B: sonda nigdy na runnerze).

## References

- parent — `_bmad-output/initiative-headless-tests/initiative-headless-tests.md`, R4, R6, R11, C1, C2, Notes (a), (b)
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`, AD-18, AD-19, AD-21, AD-23
- research — `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md`, sekcja 3, 5.2 (epic-nocna-sonda-dryfu)

## Notes

- Open question (użytkownik): ustawienia nocy na ALDER (sen, wygaszacz, blokada). Rozstrzygnąć przed pierwszym biegiem bez nadzoru.
- Open question (użytkownik, właściciel: planowanie): zalogowany profil Netflixa na ALDER; bez niego pomiar i sonda nie ruszą. Przed pierwszym żywym biegiem.
- Open question (użytkownik): włączenie `live_run`; sonda i pomiar biegną przez skrypt żywego biegu (epic-zywy-bieg-raz-na-epike).
- Decision (2026-12-02 (auto), Sofia): tracer to pomiar ekranów: jest jednorazowy, tylko do odczytu i daje okno godzinowe, którego sonda potrzebuje.
- Decision (2026-12-12 (auto), Sofia, cięcie; maszyna ALDER; master `0384cdfd`): 10 wpisów w `tickets/tickets.toml`, `refined: true`. Kolejność: ocena offline (7.1, tracer), lista dozwolonych poleceń `account-read` (7.2, DW-469), reguła celu strony w sondach (7.3, DW-468), plan ekranów i klasyfikacja strony (7.4), przechwytywanie (7.5), podsumowanie nocy i powiadomienie (7.6), pozycja skryptu biegu (7.7), skrypt zadania planisty (7.8), pomiar ekranów (7.9), zamknięcie (7.10). Wpisy 7.1-7.6 nie zależą od epiki 6; 7.7-7.10 zależą. Osobny „Refactor sweep” odrzucony: 7.10 zbiera odroczenia, jak w epikach 5 i 6.
- Decision (2026-12-12 (auto), Sofia, tracer): zmienia decyzję z 2026-12-02. Tracer to ocena offline (7.1: zrzut → sanitizer → L3 na świeżym zrzucie → `KEPT_UIA` → `pass`/`drift`/`error`), nie pomiar ekranów. Powód: pomiar potrzebuje `live_run`, profilu Netflixa na ALDER i skryptu biegu z epiki 6, a to decyzje użytkownika i niezbudowana epika; ocena offline daje sygnał R6 na fixture'ach, bez konta. Pomiar (7.9) zostaje wpisem po skrypcie biegu i jest krokiem użytkownika po zbudowaniu.
- Decision (2026-12-12 (auto), Sofia, bramka epiki 6): epika nie czeka na całą epikę 6. Z pliku epiki zdjęto `after: epic-zywy-bieg-raz-na-epike` (bramka całej epiki); wpisy 7.7, 7.8, 7.9 i 7.10 czekają na wpisy epiki 6, których potrzebują: 6.6 (plan wywołań i ocena pozycji z linii `STEP`), 6.8 (`run.jsonl`, `report.json`, `LIVE-RUN`, kody wyjścia 0/1/2), 6.10 (`Get-IdleVerdict`, config maszyny), 6.11 (bezczynność między pozycjami, `user-returned`), 6.12 (`foreground.lock`, `MS_FOREGROUND_LOCK_OWNER`), 6.13 (odmowa `not-under-runner`, `-Manual`), 6.17 (start skryptu, odmowa przy `live_run = false`, worktree biegu, pętla pozycji, `-Trigger`, `-Scope`). Sprawdzone 2026-12-12: `tools/live-run.ps1` i `Get-IdleVerdict` nie istnieją; tickety epiki 6 to 6.1-6.21 z `tickets.toml` tej epiki. Wpisy 7.1-7.6 są wolne od tej bramki, więc zbudowanie ich nie czeka na epikę 6 (to jej styl: epika 6 też kładzie zależności na wpisy).
- Decision (2026-12-12 (auto), Sofia, przechwytywanie bez `Input.*`): `account-read` nie wysyła `Input.*` i (po 7.2) nie wysyła `Runtime.evaluate`. Sonda dochodzi do ekranów adresem (`/browse`, `/browse?jbv=<id>`, `/title/<id>`, `/search` z parametrem, brama profili) i czyta stronę przez `DOM.getOuterHTML`. Ekran, do którego nie da się dojść samym adresem, wypada z planu sondy (7.4 zapisuje, który i dlaczego). To zmniejsza listę ekranów AD-23 („listę ustala epika sondy”), a nie zmienia AD.
- Decision (2026-12-12 (auto), Sofia, wyniki sondy w raporcie): AD-22 ma `result` ∈ {`pass`, `fail`, `not-applicable`, `could-not-run`, `excluded`}, a AD-23 mówi `pass`, `drift`, `could-not-run`, `error`. 7.7 mapuje `drift` i `error` na `fail` z powodem `drift` albo `error` i zapisuje słowo AD-23 w `evidence`; werdykt raportu to `red`. Powód „drugi bieg w jednej nocy” nie ma miejsca na liście powodów; 7.7 używa `busy` i zapisuje wybór. Zob. Open dla Winstona w handoffie.
- Decision (2026-12-12 (auto), Sofia, powiadomienie): kanał lokalny to plik `last-alert.txt` obok `summary.json` i toast Windows z PowerShell bez nowej biblioteki; nic nie idzie do usługi zewnętrznej (7.6; AD-23).
- Decision (2026-12-12 (auto), Sofia, czytelnik raportu): Program Lead i Backlog Lead czytają raporty sondy i zlecają Sofii ticket backlogu przy `drift` i `error`. To zmiana skilli `fp-*`, nie wpis tej epiki; idzie jako `process:` w handoffie (Process Lead).
- Open question (użytkownik, przed 7.9): włączenie `live_run`, ustawienia nocy na ALDER (sen, wygaszacz, blokada), zalogowany profil Netflixa na ALDER. Bez nich pomiar i sonda nie ruszają (skrypt biegu odmawia: `live-run-off`, `no-profile`). Wynik pomiaru i okno godzin zapisuje użytkownik po pierwszym biegu (7.9); Winston wpisuje je do AD-23 przez Initiative Leada.
- Open question (użytkownik, po 7.8): rejestracja zadania `MediaStation-DriftProbe` na ALDER (`tools/register-drift-probe-task.ps1 -Register`) po oknie z pomiaru i decyzji o nocy. Agent nie rejestruje zadania.
- Open question (użytkownik, po pomiarze): `allowLocked = true` w `tools/drift-probe.config.json`, jeśli pomiar pokaże, że zrzut działa przy zablokowanej sesji i wyłączonym monitorze (AD-23, AD-21).
- Decision (2026-12-22 (auto), Epic Lead, GO od Program Leada): bramka epiki fter: [epic-kontrakt-strony-headless] zdjęta. Epika 4 jest zbudowana i scalona (phase 4), czeka tylko na odbiór użytkownika; ten odbiór nie zmienia kodu, z którego korzysta ta epika (cdp.mjs, harness L3, screens.json). Precedens: epika 6 (2026-12-12). Epika 6 jest zbudowana (24/24, master c538a80e). live_run zostaje alse: tickety 7.7 i 7.8 budują się na fałszywych dzieciach i fałszywych faktach; 7.9 buduje tylko logikę, sam pomiar i rejestracja zadania to kroki użytkownika.
- Decision (2026-12-23 (auto), Epic Lead, scalenie 7.7 po czerwonej bramce na flaku): bramka `7.7-merge` (log `%TEMP%\mediastation-briefs\7.7-merge-gate.log`, ostatnia linia `GATE FAIL`, `EXIT 1 secs 1880`) padła tylko na `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit_and_moves_the_clock_by_exactly_the_limit` (DW-531, limit zegara ściennego 2 s pod obciążeniem). Pozostałe kroki PASS (selftests, check-*, coverage-map; `RUNNER dotnet passed=3812 failed=1`, node 347, vitest 2476, edge 112). Test sam: 8 z 8 zielonych (`dotnet test --filter FullyQualifiedName~TestWaitTests`, bez bramki). `git diff --name-only <baza> <gałąź> -- src tests` jest pusty, więc 7.7 nie dotyka kodu .NET. Scalam bez drugiej bramki; flak naprawia DW-531.
- Decision (2026-12-23 (auto), Epic Lead, 7.7, kryterium R6): `-ProbeAssessCases` drukuje CASE i SELFTEST PASS, a `LIVE-RUN` i kody wyjścia sprawdza proces testu (Design Notes planu 7.7). Słowa kryterium w wpisie (`LIVE-RUN green`, kod 0) zostają bez zmiany; obowiązuje opis z Design Notes. Powód: zmiana wpisu po scaleniu nie zmienia zachowania, a plan jest źródłem prawdy dla tego przełącznika.
