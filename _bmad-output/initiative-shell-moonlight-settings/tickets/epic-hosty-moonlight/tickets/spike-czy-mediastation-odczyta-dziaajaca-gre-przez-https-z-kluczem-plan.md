---
title: 'Czy MediaStation odczyta działającą grę przez HTTPS z kluczem tylko w pamięci?'
type: chore
ticket: '1'
created: '2026-12-26'
status: in-progress
baseline_revision: 'f82da111fe2597828d5efba3b8314bce19c165dc'
route: full
route_source: pinned
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/tickets/spike-czy-mediastation-odczyta-dziaajaca-gre-przez-https-z-kluczem.md
  - tests/MediaStation.App.Tests/adr-supervisor-stand-in-startup-hook.md
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E03-REQ-12, INV-8

**Problem:** Na Vibepollo tylko `GET /serverinfo` przez HTTPS z certyfikatem klienta mówi, która gra działa. Nie wiadomo, czy SChannel przyjmie klucz klienta bez zapisu na stałe i co zostaje po awarii.

**Approach:** Spike porównuje warianty klucza na sztucznych danych i zostawia w repo test z wybranym wariantem. Wynik, decyzja `(auto)` i przepis dla biletu 3.3 trafiają do `## Notes` biletu 3.1.

## Boundaries & Constraints

**Always:**
- INV-8. Dane są sztuczne: test tworzy parę kluczy w czasie biegu. Repo nie dostaje żadnego pliku PEM, PFX ani klucza.
- Serwer słucha na `127.0.0.1`, na porcie 0. Testy należą do L1: bez cechy `Desktop`, bez okna i bez procesu po końcu testu.
- Każdy test ma własną nazwę kontenera, `MediaStation.Test.<guid>`, i usuwa kontener w `finally`. Kod usuwa tylko kontener o nazwie, którą sam utworzył. Nie przegląda i nie usuwa innych kluczy użytkownika.
- `hitl` i `live_run` zostają `false`.

**Never:**
- Kod w `src/`. Odczyt magazynu Moonlight, zmianę `IMoonlightCatalog`, termin 5 s i zapas HTTP buduje bilet 3.3. Czytnik magazynu buduje bilet 3.10.
- Połączenie z komputerem w sieci, uruchomienie Moonlight, aplikacji, sondy albo live checku.
- Nowy pakiet NuGet, także własny TLS (np. BouncyCastle).
- Zmiana architektury, UX, epiki i innych biletów. Potrzebna zmiana idzie do handoffu pod `Open`.
- Zapis certyfikatu do magazynu `My`, `CA` albo `Root`. Klucz maszynowy (`MachineKeySet`).

## I/O & Edge-Case Matrix

Wiersze E03-REQ-12 a, b i c biegną osobno dla TLS 1.2 i TLS 1.3.

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E03-REQ-12 a | Wybrany wariant działa | Klucz RSA 2048 i 4096 w nazwanym kontenerze; serwer wymaga certyfikatu klienta | Klient dostaje treść z `currentgame` 7; serwer widział dokładnie ten certyfikat klienta | — |
| E03-REQ-12 b | Zły certyfikat serwera | Serwer ma inny certyfikat z tą samą nazwą `CN` | Połączenie kończy się błędem; serwer nie dostał żadnego żądania HTTP | `HttpRequestException` z `AuthenticationException` w środku; kontener znika |
| E03-REQ-12 c | Bez certyfikatu klienta | Klient nie podaje certyfikatu | Serwer odrzuca połączenie; to dowodzi, że serwer testowy go wymaga | `HttpRequestException` |
| INV-8 a | Zwykły koniec | Po `Dispose` klucza | Kontenera o tej nazwie nie ma; certyfikatu klienta nie ma w `My`, `CA` i `Root` użytkownika | — |
| INV-8 b | Plik kontenera | Kontener istnieje | Plik nie ma jawnej liczby pierwszej P klucza (w obu kolejnościach bajtów); `ExportPolicy` to `None` | — |
| INV-8 c | Zabity proces | Proces potomny czeka na odpowiedź serwera; test go zabija | Kontener zostaje; sprzątanie po nazwie usuwa go; nowe połączenie z tą samą nazwą działa | Sprzątanie bez kontenera nic nie robi i nie rzuca |
| E03-REQ-12 d | Kilka połączeń naraz | Pięć żądań na jednym kontenerze | Pięć poprawnych odpowiedzi | — |
| E03-REQ-12 e | Format klucza | PEM `BEGIN PRIVATE KEY` i `BEGIN RSA PRIVATE KEY` | Oba dają działający klucz | Klucz inny niż RSA daje `null`, bez kontenera i bez wyjątku |

</intent-contract>

## Code Map

- `tests/MediaStation.App.Tests/StartupHook.cs` -- `Initialize()` woła dziś tylko `SupervisorStandIn.Start()`. Tu dochodzi druga rola. Hook biegnie przed punktem wejścia, więc runner testów nie startuje w procesie roli.
- `tests/MediaStation.App.Tests/SupervisorStandIn.cs` -- wzór roli: zmienna środowiska z folderem, limit życia procesu, `Environment.Exit`. Stała `StartupHooksVariable`. Bez zmian.
- `tests/MediaStation.App.Tests/SupervisorKillTests.cs` -- wzór startu exe testów (`CreateNoWindow`, `DOTNET_STARTUP_HOOKS`) i zabicia procesu. Bez zmian.
- `tests/MediaStation.Core.Tests/TestWait.cs` -- `UntilAsync` i `HangGuard` (30 s). Jest już dołączony do projektu testów App.
- `tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj` -- nowe pliki `.cs` wchodzą same; plik się nie zmienia. Projekt WPF nie ma `System.IO` w domyślnych `using`.
- `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/tickets/spike-czy-mediastation-odczyta-dziaajaca-gre-przez-https-z-kluczem.md` -- `## Notes` to miejsce wyniku; bilet 3.3 wskazuje je w `References`.
- `%TEMP%\mediastation-briefs\3.1-plan-probe\` (`probe.csproj`, `Program.cs`) -- kod próby z etapu planu, poza repo. Źródło do przeniesienia: budowa kontenera (`Load`, gałąź `default`), klient, serwer.

## Tasks & Acceptance

**Execution:**
- [ ] `tests/MediaStation.App.Tests/TransientClientKey.cs` -- dodaj pomocnika: `Create(certPem, keyPem, name)` daje certyfikat z kluczem w nazwanym kontenerze użytkownika, `Dispose` usuwa kontener, `Sweep(name)` usuwa kontener po awarii -- to prototyp, który bilet 3.3 przeniesie do `src/`; komentarz mówi to wprost.
- [ ] `tests/MediaStation.App.Tests/LoopbackTlsServer.cs` -- dodaj serwer (`TcpListener` i `SslStream`) z wymaganym certyfikatem klienta, wyborem wersji TLS, zapisem zdarzeń i trybem bez odpowiedzi -- .NET nie ma gotowego serwera bez nowego odwołania. Klucz serwera też wymaga kontenera: użyj `TransientClientKey` z osobną nazwą.
- [ ] `tests/MediaStation.App.Tests/TlsClientStandIn.cs` i `StartupHook.cs` -- dodaj rolę klienta, którą włącza `MEDIASTATION_TEST_TLS_CLIENT` z folderem testu; bez zmiennej nic nie robi; proces kończy się sam najpóźniej po 60 s -- test potrzebuje procesu, który może zabić.
- [ ] `tests/MediaStation.App.Tests/MoonlightHttpsSpikeTests.cs` -- dodaj po jednym teście na każdy wiersz macierzy -- to dowód kryterium 2.
- [ ] `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/tickets/spike-czy-mediastation-odczyta-dziaajaca-gre-przez-https-z-kluczem.md` -- uruchom próbę jeszcze raz i dopisz w `## Notes`: tabelę wariantów, decyzję z datą i `(auto)`, przepis dla 3.3 oraz zdanie o próbie u użytkownika (Design Notes) -- to wynik spike'a. Zmień tylko `## Notes`: front matter i inne sekcje zostają.

**Acceptance Criteria:**
- E03-REQ-12 (kryterium 1): Bilet 3.1 shall mieć w `## Notes` tabelę sześciu wariantów z kolumnami: działa w TLS 1.2 i 1.3, co zostaje po `Dispose`, co zostaje po zabiciu procesu.
- E03-REQ-12 (kryterium 2): WHEN biegnie `dotnet test` z filtrem `Category!=Desktop`, projekt testów App shall przejść wszystkie wiersze macierzy.
- E03-REQ-12 (kryterium 3): Bilet 3.1 shall mówić w `## Notes`, jak bilet 3.3 łączy się z komputerem, kiedy usuwa kontener i co robi po awarii.
- E03-REQ-12 (kryterium 4): Bilet 3.1 shall mówić w `## Notes`, że osobna próba u użytkownika nie jest potrzebna, i podać powód.
- INV-8: WHEN testy się skończą, magazyn kluczy użytkownika shall nie mieć kontenera `MediaStation.Test.*`.
- INV-8: Zmiana shall nie dodać do repo klucza, certyfikatu, adresu komputera w sieci ani nazwy komputera.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

**Wynik próby** (2026-12-26, ran on ALDER, płyta `B760 Pro RS/D4`, Windows `10.0.26300`, SDK `10.0.402`; dane sztuczne, RSA 2048):

| Wariant | TLS 1.2 i 1.3 | Po `Dispose` | Po zabiciu procesu |
| --- | --- | --- | --- |
| bez certyfikatu klienta (kontrola) | nie, serwer odrzuca | — | — |
| klucz efemeryczny z PEM | nie, `0x8009030D` | nic | nie sprawdzono, bo nie działa |
| PFX z `EphemeralKeySet` | nie, `0x8009030D` | nic | nie sprawdzono, bo nie działa |
| PFX bez `PersistKeySet` | tak | nic | plik klucza z losową nazwą |
| PFX z `PersistKeySet` | tak | plik klucza | plik klucza |
| nazwany kontener CNG | tak | nic, po `CngKey.Delete` | plik klucza ze znaną nazwą |

- Czas nazwanego kontenera z całym żądaniem: 8 ms. Plik leży w `%APPDATA%\Microsoft\Crypto\Keys`. Nie ma w nim jawnej liczby P.
- Przy złym certyfikacie serwer dostaje certyfikat klienta (część jawną), bo .NET sprawdza serwer po uzgodnieniu TLS. Żądania HTTP i klucza nie dostaje.
- Próba nie zostawiła kontenera ani certyfikatu w `My`, `CA` i `Root`.

**Decyzja (auto), 2026-12-26:** klucz tylko w pamięci nie działa w SChannel. Droga HTTPS zostaje z nazwanym kontenerem CNG. AD-29 dopuszcza magazyn kluczy użytkownika na czas połączenia. Stała nazwa wygrywa z PFX bez `PersistKeySet`, bo po awarii program znajduje swój kontener po nazwie, bez przeglądania cudzych kluczy.

**Budowa kontenera:** `RSACng` czyta PEM (`ImportFromPem`) i daje blob `RSAFULLPRIVATEBLOB`. `CngKey.Create` dostaje ten blob jako `CngProperty`, dostawcę `MicrosoftSoftwareKeyStorageProvider`, `ExportPolicy = None` i `OverwriteExistingKey`. Potem `CopyWithPrivateKey` łączy klucz z certyfikatem.

**Przepis dla biletu 3.3** (przepisz do Notes):
1. Jedna stała nazwa kontenera w produkcie, np. `MediaStation.MoonlightClient`. Moonlight ma jedną parę klienta dla wszystkich komputerów.
2. Kontener ma jednego właściciela. Usuwa go dopiero koniec ostatniego połączenia, bo runda i „Sprawdź ponownie” mogą biec naraz. Usunięcie jest w `finally`, także po terminie i anulowaniu.
3. Sprzątanie po nazwie biegnie przy starcie aplikacji i przed utworzeniem kontenera. Po awarii klucz leży na dysku do następnego startu. To przyjęte ryzyko: plik chroni Windows, a ten sam klucz leży już w magazynie Moonlight u tego samego użytkownika.
4. `SocketsHttpHandler`: bez proxy, bez przekierowań, bez trzymania połączeń, certyfikat klienta z `LocalCertificateSelectionCallback`. `RemoteCertificateValidationCallback` porównuje cały DER z `srvcert`. `CertificateChainPolicy` ma `DisableCertificateDownloads` i `NoCheck`, żeby budowa łańcucha nie szła do sieci.
5. Klucz inny niż RSA, brak klucza i błąd magazynu kończą odczyt HTTPS. Dalej działa zapas z biletu 3.3: wartość z HTTP, a gdy ona nie rozstrzyga, `unknown`. Moonlight 6.1.0 i 6.2.0 tworzy RSA 2048, a `master` RSA 4096 (źródła, odczyt 2026-12-26). EC wymaga zmiennej środowiska.
6. Sunshine odpowiada niesparowanemu klientowi po udanym TLS treścią z `status_code="401"` w elemencie `root`. Adapter sprawdza ten atrybut i przechodzi na ten sam zapas; brak `currentgame` w tej treści nie znaczy `none` (źródło Sunshine, odczyt 2026-12-26; Vibepollo nie sprawdzono).
7. Log dostaje tylko kod. Tekst `HttpRequestException` może mieć adres komputera.

**Próba u użytkownika (kryterium 4):** nie jest potrzebna. Wariant klucza zależy od Windows, a nie od hosta. Odpowiedź prawdziwego Vibepollo sprawdza akceptacja epiki na UM760, po biletach 3.3 i 3.10. Nieudany odczyt HTTPS uruchamia zapas i niczego nie psuje. Osobny skrypt musiałby czytać prawdziwy klucz bez zysku dla decyzji.

**Bez testu wariantów odrzuconych:** ich zachowanie należy do Windows. Test, że SChannel odrzuca klucz efemeryczny, zrobiłby czerwoną bramkę po aktualizacji Windows bez wady w kodzie. Dowodem jest tabela.

**Kolejność w teście zabicia:** serwer zgłasza przyjęte żądanie, test sprawdza kontener, zabija proces bez drzewa, czeka na jego koniec, sprawdza kontener, sprząta i łączy się ponownie. Test czeka na fakty przez `TestWait`, a nie na stały czas.

## Verification

**Commands:**
- `dotnet run --project $env:TEMP\mediastation-briefs\3.1-plan-probe\probe.csproj` -- expected: wynik zgodny z tabelą wyżej, linie `store` z samymi zerami. Gdy folderu już nie ma, użyj tabeli z tego planu i podaj jej datę.
- `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~MoonlightHttpsSpikeTests&Category!=Desktop"` -- expected: 0 błędów, każdy wiersz macierzy ma test.
- `dotnet test --filter "Category!=Desktop"` -- expected: 0 błędów; całe wyjście w `%TEMP%\mediastation-briefs\3.1-dev-test-<k>.log`.
- `certutil -user -key -csp "Microsoft Software Key Storage Provider" | Select-String 'MediaStation'` po testach -- expected: brak linii.
- `git diff --stat 5dafeba86acd77acb67f160f6fe3d1cc958dffe8` -- expected: tylko pliki w `tests/MediaStation.App.Tests/`, bilet 3.1 i ten plan; brak plików w `src/`.
- `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1`, w tle, z limitem co najmniej 60 min -- expected: ostatnia linia `GATE PASS`.

**Live (not-applicable: live checks off):**
- Odczyt działającej gry z prawdziwego Vibepollo przez HTTPS: `not-applicable`, powód `live checks off`; należy do akceptacji epiki na UM760.

## Auto Run Result

Status: ready-for-dev

Etap planu, ran on ALDER, 2026-12-26. Baza `5dafeba86acd77acb67f160f6fe3d1cc958dffe8` jest w gałęzi. Próba wariantów biegła poza repo, na danych sztucznych. W repo zmienił się tylko ten plan. Testy repo i bramka nie biegły w tym etapie.
