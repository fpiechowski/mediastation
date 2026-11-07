---
id: 34
type: bug
title: "Na `/watch` pierwsze OK nie pauzuje, a strzałki nie przewijają w kroku 14 kontroli D-pada"
parent: epic-netflix-dpad
covers: [R5]
after: []
refined: true
hitl: false
risk: high
severity: P1
---

# Na `/watch` pierwsze OK nie pauzuje, a strzałki nie przewijają w kroku 14 kontroli D-pada

## Description

W S3 odbioru (2026-11-06, UM760, HEAD `310310c`) krok 14 (watch-keys) `tools/check-netflix-dpad.ps1` był czerwony w obu przebiegach na końcowym kodzie, za każdym razem inaczej, choć ten sam kod przechodził go 2026-11-06 w nocy (wpisy 28 i 31). To nie rzadkie zakłócenie, tylko usterka R5 zależna od stanu, który kontrola dziś trafia: na `/watch` OK ma przełączać pauzę i odtwarzanie, a lewo i prawo przewijać o 10 s. Eliza naciska OK na odcinku, a nic się nie dzieje albo pilot przestaje przewijać.

## Reproduction

1. Na UM760, przy wolnym ekranie planu, uruchom `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` (profil `profiles\netflix-dpad-check`, `cdpPort` 9238).
2. Przebieg 1 (log `%TEMP%\acc-s3.log` na UM760, 22:20:08–22:20:43): pierwsze OK na `/watch` nie daje `trustedKeyDispatched` `Space`, wideo się nie pauzuje (`t` 99,84 → 101,84), strzałki, góra i dół nie zmieniają stanu, a drugie OK wysyła `Space`, ale wideo dalej gra.
3. Przebieg 2 (log `%TEMP%\acc-s3b.log`, 22:25:13–22:25:41): pierwsze OK pauzuje, ale po góra i dół na stronie jest ring (`watch-keys-up: 1 rings`), drugie OK nie wznawia, a przy wstrzymanym wideo prawo i lewo oraz trzymana strzałka nie przewijają (`0 skips`, 8 `trustedKeyDispatched`).
4. Actual: 13 problemów w kroku 14 (przebieg 1), 7 w kroku 14 z 17 łącznie (przebieg 2).
5. Expected: krok 14 bez problemów: OK pauzuje i wznawia, strzałki przewijają o 10 s, góra i dół nic nie robią, na `/watch` bez nakładki nie ma ringu.

## Cause Hypothesis

Niepotwierdzona: reguła nakładki z wpisu 28 (R18, „nakładka z przyciskami nad odtwarzaczem”, DW-130) bierze zwykłe kontrolki odtwarzacza Netflixa, widoczne po załadowaniu albo po ruchu góra i dół, za ekran przerywający. Wtedy driver stawia ring na przycisku (przebieg 2, `1 rings`), OK aktywuje ten przycisk zamiast pauzy (przebieg 1, brak `Space`), a strzałki chodzą po przyciskach zamiast przewijać. Ten sam kod przeszedł krok 14 po wpisie 28 (`netflix-dpad-evidence-20261106-020928`) i dwa razy we wpisie 31 (`20261106-054558`, `20261106-060540`, kod 0), więc reguła nie myli się zawsze: zależność od tytułu albo stanu odcinka, który odtwarza kontrola, od chwili pokazania kontrolek albo od zmiany DOM odtwarzacza po stronie Netflixa jest równie możliwa. Plan porównuje DOM `/watch` z przebiegów zielonych i czerwonych.

## Acceptance Criteria

1. **Przyczyna jest zapisana**
   **Given** dowody kroku 14 z obu przebiegów S3 i nowy przebieg z zapisem DOM nakładki i kontrolek w chwili każdej akcji kroku 14
   **When** plan porównuje je z regułą nakładki z wpisu 28 i z fixture'ami `/watch`
   **Then** plan nazywa przyczynę (reguła nakładki, zmiana DOM Netflixa albo usterka kontroli) z dowodem

2. **OK i strzałki na `/watch` bez nakładki działają jak w R5**
   **Given** `/watch` z widocznymi kontrolkami odtwarzacza i bez ekranu przerywającego
   **When** przychodzi OK, potem prawo, lewo, góra, dół, OK i trzymana strzałka
   **Then** OK daje jeden `trustedKey` `Space` i pauzę, strzałki przewijają o 10 s, góra i dół nic nie zmieniają, drugie OK wznawia, a ringu na stronie nie ma

3. **Ekrany przerywające działają dalej**
   **Given** fixture'y „Czy nadal oglądasz?” i ekranu po ostatnim odcinku z wpisu 28 oraz przycisków pominięcia czołówki i następnego odcinka z wpisu 14
   **When** działa `npm test`
   **Then** testy wpisów 14 i 28 przechodzą bez zmian ich oczekiwań

4. **Poprawka ma test**
   **Given** poprawka zmienia kod drivera albo runtime
   **When** działa `npm test`
   **Then** nowy oczyszczony fixture `/watch` z kontrolkami odtwarzacza (bez nakładki) i test kryterium 2 oblewają na kodzie przed poprawką, a strażnik fixture'ów przechodzi

5. **Krok 14 jest zielony na żywo**
   **Given** poprawka na bieżącej maszynie
   **When** idą 3 kolejne pełne przebiegi `tools/check-netflix-dpad.ps1`
   **Then** żaden nie ma problemu w kroku 14, a plan ma ścieżki dowodów; problemy innych kroków należą do wpisu 35 i są w planie tylko wymienione

6. **Przyczyna w kontroli**
   **Given** kryterium 1 wskazuje usterkę kontroli, nie produktu
   **When** ticket się kończy
   **Then** poprawka jest w `tools/`, kryterium 4 nie dotyczy, a plan to nazywa

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md, R5, R18
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, Wyniki S3 i S3 (rerun 1)
- ticket — wpis 28 (`story-na-watch-ekrany-przerywajace-odtwarzanie-daja-sie-obsuzyc-d-plan.md`), wpisy 13 i 14 (klawisze na `/watch`)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-130
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-7 (`trustedKey`)

## Notes

- Decision (2026-11-07 (auto), Sofia): krok 14 to osobny bug, nie część wpisu 35, bo jest czerwony w 2/2 przebiegach i dotyczy R5 w produkcie, a nie częstości rzadkich zakłóceń; wpis 35 idzie po nim, bo zmienia tę samą kontrolę.
- Decision (2026-11-07 (auto), Sofia): przy żywym przebiegu nie wywołuje się ekranów przerywających na prawdziwym koncie; ich żywe sprawdzenie zostaje w odbiorze (S33, S34).
- Ścieżka z hipotezy: reguła nakładki to `overlayMain` w `web/page/drivers/netflix/driver.ts`.
- Check beyond the criteria (risk high, 2026-11-07 (auto), Sofia): krok 14 w S3 kolejnego odbioru na UM760 bez problemu, z dowodem zielonego przebiegu w planie odbioru.
- Weryfikacja: bez sesji Netflixa, przy `limit` albo blokadzie pomiaru kryterium 5 nie dotyczy z powodem i przechodzi do S3 kolejnego odbioru; kryteria 1–4 zostają.
