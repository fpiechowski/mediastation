---
id: 7
type: story
title: "`TextSink` `foreground` wpisuje znaki do okna na pierwszym planie przez `SendInput` Unicode"
parent: epic-osk
covers: [R9, R8, R6]
after: [5, 6, 3.7]
hitl: false
risk: high
---

# `TextSink` `foreground` wpisuje znaki do okna na pierwszym planie przez `SendInput` Unicode

## Description

Droga `foreground` w `Platform/Input`: każdy znak, w tym polskie warianty, to para `KEYEVENTF_UNICODE` down i up, a „Usuń” to `VK_BACK`, wszystkie ze znacznikiem `dwExtraInfo` z 3.7, więc hook ich nie zamienia w Actions; to pierwsze wywołanie `SendInput` sprawdzone automatem (DW-10), rozszerza wspólny `KeyInjector` (`KeyInjectionPump`, `SimulateAlt` już działają) i zamyka DW-10; gdy droga daje trzecią pompę w tle, plan to zapisuje dla decyzji o wspólnym helperze w sweepie 11 (DW-25). OSK z `target` `foreground` (`Keyboard` w `app` + `moonlight` i `native`, wpis 3) wysyła tą drogą, a po zamknięciu fokus zostaje na polu aplikacji. Sprawdzenie bez dev harnessu (decyzja w Notes): test sam uruchamia Notatnik. `after` na wpis 6, bo oba zmieniają okno OSK (fokus pod kursorem i droga `target`).

## Requirements

Verify: Test na bieżącej maszynie uruchamia Notatnik (`Process.Start`), stawia go na pierwszym planie, wpisuje przez prawdziwy `TextSink` `foreground` tekst z „ąćęłńóśźż”, spacją i jednym „Usuń”, odczytuje treść kontrolki (`WM_GETTEXT`) i porównuje; działający hook tego procesu nie daje w tym czasie żadnej Action, a log ma wpis wstrzyknięcia bez treści. `dotnet test` pokrywa wybór `target` dla `moonlight` i `native`. Przycisk Klawiatura nad prawdziwym oknem `moonlight` na bieżącej maszynie albo nie dotyczy z powodem; Plex należy do epic-moonlight-native.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- architecture-mediastation/architecture-mediastation.md, AD-8 (znacznik `dwExtraInfo`), AD-9 (`foreground`)
- deferred-work.md, DW-10
- epic-osk/epic-osk.md, Notes (Notatnik)

## Notes

- Decision (2026-11-11 (auto), Sofia, replan po epice 12, lekcja A6 retro epic-netflix-stabilization): `risk` `high`, więc przed scaleniem idzie niezależny przegląd (sesja Review poza budową).
