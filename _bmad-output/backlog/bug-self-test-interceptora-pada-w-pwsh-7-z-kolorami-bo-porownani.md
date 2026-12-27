---
id: 63
type: bug
title: "Self-test interceptora pada w pwsh 7 z kolorami, bo porównanie tekstu błędu nie usuwa kodów ANSI"
parent: backlog
covers: []
after: []
assignee: ""
refined: true
hitl: false
severity: P2
risk: low
tracker_id: "MED-224"
remote: "nimbalyst://MED-224"
tracker_status: done
---

# Self-test interceptora pada w pwsh 7 z kolorami, bo porównanie tekstu błędu nie usuwa kodów ANSI

## Description

Źródło: bramka scalenia 3.5, Epic Lead epic-hosty-moonlight, 2026-12-26 (auto). Defekt pochodzi z backlog-62 (merge `50504b6c`).

Przypadek `fetch-interceptor-refuses-the-new-tab-without-the-switch` w `tools/check-checks-module.ps1` szuka powodu odmowy w tekście błędu procesu potomnego. Przed porównaniem usuwa białe znaki i `|`, ale nie kody ANSI. pwsh 7 koloruje ten błąd także w pliku stderr. Bez `NO_COLOR` kody stoją w miejscu zawinięcia wiersza, w środku szukanego powodu, i przypadek pada. Bramka scalenia jest wtedy czerwona. Porównania tekstu błędu w tym skrypcie mają działać z kolorami i bez nich.

Priorytet średni (P2): obejściem jest `NO_COLOR=1`. Narzędzie PowerShell agenta ma tę zmienną, dlatego bramka scalenia backlog-62 była zielona. Bramka z narzędzia Bash jest czerwona.

Pliki, które ticket zmienia: `tools/check-checks-module.ps1`; `_bmad-output/initiative-mediastation-mvp/deferred-work.md` (wspólny).

## Reproduction

Na ALDER (B760 Pro RS/D4, Windows 11 Home), `master` `acdff6fc`, 2026-12-26, pwsh 7, bez `NO_COLOR`:

1. Uruchom `pwsh -NoProfile -File tools/check-checks-module.ps1 -NoDesktop`.

Wynik: przypadek `fetch-interceptor-refuses-the-new-tab-without-the-switch` jest czerwony (zgłoszenie z bramki scalenia 3.5). Z `NO_COLOR=1` na tym samym kodzie 485/485.

Sam mechanizm, bez repozytorium (powtórzone 2026-12-26 na ALDER): proces potomny pwsh 7 rzuca błąd z tekstem `no single page target ... (0 pages outside edge:// and devtools://)`, a rodzic zapisuje stderr do pliku.

- Z `NO_COLOR=1`: 0 kodów ESC, porównanie z przypadku znajduje `(0pagesoutsideedge://`.
- Bez zmiennej: 34 kody ESC, porównanie nie znajduje powodu.
- Bez zmiennej, po usunięciu `ESC\[[0-9;]*m`: porównanie znajduje powód.

Oczekiwany wynik: przypadek jest zielony z kolorami i bez nich.

## Cause Hypothesis

Porównania w `check-checks-module.ps1` zakładają, że widok błędu procesu potomnego to sam tekst, zawinięty białymi znakami i `|`. pwsh 7 dodaje też sekwencje ANSI.

## Acceptance Criteria

- **BUG-01 — Kolorowy błąd interceptora:** WHEN tekst błędu interceptora ma kody ANSI i szukany powód jest zawinięty, the self-test shall znaleźć ten powód.
- **BUG-02 — Jedno miejsce:** WHEN przypadek `fetch-interceptor-*` czyta tekst błędu, the self-test shall czytać tekst, z którego jedno wspólne miejsce usunęło kody ANSI.
- **BUG-03 — Stały przypadek:** WHEN self-test biegnie, the self-test shall sprawdzić porównanie na kolorowym, zawiniętym tekście zapisanym w teście, niezależnie od powłoki i od `NO_COLOR`.
- **BUG-04 — Czerwony na starej logice:** WHEN porównanie ma starą logikę, the przypadek z BUG-03 shall być czerwony jako czerwona asercja.
- **BUG-05 — Zły powód:** IF kolorowy tekst nie ma szukanego powodu, THEN the porównanie shall dać wynik negatywny.
- **BUG-06 — Inne porównania:** WHEN inne porównanie w tym skrypcie może paść przez kody ANSI w tekście błędu procesu potomnego, the self-test shall usunąć kody przed porównaniem.
- **BUG-07 — Obie edycje:** WHEN `check-checks-module.ps1 -NoDesktop` biegnie w pwsh 7 z `NO_COLOR=1`, w pwsh 7 bez tej zmiennej i w Windows PowerShell 5.1, the self-test shall być zielony w każdym biegu.
- **BUG-08 — Wpis DW:** WHEN wpis DW o kodach ANSI jest w `master`, the implementer shall zamknąć go z datą, dowodem i odnośnikiem do backlog-63.

## Verification

Na bieżącej maszynie (zapisz jej nazwę w planie) nowy przypadek jest czerwony na starej logice, jako czerwona asercja. Aby ją dostać, porównaj przez funkcję, która na bazie ma starą logikę. Plan ma nazwy czerwonych testów i komunikaty asercji.

`tools/check-checks-module.ps1 -NoDesktop` jest zielony w trzech biegach:

- pwsh 7 z `NO_COLOR=1`,
- pwsh 7 bez `NO_COLOR` (usuń zmienną: narzędzie PowerShell agenta ją ustawia),
- Windows PowerShell 5.1.

Plan zapisuje wartość `NO_COLOR` dla każdego biegu. Pełną bramkę uruchamia Backlog Lead przed scaleniem, bez `NO_COLOR`. Żywe punkty: `not-applicable`, `live checks off`.

## Boundaries

- Poza ticketem: ustawianie `NO_COLOR` w `tools/run-gates.ps1`, w module albo dla procesu potomnego (ukryłoby błąd), `src/`, `web/`, inne wpisy DW.
- Must not change: `Start-FetchInterceptor` i skrypt interceptora; przypadek 9a `check-browserhost-adopt.ps1`; nazwy istniejących przypadków i powody, których szukają.

## References

- parent — brak (backlog)
- context — tools/check-checks-module.ps1, tabela `$newTabRows`, pętla `fetch-interceptor-$name` i `Invoke-ListInterceptor`
- context — tools/check-checks-module.ps1, przypadek `missing-module`
- context — tools/MediaStation.Checks.psm1, `Start-FetchInterceptor` (błąd niesie stderr procesu potomnego)
- context — _bmad-output/backlog/bug-check-adopcji-przerywa-bieg-w-9a-bo-interceptor-odrzuca-nowa.md (backlog-62)
- deferred — _bmad-output/initiative-mediastation-mvp/deferred-work.md, wpis DW z merge'u 3.5 o kodach ANSI w `check-checks-module.ps1`

## Notes

- Wpis DW: 2026-12-26 wpis jest tylko na gałęzi ticketu 3.5 (DW-616 (przed numeracją: wpis 4 biletu 3.5), commit `174e0cfa`) i dostanie numer po merge'u. Nie pisz drugiego wpisu. Jego `owner` to `backlog`; ustaw go na backlog-63, gdy wpis jest w `master`.
- Do przeglądu w BUG-06 (z odczytu kodu, bez biegu): przypadek `missing-module` porównuje ścieżkę z wyjścia procesu potomnego i też usuwa tylko białe znaki i `|`.
- Decision: bez `NO_COLOR` w procesie potomnym, choć wpis DW to dopuszcza, bo test ma działać w powłoce z kolorami (2026-12-26 (auto), Program Lead i Sofia).
- Decision: ryzyko `low`, bo zmiana dotyczy tylko self-testu w `tools/` (2026-12-26 (auto), Sofia).
- Decision: `hitl: false`, `after: []` (2026-12-26 (auto), Sofia).
- Gate time (2026-12-27, ran on ALDER, SDK 10.0.402): suma kroków bramki scalenia 2342,0 s (`3ca6e13d`, `GATE PASS`, bez `NO_COLOR`, `__COMPAT_LAYER` puste) wobec 2331,5 s bramki `master` od epic-hosty-moonlight z 2026-12-26. Wzrost jest poniżej 2 min i obejmuje też bilety 3.5 i 3.2.
- Decision: bez planu odbioru dla użytkownika, bo zmiana dotyczy tylko self-testu w `tools/` (2026-12-27 (auto), Backlog Lead).
