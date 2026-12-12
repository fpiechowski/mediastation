---
id: 4
type: story
title: "Prawdziwy proces potomny: ProcessExited i usunięcie __COMPAT_LAYER"
parent: epic-luki-mapy
covers: [R2]
after: [3]
hitl: false
risk: medium
tracker_id: "MED-97"
remote: "nimbalyst://MED-97"
tracker_status: in-progress
---

# Prawdziwy proces potomny: ProcessExited i usunięcie __COMPAT_LAYER

## Description

Zamyka luki `check-browserhost-restart#P7` i `check-browserhost-errors#A` testami z prawdziwym procesem potomnym bez okna (np. `cmd.exe /c` albo mały pomocnik testowy .NET): (a) host widzi zakończenie zabitego dziecka przez obserwatora procesu (`ProcessExited`), a nie przez fałszywe zakończenie; (b) proces potomny uruchomiony ze zmienną `__COMPAT_LAYER` nie dostaje jej od uruchamiacza przeglądarki (test czyta środowisko dziecka). Żywy Edge pod `DetectorsAppHealth` zostaje `live-only` z powodem AD-18, jeśli pozycja go obejmuje. Uruchamiacz to `ProcessBrowserLauncher` w `src/MediaStation.App/Hosts/Browser/BrowserProcess.cs`; ten plik nie jest dziś linkowany w testach. Test, który ustawia zmienną środowiska własnego procesu, nie może biec równolegle z testami, które ją czytają (albo przywraca ją w `finally` w osobnej kolekcji xUnit).
Pliki: nowy plik testów, `.csproj` projektu testów (link do źródła), `tools/coverage-map.json`.

## Requirements

Verify: (1) Dwa nowe testy zielone; test (b) czerwony, gdy uruchamiacz nie usuwa zmiennej (przypadek ujemny). (2) Test bez okna: `dotnet test --filter "Category!=Desktop"` nie otwiera okna ani procesu poza dzieckiem testu, które test kończy w `finally`. (3) Wspólny `verify` ticketów 1 i 3-6.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
