---
type: epic
tracker_id: "MED-23"
remote: "nimbalyst://MED-23"
tracker_status: backlog
title: "Nocna sonda dryfu UI Netflixa"
parent: initiative-headless-tests
covers: [R6, R4, R11]
after: [epic-kontrakt-strony-headless, epic-zywy-bieg-raz-na-epike]
assignee: ""
refined: false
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
