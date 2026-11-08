---
id: 38
type: bug
title: "Test `Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` nie pada pod obciążeniem pełnego `dotnet test`"
parent: epic-netflix-dpad
covers: []
after: []
refined: true
hitl: false
risk: medium
severity: P2
---

# Test `Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser` nie pada pod obciążeniem pełnego `dotnet test`

## Description

Bramka scalenia `dotnet test` jest niestabilna: na UM760 pełny przebieg miał ten jeden test czerwony w 3 z 4 przebiegów, a sam test przechodzi. Przez to 7.34 scalono przy czerwonej bramce decyzją Build leada, a bramka, którą trzeba omijać decyzją, przestaje odróżniać regresję od szumu (retro R7, A19; DW-149). Test ma dawać ten sam wynik w pełnym przebiegu pod obciążeniem co sam.

## Reproduction

1. Na UM760 (maszyna z DW-149), `master` po `9a1bd96`: `dotnet build MediaStation.slnx -c Release`, potem `dotnet test --solution MediaStation.slnx -c Release --no-build`, cztery razy.
2. Actual (2026-11-07, przegląd niezależny 7.34): w 3 z 4 przebiegów 1 z 2711 czerwony, zawsze ten test, z `report.Failure` równym `navigationTimeout` zamiast `errorScreen`. Ten sam test z `--filter` 5 z 5 zielony. W 7.35, 7.36 i w retro (2026-11-08, 2711 / 2711) nie wystąpił, więc częstość zależy od obciążenia maszyny.
3. Expected: test zielony w każdym pełnym przebiegu; `Failure` `errorScreen`, `LastScreen` `error`, kroki `window`, `hello`, `stop`, przeglądarka zamknięta.

## Cause Hypothesis

Niepotwierdzona (DW-149): test wstawia wiązanie `hello` i ekranu `error`, a potem przesuwa sztuczny czas do terminu nawigacji, gdy tylko termin jest nastawiony. Termin nastawia już `hello`, więc pod obciążeniem zegar może dojść do terminu, zanim przepływ smoke obsłuży ekran `error`, i wygrywa `navigationTimeout`. Wtedy to wyścig w teście. Równie możliwe: przepływ smoke w produkcie może przegrać z terminem, choć ekran przyszedł przed nim (wyścig w kodzie smoke), albo inny test pełnego przebiegu zmienia wspólny stan. Diagnoza rozstrzyga, które.

## Acceptance Criteria

1. **Przyczyna jest zapisana z odtworzeniem**
   **Given** sposób odtworzenia porażki pod obciążeniem (np. pętla samego testu z równoległym obciążeniem CPU albo seria pełnych przebiegów), zapisany w planie z liczbą powtórzeń
   **When** odtworzenie biegnie na kodzie sprzed zmiany
   **Then** daje co najmniej jedną porażkę `navigationTimeout`, a plan nazywa przyczynę (wyścig w teście, w kodzie smoke albo wspólny stan) z dowodem

2. **Test daje ten sam wynik pod obciążeniem**
   **Given** kod po zmianie
   **When** biegnie to samo odtworzenie z tą samą liczbą powtórzeń, a potem 5 kolejnych pełnych `dotnet test --solution MediaStation.slnx -c Release` na bieżącej maszynie
   **Then** odtworzenie ma zero porażek, a każdy pełny przebieg kończy się kodem 0

3. **To, co test sprawdza, zostaje**
   **Given** test po zmianie
   **When** przegląd porównuje go z wersją sprzed zmiany
   **Then** asercje (kod wyjścia `SmokeFailed`, `Failure` `errorScreen`, `LastScreen`, `ProfileGate`, kroki, zamknięta przeglądarka, brak `pageActionDelivered`) są te same, a inne testy smoke z tym samym wzorcem czekania dostają tę samą zmianę albo plan mówi, dlaczego ich nie dotyczy

4. **Wyścig w produkcie ma test**
   **Given** diagnoza wskazała kod smoke, nie test
   **When** biegnie `dotnet test`
   **Then** nowy test, który oblewa przed poprawką i przechodzi po niej, pokrywa ekran przychodzący przed terminem nawigacji, a plan to nazywa

5. **Następne wystąpienie wskaże przyczynę**
   **Given** test pada z jakiegokolwiek powodu
   **When** czyta się komunikat porażki
   **Then** podaje on, co przepływ smoke obsłużył przed terminem (ostatni ekran, faza albo kroki), a nie samą różnicę `Failure` (retro A25)

6. **Albo: zmiana nie jest potrzebna, z dowodem**
   **Given** odtworzenie z kryterium 1
   **When** w uzgodnionej w planie liczbie powtórzeń nie daje ani jednej porażki
   **Then** plan zapisuje sposób odtworzenia, liczbę powtórzeń i 5 zielonych pełnych przebiegów, DW-149 zostaje otwarty z tą liczbą, a wpis kończy się bez zmiany kodu — to zastępuje kryteria 1–5

## Boundaries

Zmienia tylko `tests/`, chyba że kryterium 4 wskaże kod smoke; wtedy tylko `src/MediaStation.Core/Smoke/` i jego testy. Termin nawigacji, raport smoke i jego kody wyjścia bez zmian. Bez żywej maszyny i bez Netflixa.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad.md
- retro — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-retrospective.md, R7, P5, A19, A25
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-149
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/bug-na-watch-pierwsze-ok-nie-pauzuje-a-strzaki-nie-przewijaja-w-plan.md, Independent review

## Notes

- Test: `tests/MediaStation.Core.Tests/BrowserHostTests.Smoke.cs:209-230`, pomocnik `AdvanceTo` w tym samym pliku.
- Decision (2026-11-08 (auto), Sofia): kryteria zatwierdzone w trybie auto (`refined: true`); risk `medium`, bo zła poprawka zostawia bramkę scalenia niewiarygodną dla każdego wpisu; severity P2, bo obejście (powtórka przebiegu, decyzja Build leada) istnieje.
- Zamyka DW-149 (poza kryterium 6).
