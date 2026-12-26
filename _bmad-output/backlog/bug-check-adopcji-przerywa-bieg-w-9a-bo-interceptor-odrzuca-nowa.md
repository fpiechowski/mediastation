---
id: 62
type: bug
title: "Check adopcji przerywa bieg w 9a, bo interceptor odrzuca nową kartę Edge"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P2
risk: low
tracker_id: "MED-222"
remote: "nimbalyst://MED-222"
tracker_status: done
---

# Check adopcji przerywa bieg w 9a, bo interceptor odrzuca nową kartę Edge

## Description

Źródło: DW-595 (`_bmad-output/initiative-mediastation-mvp/deferred-work.md`). Ticket zamyka DW-595.

Przypadek 9a `check-browserhost-adopt.ps1` przenosi przeglądarkę na `edge://newtab/` i startuje tam interceptor (`Start-FetchInterceptor`). Interceptor bierze jedyną stronę poza `edge://` i `devtools://`, więc nowej karty nie liczy. Gdy `/json/list` podaje `edge://newtab/` (widziane na UM760, 2026-11-11), bieg przerywa się w 9a i krok 9 jest czerwony. Interceptor przypadku 9a ma wziąć tę kartę.

Priorytet średni (P2). Pilne: użytkownik włącza żywy bieg (`live_run`) na ALDER, a błąd dałby czerwony krok w pierwszym pełnym biegu.

Pliki, które ticket zmienia: `tools/MediaStation.Checks.psm1`, `tools/check-browserhost-adopt.ps1`, `tools/check-checks-module.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

Na ALDER, `master` `e0751bea`, 2026-12-26, w Windows PowerShell 5.1 i pwsh 7, bez Edge:

1. Zaimportuj `tools/MediaStation.Checks.psm1`.
2. Daj `Select-SinglePageTarget` listę z jednym celem `page` o adresie `edge://newtab/`. Tę funkcję woła skrypt interceptora.

Wynik: `Select-SinglePageTarget: no single page target among 1 targets (0 pages outside edge:// and devtools://)`. Po `-TargetWaitSeconds` interceptor kończy się z tym błędem.

Oczekiwany wynik dla 9a: interceptor łączy się z nową kartą. Na tej samej liście `Select-PageTargets -IncludeNewTab` daje jedną stronę.

Biegu na żywym Edge nie było (`live checks off`).

## Cause Hypothesis

`Start-FetchInterceptor` wybiera cel jedną regułą dla wszystkich wołających. Ta reguła nie ma wyjątku dla nowej karty, którą ustawia przypadek 9a.

## Acceptance Criteria

- **BUG-01 — Nowa karta:** WHEN interceptor startuje z `-IncludeNewTab` i lista ma jedną stronę `edge://newtab/`, the interceptor shall połączyć się z tą stroną.
- **BUG-02 — Bez przełącznika:** WHEN interceptor startuje bez `-IncludeNewTab` i lista ma tylko `edge://newtab/`, the interceptor shall zakończyć się błędem `no single page target`.
- **BUG-03 — Dwie strony:** IF lista ma nową kartę i drugą stronę, a interceptor startuje z `-IncludeNewTab`, THEN the interceptor shall zakończyć się błędem `no single page target`.
- **BUG-04 — Inny adres edge://:** IF lista ma tylko inną stronę `edge://`, a interceptor startuje z `-IncludeNewTab`, THEN the interceptor shall zakończyć się błędem `no single page target`.
- **BUG-05 — Przypadek 9a:** WHEN przypadek 9a startuje interceptor, the check shall podać `-IncludeNewTab`.
- **BUG-06 — Pozostali wołający:** WHEN inny przypadek albo check startuje interceptor, the check shall startować go bez `-IncludeNewTab`.
- **BUG-07 — Testy regresji:** WHEN self-testy biegną w Windows PowerShell 5.1 i w pwsh 7, the self-testy shall obejmować BUG-01 do BUG-05, a przypadki dla BUG-01 i BUG-05 shall być czerwone na starej logice.
- **BUG-08 — Wpis DW:** WHEN ticket się kończy, the wpis DW-595 shall mieć `status: closed` z datą, dowodem i odnośnikiem do backlog-62.

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) nowe przypadki są czerwone na starej logice, jako czerwona asercja; plan ma ich nazwy i komunikaty. Zielone, w tej kolejności:

- `tools/check-browserhost-adopt.ps1 -SelfTest`
- `pwsh -NoProfile -File tools/run-all-check-selftests.ps1`
- `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`

Pełną bramkę uruchamia Backlog Lead przed scaleniem. Żywy punkt (krok 9 checku adopcji): `not-applicable`, powód `live checks off`; dowód da pierwszy żywy bieg.

## Boundaries

- Poza ticketem: DW-596 (`tools/bug23-monitor.ps1`), `src/`, `web/`, `tools/coverage-map.json`, architektura.
- Must not change: zachowanie `Select-SinglePageTarget`, `Select-PageTargets` i `Select-CdpPageTarget`; kroki i linie `STEP`; kolejność działań w przypadku 9a.

## References

- parent — brak (backlog)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-595 (źródło)
- context — _bmad-output/backlog/bug-checki-powershell-wybieraja-cel-strony-cdp-jedna-regua-moduu-plan.md, przegląd (przypadek 9a)
- context — tools/MediaStation.Checks.psm1, `Start-FetchInterceptor`
- context — tools/check-browserhost-adopt.ps1, przypadek 9a
- context — tools/check-checks-module.ps1, przypadki `fetch-interceptor-*`

## Notes

- Decision: przełącznik `-IncludeNewTab` w `Start-FetchInterceptor`, który podaje tylko 9a. Przełącznik musi dojść do skryptu potomnego (2026-12-26 (auto), Sofia).
- Decision: odrzucony start interceptora przed przejściem na nową kartę. Zmienia kolejność przypadku i zależy od tego, czy cel CDP przeżyje nawigację (2026-12-26 (auto), Sofia).
- Decision: ryzyko `low`, bo zmiana dotyczy tylko narzędzi w `tools/`, a bez przełącznika zachowanie zostaje (2026-12-26 (auto), Sofia).
- Decision: `hitl: false`, `after: []` (2026-12-26 (auto), Sofia).
- Gate time (2026-12-26, ran on ALDER, SDK 10.0.402): suma kroków bramki scalenia 2299,6 s (`ad6fa1ea`, `GATE PASS`, `__COMPAT_LAYER` puste) wobec 2331,5 s bramki `master` od epic-hosty-moonlight z tego samego dnia (log `epic-hosty-base-gate.log`). Czas nie urósł.
- Decision: bez drugiej bramki bazowej, bo ticket nie dodaje kroku, a kolejka mutexu była zajęta (2026-12-26 (auto), Backlog Lead).
- Decision: bez planu odbioru dla użytkownika, bo zmiana jest tylko w `tools/` (2026-12-26, polecenie Program Leada). Żywy dowód da krok 9 pierwszego żywego biegu (DW-612).
