---
id: 9
type: story
title: "Pomiar ekranów (R11): pozycja trigger measure, strona urządzeń tylko dla pomiaru, jeden bieg i test zablokowanej sesji"
parent: epic-nocna-sonda-dryfu
covers: [R11, R4]
after: ["MED-140", "MED-142"]
hitl: false
risk: high
tracker_id: "MED-144"
remote: "nimbalyst://MED-144"
tracker_status: in-progress
---

# Pomiar ekranów (R11): pozycja trigger measure, strona urządzeń tylko dla pomiaru, jeden bieg i test zablokowanej sesji

## Description

AD-23 („Pomiar ekranów (R11)”, „Zakres”), AD-21 (`QUNS_NOT_PRESENT`); R11, R4; Done when 1. Zależy od wpisu 7 (pozycja skryptu biegu z `-Trigger measure` w raporcie, AD-22). Drugi tryb tej samej pozycji: `-Trigger measure`. (a) Przeglądanie jak sonda: te same flagi (więc pomiar widzi też zwiastun billboardu, pytanie 6 badania), ten sam plan ekranów (wpisy 4-5), bez odtwarzania i bez drugiego urządzenia; kontrola bezczynności i lock jak w AD-21 (z wpisu 7). (b) W trakcie przeglądania pomiar czyta stronę konta z aktywnymi urządzeniami: ścieżka dodana do `allowedPaths` klienta `account-read` tylko dla `measure` (nie dla sondy; test: plan sondy nie zawiera tej ścieżki, plan pomiaru tak). Ścieżkę strony ustawia config (`tools/drift-probe.config.json`, seed `/accountaccess` lub inny adres „Zarządzaj dostępem i urządzeniami”; builder nie ma żywego dostępu do konta, więc seed zapisuje jako do potwierdzenia przy pierwszym pomiarze użytkownika; nieznana strona daje klasyfikację `other`, wynik `error` z powodem „strona urządzeń nieznana”, bez zgadywania). Odczyt strony przez `DOM.getOuterHTML` (wpis 2: bez `Runtime.evaluate`). Wynik w `evidence`: liczba urządzeń na liście aktywnych w czasie przeglądania (liczby, nie nazwy urządzeń ani konta), czy zwiastun billboardu został wykryty w zrzucie (obecność elementu `video` w HTML), `occupiesScreen` jako `yes`, `no` albo `unknown` z regułą wyprowadzenia zapisaną w kodzie (builder opisuje ją w planie: np. sesja sondy widoczna na liście aktywnych urządzeń podczas przeglądania daje `yes`; brak widoczności daje `unknown`, nigdy `no` bez dowodu). (c) Jeden bieg (decyzja użytkownika z 2026-11-28; AD-23): po biegu, który dał wynik inny niż `could-not-run`, skrypt zapisuje znacznik `measure.done` w `%LOCALAPPDATA%\MediaStation\live-runs\` z `runId` i datą; kolejny `-Trigger measure` bez usuniętego znacznika kończy się `could-not-run` z powodem `busy` (wybór zapisany w planie, jak w wpisie 7; nowy powód to Open do AD-22) i drukuje, że powtórzenie to decyzja użytkownika (usunięcie znacznika). Agent znacznika nie usuwa. (d) Pomiar przy zablokowanej sesji i wyłączonym monitorze (AD-23): bieg `measure` z `allowLocked` ustawionym w parametrze wywołania (`-AllowLocked`, tylko człowiek, nie z config) zapisuje w `evidence` pola `capturedWhileLocked` (`true`, gdy `notification` = 1 w chwili biegu) i `screenshotOrDomOk`; wynik mówi użytkownikowi, czy ustawić `allowLocked = true` w config dla sondy. Build tylko dowodzi logiki na fałszywych faktach; sam pomiar na koncie to krok użytkownika po `live_run` i profilu (Open w handoffie). Wynik pomiaru i okno godzin trafiają do Notes epiki i do AD-23 (Winston przez Initiative Leada; ten wpis tego nie pisze).
Pliki: `tools/live-run.ps1` (i plik funkcji), `tools/drift-probe-capture.mjs` (ścieżka dodatkowa dla pomiaru), `tools/drift-probe.config.json`, testy.
Recheck przy epic 5: brak.

## Requirements

Verify: (1) Test skryptu z `-Trigger measure` na fałszywych dzieciach i fałszywej stronie urządzeń: raport ma `trigger: measure`, pozycja `measure` z `evidence` (liczba urządzeń, `occupiesScreen`, `capturedWhileLocked`) i bez tytułów ani nazw urządzeń; plan pomiaru ma ścieżkę urządzeń, plan sondy nie (przypadek ujemny). (2) Po pierwszym biegu znacznik `measure.done` istnieje; drugi bieg `-Trigger measure` kończy się `could-not-run` bez startu dziecka (asercja), a skrypt nie usuwa znacznika (przypadek ujemny: skrypt, który go usuwa, czerwieni test). (3) `occupiesScreen`: wszystkie trzy wartości mają przypadek; brak dowodu daje `unknown`, nie `no`. (4) Pomiar przy `notification` = 1 bez `-AllowLocked` kończy się `could-not-run locked`; z `-AllowLocked` idzie dalej i zapisuje `capturedWhileLocked = true`. (5) Odczyt strony urządzeń używa tylko poleceń z listy wpisu 2. (6) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
