---
id: 30
type: story
title: "Kafelek „PC” otwiera aplikację Moonlight zamiast streamu na stałym hoście"
parent: backlog
after: []
refined: true
hitl: false
risk: medium
tracker_id: "MED-43"
remote: "nimbalyst://MED-43"
tracker_status: backlog
---

# Kafelek „PC” otwiera aplikację Moonlight zamiast streamu na stałym hoście

## Description

Użytkownik zgłosił (2026-12-03): po zamknięciu streamu skrótem Moonlight okno streamu znika i na wierzchu jest MediaStation. Stream jest zamknięty tylko po stronie klienta. Połączenie z hostem trwa, a zamknąć je można tylko w oknie Moonlight, którego nie ma na wierzchu. Natywny Moonlight po zamknięciu streamu pokazuje listę aplikacji hosta z przyciskami „wznów” i „zakończ”. Decyzja użytkownika (2026-12-03): kafelek „PC” w zakładce Gaming uruchamia aplikację Moonlight bez argumentów `stream <host> <app>`. Użytkownik wybiera hosta i aplikację w Moonlight. Po zamknięciu streamu na wierzchu zostaje okno Moonlight, w którym można zakończyć połączenie. Wpis `moonlight` w `apps.json` bez `host` i `app` uruchamia Moonlight w trybie aplikacji; wpis z `host` i `app` działa jak dziś. Decyzja użytkownika (2026-12-03): gdy MediaStation zamyka taki kafelek, zamyka klienta Moonlight bez `quit` (MediaStation nie zna hosta); sesja na hoście zostaje, użytkownik kończy ją w Moonlight. Pełna integracja hostów Moonlight z MediaStation należy do initiative-shell-moonlight-settings. Zmiana dotyczy AD-5, AD-10 (stop przez `quit <host>`), AD-11 i AD-15 (okno Qt i okno SDL tego samego procesu). Przed buildem Winston (`bmad-architecture`) aktualizuje te AD.

## Requirements

1. **Wpis bez hosta i aplikacji jest poprawny**
   **Given** wpis `type: moonlight` w `apps.json` bez pól `host` i `app`
   **When** walidacja configu go czyta
   **Then** wpis przechodzi walidację i daje rekord Moonlight w trybie aplikacji
   **And** wpis z jednym z pól `host` albo `app` (bez drugiego) i wpis z pustym albo białym `host` lub `app` nadal nie przechodzą walidacji, z komunikatem o błędzie ścieżki wpisu
2. **Start bez `stream`**
   **Given** wpis `moonlight` bez `host` i `app`
   **When** MediaStation startuje ten kafelek
   **Then** host uruchamia `Moonlight.exe` bez argumentów `stream` i bez `--display-mode`, z tym samym katalogiem roboczym i środowiskiem co dziś
   **And** start kończy się powodzeniem, gdy pojawi się okno Moonlight tego procesu (okno Qt), a nie dopiero okno SDL streamu; brak okna w limicie czasu daje `CommandFailed` z etapem „brak okna”
3. **Okno Moonlight zostaje na wierzchu po zamknięciu streamu**
   **Given** kafelek w trybie aplikacji, a użytkownik zamyka stream w Moonlight
   **When** okno SDL znika, a proces Moonlight żyje
   **Then** MediaStation nie uznaje aplikacji za zakończoną ani nie przywraca Shella; na wierzchu zostaje okno Moonlight
   **And** aplikacja kończy się dopiero, gdy proces Moonlight kończy się albo MediaStation go zamyka
4. **Stop bez `quit`**
   **Given** kafelek w trybie aplikacji
   **When** MediaStation go zamyka (Stopping)
   **Then** host zamyka klienta Moonlight bez komendy `quit` (bez drugiego procesu `Moonlight.exe quit …`)
   **And** zamknięcie kończy się w limicie `settings.stoppingTimeout`, a po nim host kończy proces
5. **Wpis z hostem i aplikacją bez zmian**
   **Given** wpis `moonlight` z `host` i `app`
   **When** MediaStation go startuje i zamyka
   **Then** start daje `stream <host> <app> --display-mode borderless --mute-on-focus-loss`, a stop daje `quit <host>`, jak dziś
   **And** istniejące testy `MoonlightCli`, `MoonlightHost` i walidacji configu przechodzą bez zmiany asercji
6. **Sample i schema**
   **Given** `tools/samples/config/apps.json` i schema `apps-config`
   **When** testy przykładowych configów biegną
   **Then** sample zawiera wpis kafelka „PC” bez `host` i `app` i przechodzi walidację
   **And** schema dopuszcza wpis `moonlight` bez tych pól, a z jednym z nich go odrzuca
7. **Testy pokrywają warunek**
   **Given** zestaw testów
   **When** biegną `dotnet build -c Release` i `dotnet test --filter "Category!=Desktop"`
   **Then** nowe testy kryteriów 1, 2 i 4 padają na starej logice asercją z komunikatem (nie błędem kompilacji) i przechodzą po zmianie

## Verify

- `dotnet build -c Release`: bez błędów.
- `dotnet test --filter "Category!=Desktop"` raz: zielone. Czerwone testy bez Win32: walidacja configu przyjmuje wpis bez `host` i `app` (na starej logice walidacja zwraca błąd, asercja „brak błędów” pada); `MoonlightCli` buduje argumenty startu bez `stream` i argumenty stopu bez `quit` dla wpisu w trybie aplikacji. Gdy `MoonlightApp` wymaga nowego kształtu (pola `host` i `app` opcjonalne), plan dodaje na bazie minimalny stub kształtu rekordu albo testuje przez JSON `apps.json` i istniejący parser, żeby asercja padała, a nie kompilacja. Plan zapisuje nazwy czerwonych testów i komunikaty asercji.
- Sample `tools/samples/config/apps.json` i schema `apps-config`: test przykładowych configów zielony.
- Sprawdzenie na prawdziwym Moonlight na UM760 (zamknięcie streamu zostawia okno Moonlight na wierzchu): `not-applicable`, powód `live checks off`. Best-effort na bieżącej maszynie i część odbioru epiki.

## Boundaries

- Must not change: tryb strumieniowy wpisu z `host` i `app` (start, stop `quit <host>`, adopcja procesu z poprzedniego startu), `settings.moonlightExe`, polityka Back i wskaźnika wpisu.
- Poza zakresem: wybór hosta i aplikacji w UI MediaStation, pełna integracja hostów Moonlight (initiative-shell-moonlight-settings), zakończenie sesji na hoście przez MediaStation.

## References

- parent — _bmad-output/backlog/backlog.md
- source — src/MediaStation.App/Hosts/Moonlight/MoonlightCli.cs
- source — src/MediaStation.App/Hosts/Moonlight/MoonlightHost.cs
- source — src/MediaStation.Core/Config/AppsConfig.cs
- source — tools/samples/config/apps.json
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-5, AD-10, AD-11, AD-15

## Notes

- Decision: bilet w backlogu, bez epiku, `hitl: false`; budowany przed initiative-shell-moonlight-settings (decyzja użytkownika, 2026-12-03).
- Entry condition: build startuje po tym, jak Winston (`bmad-architecture`) zaktualizuje AD-5, AD-10, AD-11 i AD-15. AD mają rozstrzygnąć (z opisu): kolejność przy przełączaniu aplikacji dla Moonlight bez streamu (AD-5), stop bez `quit <host>` (AD-10), kształt wpisu `moonlight` bez `host` i `app` w rejestrze i configu (AD-11), okno Qt i okno SDL tego samego procesu przy wyborze okna na wierzch (AD-15). Ten refine nie zmienia architektury (auto, 2026-12-03).
- Decision: wpis jest w trybie aplikacji, gdy oba pola `host` i `app` są nieobecne; jedno pole bez drugiego to błąd configu, żeby literówka nie zmieniała po cichu trybu (auto, 2026-12-03).
- Decision: powodzenie startu w trybie aplikacji to okno Qt Moonlight, bo okno SDL powstaje dopiero po wyborze streamu przez użytkownika (auto, 2026-12-03). AD-15 może to doprecyzować.
- Decision: zamknięcie okna streamu nie kończy aplikacji w trybie aplikacji; kończy ją koniec procesu Moonlight (auto, 2026-12-03). Jak Orchestrator odróżnia to od crasha, rozstrzyga AD-10.
- Open question: jak adopcja procesu Moonlight (ticket 10.7, dopasowanie `stream <host> <app>`) traktuje klienta bez argumentów. Rozstrzyga AD-5 albo AD-10 z Winstonem.
- Open question: czy tryb routingu wejścia dla Moonlight w trybie aplikacji (D-pad i OK przepuszczone do aplikacji, AD-8) jest poprawny dla listy hostów Moonlight. Rozstrzyga Winston przy AD-8; ten bilet nie zmienia AD-8. UX nie wymaga zmiany: kafelek i zakładka Gaming zostają.
- Sprawdzenie na prawdziwym Moonlight na UM760: best-effort; w planie `not-applicable`, powód `live checks off`.
