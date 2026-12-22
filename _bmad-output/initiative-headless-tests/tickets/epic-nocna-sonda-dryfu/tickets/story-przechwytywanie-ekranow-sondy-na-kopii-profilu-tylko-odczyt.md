---
id: 5
type: story
title: "Przechwytywanie ekranów sondy na kopii profilu: tylko odczyt, could-not-run z powodem, retencja siedmiu zrzutów"
parent: epic-nocna-sonda-dryfu
covers: [R6, R4]
after: ["MED-137", "MED-138", "MED-139"]
hitl: false
risk: high
tracker_id: "MED-140"
remote: "nimbalyst://MED-140"
tracker_status: in-progress
---

# Przechwytywanie ekranów sondy na kopii profilu: tylko odczyt, could-not-run z powodem, retencja siedmiu zrzutów

## Description

AD-23 („Przeglądarka”, „Zakres”, „Profil serwisu”, „Wynik”); C1; Done when 3. Narzędzie Node (seed: `tools/drift-probe-capture.mjs`) przechwytujące surowe zrzuty ekranów planu z wpisu 4 i dające katalog wejściowy wpisowi 1. Używa tylko `openServiceProfile` z `tools/cdp.mjs` w trybie `account-read` (flagi `SERVICE_EDGE_FLAGS`: AD-1, `--kiosk`, `--mute-audio`, `--disable-features=CalculateNativeWinOcclusion`, kopia profilu bez cache, port 0, `__COMPAT_LAYER` usunięta; helper i jego test flag istnieją od epiki 4; sonda nie ma własnej listy flag, a AST/`grep` w teście to pilnuje). Dla każdego ekranu planu: `Page.navigate` na trasę, czekanie na stronę przez `Page.loadEventFired` i ponowny odczyt `DOM.getOuterHTML` aż drzewo przestanie się zmieniać albo minie limit ekranu (bez `Runtime.evaluate`: wpis 2), `classifyPage` (wpis 4) po każdej nawigacji, zapis surowego HTML do `%LOCALAPPDATA%\MediaStation\drift-probe\<data>\raw\<plik z screens.json>` (poza repo, AD-13). `limit`, „konto w użyciu” (`limit`) i `no-session` przerywają bieg: wynik `could-not-run` z powodem, bez dalszych ekranów. Brak katalogu profilu (`sourceProfile` z `netflix-probe-common.mjs`) daje `could-not-run` z powodem `no-profile` przed kopiowaniem i przed startem Edge. Odmowy jak `netflix-dump-screens.mjs` (kod 2): działa MediaStation, profil jest zajęty (`profileHeld`), `foreground.lock` trzyma inny proces (`lockHolder`; po wpisach 6.12 i 6.13 odmowę bez skryptu biegu dopisuje wpis 7, nie ten). Przechwycenie nie otwiera `/watch`, nie wysyła `Input.*`, nie wpisuje tekstu i nie wylogowuje (krok 13 `netflix-dump-screens.mjs` nie wchodzi). Wynik: JSON na stdout (nazwy ekranów, wyniki, liczby; bez tytułów, nazw profili i adresów), kod 0 przechwycone, 2 `could-not-run`, 1 błąd. Informacja `/browse` przechwycony (dla wpisu 1) jest w wyniku. Retencja: 7 ostatnich katalogów surowych zrzutów; starsze narzędzie usuwa na starcie (parametr katalogu w teście). Edge i kopia znikają po biegu i po wyjątku (`close()` helpera). Decyzja (auto): odczyt przez `DOM.getOuterHTML` zamiast `SNAPSHOT` z `Runtime.evaluate`: surowy HTML zawiera `<script>`, a sanitizer (`sanitizeFixture`) i tak je zdejmuje; builder potwierdza to w planie na fixture'ach (zdejmowanie `script` i `noscript`). Test: fałszywy serwer CDP i `launcher` z `openServiceProfile` (jak `cdp.test.mjs`), bez prawdziwego Edge i bez konta.
Pliki: nowe `tools/drift-probe-capture.mjs` (+ `.d.mts`) i `tools/drift-probe-capture.test.mjs`.
Recheck przy epic 5: brak. Epika 6 (6.12, 6.13) zmienia `lockHolder` i dodaje odmowę bez skryptu biegu w `netflix-probe-common.mjs`; ten wpis używa ich tak, jak są na `master`.

## Requirements

Verify: (1) Na fałszywym serwerze: bieg z planem pięciu ekranów zapisuje pięć plików pod nazwami z `screens.json`, a polecenia wysłane do serwera to tylko te z listy wpisu 2 (asercja na liście ramek); `/watch` nie jest nawigowany (przypadek ujemny: plan z trasą `/watch` odrzucony przed startem). (2) Strona `limit`, „konto w użyciu” i login dają `could-not-run` z powodem `limit` albo `no-session` i kończą bieg bez następnych ekranów; brak katalogu profilu daje `could-not-run no-profile` bez wywołania `copy` i `spawn` (asercja na szwie `launcher`). (3) Retencja: osiem katalogów daje siedem po biegu, najstarszy znika. (4) Edge i kopia znikają po biegu i po wyjątku (`close()` wywołane). (5) Test AST/`grep`: `drift-probe-capture.mjs` nie ma własnej listy flag Edge ani własnego klienta CDP. (6) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
