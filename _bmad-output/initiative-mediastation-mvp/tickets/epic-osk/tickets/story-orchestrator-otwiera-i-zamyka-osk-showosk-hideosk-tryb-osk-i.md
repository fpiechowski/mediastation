---
id: 3
type: story
title: "Orchestrator otwiera i zamyka OSK: `ShowOsk`, `HideOsk`, tryb `osk` i bramka `Keyboard`"
parent: epic-osk
covers: [R1, R6, R8]
after: [3.3, 3.5, 7.20]
hitl: false
risk: medium
---

# Orchestrator otwiera i zamyka OSK: `ShowOsk`, `HideOsk`, tryb `osk` i bramka `Keyboard`

## Description

Core bez okna: rekordy `ShowOsk{ target }` (`web(appId)` albo `foreground`) i `HideOsk` ze schematem i typami TS (AD-16) oraz port OSK z adapterem tylko-log. `textFocus{active:true}` aktywnej aplikacji `web` (`HasTextFocus`, 7.20) otwiera OSK, także bez OK (decyzja DW-109 w Notes). Bramka `Keyboard` według tabeli AD-8 (DW-17): w `app` + `web` tylko przy `textFocus`, w `app` + `moonlight` i `native` zawsze z `target` `foreground`, w `shell` bez `textFocus` Shella nic, w `osk` zamyka. W trybie `osk` strzałki, OK (`press`, `long`) i Back idą do portu OSK, a nie do Shell ani strony; Home zamyka OSK, a potem działa jak zwykle. Pokazanie wysyła `SetInputRouting` z `mode: osk` i `SetManagedWindows` z `oskHwnd`, gdy okno jest znane, a schowanie przywraca tryb sprzed OSK. Wpis 4 podmienia adapter tylko-log na okno.

## Requirements

Verify: `dotnet test` pokrywa każdy wiersz tabeli AD-8 dla `Keyboard` (z `textFocus` i bez, `web`, `moonlight`, `native`, `shell`, `osk`), otwarcie z `textFocus`, Actions w `osk` do portu OSK i do nikogo innego, Home i Back przy otwartej OSK, `SetInputRouting` przy pokazaniu i schowaniu oraz brak tekstu w każdym logu i rekordzie (rekordy nie mają pola na tekst).

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- architecture-mediastation/architecture-mediastation.md, AD-8 (tabela routingu), AD-9, AD-14, AD-16
- deferred-work.md, DW-17, DW-109
