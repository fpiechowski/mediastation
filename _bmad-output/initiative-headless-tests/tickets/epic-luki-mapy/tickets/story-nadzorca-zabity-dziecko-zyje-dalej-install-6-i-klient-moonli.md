---
id: 6
type: story
title: "Nadzorca zabity, dziecko żyje dalej (install#6) i klient Moonlight bez pliku (M3)"
parent: epic-luki-mapy
covers: [R2]
after: [4]
hitl: false
risk: medium
tracker_id: "MED-99"
remote: "nimbalyst://MED-99"
tracker_status: in-progress
---

# Nadzorca zabity, dziecko żyje dalej (install#6) i klient Moonlight bez pliku (M3)

## Description

Zamyka luki `check-install#6` i `check-moonlight-host#M3`. (a) Test z prawdziwymi procesami bez okna: zabicie nadzorcy nie zabija dziecka i nie powoduje restartu (`SuperviseStartInfoTests` sprawdza dziś tylko, że `Kill` kończy dziecko); (b) test korzenia kompozycji z brakującym plikiem klienta Moonlight: wpis `moonlightHostEnabled` z `clientExe` null (`MoonlightHostTests` i `MoonlightFailedStartLoopTests` sprawdzają `clientNotFound`, stan `Failed` i jedno ostrzeżenie na fałszywych). Wpis `moonlightHostEnabled` powstaje w `src/MediaStation.App/CompositionRoot.cs` (`clientExe` z `MoonlightCli.ResolveExecutable`), a `CompositionRoot` nie jest linkowany w testach: ticket może wydzielić pola wpisu do małej funkcji w linkowanym pliku, bez zmiany działania, i testować ją z brakującym plikiem.
Pliki: nowe testy w `tests/`, `.csproj` testów w razie linku, w razie potrzeby `CompositionRoot.cs` i plik funkcji, `tools/coverage-map.json`.

## Requirements

Verify: (1) Dwa nowe testy zielone; test (a) kończy oba procesy w `finally`. (2) Wspólny `verify` ticketów 1 i 3-6.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-luki-mapy/epic-luki-mapy.md
