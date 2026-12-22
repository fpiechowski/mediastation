---
id: 4
type: story
title: "Plan ekranów sondy z screens.json (probe: true) i klasyfikacja strony: ok, limit, konto w użyciu, brak sesji"
parent: epic-nocna-sonda-dryfu
covers: [R6, R4]
after: []
hitl: false
risk: medium
tracker_id: "MED-139"
remote: "nimbalyst://MED-139"
tracker_status: in-progress
---

# Plan ekranów sondy z screens.json (probe: true) i klasyfikacja strony: ok, limit, konto w użyciu, brak sesji

## Description

AD-23 („Zakres”, „Profil serwisu”); C1; Done when 3. Czyste funkcje bez Edge i bez konta (seed: `tools/drift-probe-screens.mjs`). (a) `Plan z screens.json`: z `web/page/drivers/netflix/fixtures/screens.json` bierze tylko wpisy `probe: true` (dziś browse, modal, profiles, search, title) i daje uporządkowaną listę kroków z trasą nawigacji. Trasa jest adresem, bo `account-read` nie wysyła `Input.*` (wpis 2): `browse` → `/browse`; `profiles` → trasa bramy profili; `search` → `/search` z jednym stałym parametrem zapytania z listy w kodzie (to nie jest wpisywanie tekstu: adres z parametrem; builder sprawdza w fixture'ach i w `web/page/drivers/netflix/`, które trasy istnieją); `title` i `modal` → adres tytułu z `/title/<id>` i `/browse?jbv=<id>`, gdzie `<id>` czyta z karty (`a[data-uia$="-card"]`) już przechwyconej strony `/browse`. Decyzja (auto): ekran, do którego nie da się dojść samym adresem (bez kliknięcia), wypada z planu sondy z zapisem powodu w wyniku planu i w Notes epiki (to zmiana listy ekranów, którą AD-23 oddaje epice sondy); builder ustala to z `screens.json`, fixture'ów i kodu drivera i zapisuje tabelę „ekran → trasa albo wypada, powód” w planie. Lista `allowedPaths` klienta `account-read` powstaje z planu (`/browse`, `/search`, `/title/*`, trasa profili; bez `/watch`); plan nie przyjmuje wpisu `screen: watch` ani trasy zaczynającej się od `/watch` (odmowa z błędem). (b) `classifyPage({ url, html })`: `ok`, `limit` (wzór `LIMIT_PATTERN` z `netflix-probe-common.mjs` i fixture `limit.html`), `account-in-use` („konto w użyciu”: wzór z tekstu strony; builder wyprowadza go z `LIMIT_PATTERN` i z tego, co pamięć projektu i badanie (sekcja 3.2) mówią o komunikacie, a gdy brak fixture'u, dodaje minimalny fixture syntetyczny z oznaczeniem w nazwie), `no-session` (strona logowania, fixture `login.html`, pole `field-userLoginId`), `other` (nieznana strona; wynik `other` kończy ekran jako `error` w ocenie, nie `pass`). Powód zwracany to słowo z listy powodów AD-22 (`limit`, `no-session`; „konto w użyciu” mapuje na `limit`, bo oba znaczą „brak wolnego ekranu”; decyzja (auto), zapisana w planie). Powód `no-profile` (brak katalogu profilu) wystawia wpis 5.
Pliki: nowe `tools/drift-probe-screens.mjs` (+ `.d.mts`) i `tools/drift-probe-screens.test.mjs`, w razie potrzeby fixture'y w `tools/fixtures/`.
Recheck przy epic 5: brak.

## Requirements

Verify: (1) Test planu: z kopii `screens.json` tylko wpisy `probe: true` wchodzą w plan, w kolejności pliku; `probe: false` i `watch` nie; przypadek ujemny: kopia z `screen: watch` i `probe: true` jest odrzucona z błędem; `allowedPaths` z planu nie ma `/watch`. (2) Test klasyfikacji na fixture'ach: `browse.html`, `modal.html`, `profiles.html`, `search.html`, `title.html` dają `ok`; `limit.html` daje `limit`; `login.html` daje `no-session`; fixture „konto w użyciu” daje `limit`; nieznana strona daje `other`; przypadek ujemny: `limit.html` z usuniętym tekstem limitu daje `ok` albo `other`, nie `limit`. (3) Tabela „ekran → trasa albo wypada, powód” w planie, z nazwą ekranu, który wypadł, jeśli któryś. (4) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
