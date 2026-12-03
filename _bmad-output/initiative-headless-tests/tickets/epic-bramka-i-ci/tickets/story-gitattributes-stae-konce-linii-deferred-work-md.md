---
id: 17
type: story
title: ".gitattributes: stałe końce linii deferred-work.md"
parent: epic-bramka-i-ci
covers: [R8]
after: []
hitl: false
risk: low
tracker_id: "MED-42"
remote: "nimbalyst://MED-42"
tracker_status: backlog
---

# .gitattributes: stałe końce linii deferred-work.md

## Description

Zamyka D5 retro (T4). `_bmad-output/initiative-mediastation-mvp/deferred-work.md` stracił CRLF w merge'u `c7a5b52` (ticket 2.2): oba rodzice miały CRLF, wynik ma 0; ticket 2.3 zrobił wcześniej ten sam obrót i go cofnął (`547e1e9`, `d417dbc`). `.gitattributes` nie ma reguły dla tego pliku, a `core.autocrlf=true`, więc następna edycja z CRLF obróci plik znowu i zgubi `blame`. Zakres: reguła w `.gitattributes` dla tego jednego pliku z jedną wybraną końcówką. Zalecenie: `text eol=lf`, bo indeks i drzewo robocze na `master` mają dziś LF (`git ls-files --eol`: `i/lf w/lf`), więc reguła nie wymaga commita normalizacji treści, a równoległe edycje wpisów DW nie obracają pliku. Plan może wybrać CRLF tylko z dowodem; wtedy jeden osobny commit normalizacji idzie po scaleniu ticketów 13, 15 i 16 (edytują ten plik). Ticket sprawdza `git add --renormalize` (bez commitu zmian poza regułą i ewentualną normalizacją) i zapisuje wynik.
Pliki, które ticket edytuje: `.gitattributes` (jedna reguła z komentarzem). Przy wariancie LF nie dotyka `deferred-work.md`.
Decision (2026-12-03 (auto), Sofia): wariant LF zalecony, bo zero obrotu i zero konfliktu z ticketami 13, 15, 16; wcześniejsza treść pliku (CRLF w `c0b5c1c`) nie jest powodem do kolejnego obrotu 8959 linii. Retro A7 każe dopisać DW po T4; ponieważ wpisy DW-414 do DW-419 już dopisano na LF bez obrotu (diff +56/−2), kolejność nie ma znaczenia przy wariancie LF.

## Requirements

Verify: (1) `git ls-files --eol _bmad-output/initiative-mediastation-mvp/deferred-work.md` pokazuje wybraną końcówkę (`i/lf w/lf attr/text eol=lf` dla zalecanego wariantu). (2) `git check-attr -a _bmad-output/initiative-mediastation-mvp/deferred-work.md` pokazuje regułę. (3) `git diff --ignore-cr-at-eol` na pliku bez zmian treści; `git add --renormalize _bmad-output/initiative-mediastation-mvp/deferred-work.md` nie dodaje zmian poza dozwoloną normalizacją (wynik `git status` w planie). (4) Próba w katalogu tymczasowym albo na kopii: zapis pliku z CRLF i `git add` daje w indeksie wybraną końcówkę (kopia z folderu tymczasowego, bez commitu w repo). (5) `git diff --stat`: tylko `.gitattributes` (i ewentualny commit normalizacji, nazwany w planie) oraz plan. Punkty żywe: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-bramka-i-ci/epic-bramka-i-ci.md
