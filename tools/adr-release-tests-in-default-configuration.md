# `release.yml` testuje przez bramkę w konfiguracji domyślnej (Debug), a `tools/package.ps1` publikuje `Release`

Status: przyjęta 2026-12-03 (auto), Winston, po epic-bramka-i-ci (retro, „Decision records” i D7); ran on ALDER. Wiąże AD-13 („release”) i AD-20 („Konfiguracja”, „Bundle shella w bramce”) w `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`.

Przed epic-bramka-i-ci `release.yml` miał własny krok `dotnet test` z `-c Release` tylko dla `MediaStation.Core.Tests`. Ticket 2.9 (plan, Design Notes; commit `94dfe47`) zastąpił kroki testów jednym wywołaniem `./tools/run-gates.ps1 -Ref release`, tak jak w `ci.yml` i w `merge_checks`. Bramka buduje i testuje w konfiguracji domyślnej (Debug), a `tools/package.ps1` publikuje `Release`. Wydanie testuje więc inną konfigurację niż ta, którą wysyła.

Decyzja: przyjąć to. Jeden zestaw bramki we wszystkich trzech miejscach jest ważniejszy niż test samej konfiguracji `Release`: wydanie biegnie teraz także testy App bez cechy `Desktop` (DW-381), czego stary krok nie robił. Błąd kompilacji `Release` nadal zatrzymuje wydanie, bo `package.ps1` buduje `Release` przed `gh release create`.

Różnice między konfiguracjami dziś, poza optymalizacją kodu (`Optimize`):

- źródło shella: właściwość `MediaStationShellFromDevServer` w `MediaStation.App.csproj` i symbol `SHELL_DEV_SERVER` w `ShellOrigin.cs` i `ShellWindow.xaml.cs` (Debug ładuje shell z serwera Vite, AD-13 „Środowiska”). Testy bramki nie sprawdzają źródła shella;
- bundle shella: cel `BuildWeb` w Debug robi tylko `typecheck`, a `vite build shell` (`npm run build:shell`) tylko poza Debug. Bramka dostaje więc osobny krok `npm-build-shell`; do niego błąd bundla shella wychodzi dopiero w kroku Package po tagu.

Reguła: nowe miejsce zależne od konfiguracji idzie przez architekturę i dostaje test w obu konfiguracjach albo zapis, dlaczego nie. Takie miejsce to każde z: `#if` na symbolu zależnym od `Configuration` (`DEBUG`, `SHELL_DEV_SERVER`), `[Conditional]`, `Debug.*`, warunek MSBuild na `Configuration` albo na właściwości od niej zależnej, `import.meta.env.*`, `process.env.NODE_ENV`. Strażnik L0 z zamkniętą listą dzisiejszych miejsc pilnuje tej reguły; dziś go nie ma, a krok i strażnik to jeden ticket do umieszczenia przez Initiative Leada.

Odrzucone: drugi bieg bramki w `Release` (podwaja czas joba, który ma limit 60 min, DW-410) i parametr `-Configuration` bramki (workflowy wołają ją tylko z `-Ref`; pilnują tego `CiWorkflowTests` i `ReleaseWorkflowTests`). Dowód: `release.yml` (krok „Run the gate”), `run-gates.ps1` (`$stepTable`, krok `dotnet-test` bez `-c`), wiersz `gate-extra-switch` w `ReleaseWorkflowTests`, `MediaStation.App.csproj` (`MediaStationShellFromDevServer`, `SHELL_DEV_SERVER`, cel `BuildWeb`).
