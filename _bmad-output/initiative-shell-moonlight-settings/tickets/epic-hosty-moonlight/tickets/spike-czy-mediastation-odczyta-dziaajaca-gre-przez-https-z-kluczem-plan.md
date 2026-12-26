---
title: 'Czy MediaStation odczyta działającą grę przez HTTPS z kluczem tylko w pamięci?'
type: chore
ticket: '1'
created: '2026-12-26'
status: built
baseline_revision: 'f82da111fe2597828d5efba3b8314bce19c165dc'
route: full
route_source: pinned
risk: high
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/tickets/spike-czy-mediastation-odczyta-dziaajaca-gre-przez-https-z-kluczem.md
  - tests/MediaStation.App.Tests/adr-supervisor-stand-in-startup-hook.md
warnings: []
deferred:
  - summary: >-
      DW-NEW-3.1-1: test usuwania profilu w użyciu ma własny limit 10 s i padł w pełnym przebiegu testów.
    evidence: |-
      `dotnet test --filter "Category!=Desktop"` na 07af0f54: 1 czerwony z 7517, `the store did not get there in time`. Bilet 3.1 nie zmienia tego testu ani jego kodu.
    location: >-
      tests/MediaStation.Core.Tests/RemovedProfileTests.cs
    severity: medium
  - summary: >-
      AD-29 i ADR o hooku startowym testów nie opisują wyniku spike'a 3.1.
    evidence: |-
      AD-29 mówi, że klucz jest w pamięci na czas połączenia, i trzyma założenie o SChannel; wynik to nazwany kontener CNG, który po awarii leży na dysku. `adr-supervisor-stand-in-startup-hook.md` mówi, że hook woła tylko `SupervisorStandIn.Start`.
    location: >-
      _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29); tests/MediaStation.App.Tests/adr-supervisor-stand-in-startup-hook.md
    severity: low
  - summary: >-
      DW-NEW-3.1-2: odinstalowanie nie usuwa kontenera z kluczem klienta Moonlight.
    evidence: |-
      Osobny przegląd 3.1: po awarii kontener `MediaStation.MoonlightClient` zostaje do następnego startu; odinstalowanie przed tym startem go nie usuwa. Dotyczy stanu po bilecie 3.3.
    location: >-
      `## Notes` biletu 3.1; przyszły kod biletu 3.3
    severity: low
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
- [x] `tests/MediaStation.App.Tests/TransientClientKey.cs` -- dodaj pomocnika: `Create(certPem, keyPem, name)` daje certyfikat z kluczem w nazwanym kontenerze użytkownika, `Dispose` usuwa kontener, `Sweep(name)` usuwa kontener po awarii -- to prototyp, który bilet 3.3 przeniesie do `src/`; komentarz mówi to wprost.
- [x] `tests/MediaStation.App.Tests/LoopbackTlsServer.cs` -- dodaj serwer (`TcpListener` i `SslStream`) z wymaganym certyfikatem klienta, wyborem wersji TLS, zapisem zdarzeń i trybem bez odpowiedzi -- .NET nie ma gotowego serwera bez nowego odwołania. Klucz serwera też wymaga kontenera: użyj `TransientClientKey` z osobną nazwą.
- [x] `tests/MediaStation.App.Tests/TlsClientStandIn.cs` i `StartupHook.cs` -- dodaj rolę klienta, którą włącza `MEDIASTATION_TEST_TLS_CLIENT` z folderem testu; bez zmiennej nic nie robi; proces kończy się sam najpóźniej po 60 s -- test potrzebuje procesu, który może zabić.
- [x] `tests/MediaStation.App.Tests/MoonlightHttpsSpikeTests.cs` -- dodaj po jednym teście na każdy wiersz macierzy -- to dowód kryterium 2.
- [x] `_bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/tickets/spike-czy-mediastation-odczyta-dziaajaca-gre-przez-https-z-kluczem.md` -- uruchom próbę jeszcze raz i dopisz w `## Notes`: tabelę wariantów, decyzję z datą i `(auto)`, przepis dla 3.3 oraz zdanie o próbie u użytkownika (Design Notes) -- to wynik spike'a. Zmień tylko `## Notes`: front matter i inne sekcje zostają.

**Acceptance Criteria:**
- E03-REQ-12 (kryterium 1): Bilet 3.1 shall mieć w `## Notes` tabelę sześciu wariantów z kolumnami: działa w TLS 1.2 i 1.3, co zostaje po `Dispose`, co zostaje po zabiciu procesu.
- E03-REQ-12 (kryterium 2): WHEN biegnie `dotnet test` z filtrem `Category!=Desktop`, projekt testów App shall przejść wszystkie wiersze macierzy.
- E03-REQ-12 (kryterium 3): Bilet 3.1 shall mówić w `## Notes`, jak bilet 3.3 łączy się z komputerem, kiedy usuwa kontener i co robi po awarii.
- E03-REQ-12 (kryterium 4): Bilet 3.1 shall mówić w `## Notes`, że osobna próba u użytkownika nie jest potrzebna, i podać powód.
- INV-8: WHEN testy się skończą, magazyn kluczy użytkownika shall nie mieć kontenera `MediaStation.Test.*`.
- INV-8: Zmiana shall nie dodać do repo klucza, certyfikatu, adresu komputera w sieci ani nazwy komputera.

## Implementation Notes

Etap dev, ran on ALDER (płyta `B760 Pro RS/D4`), 2026-12-26.

- Pliki: cztery nowe w `tests/MediaStation.App.Tests/` (`TransientClientKey.cs`, `LoopbackTlsServer.cs`, `TlsClientStandIn.cs`, `MoonlightHttpsSpikeTests.cs`), zmiana `StartupHook.cs`, `## Notes` biletu 3.1.
- Kolekcja xUnit `TlsSpike` z `DisableParallelization = true`: test zabicia startuje drugi proces exe testów, a `SupervisorKillTests` liczy wszystkie takie procesy.
- Jeden test ponad macierz: `The_same_name_and_certificate_connect_again_after_Dispose` (trzy rundy). Przepis dla 3.3 tworzy kontener od nowa w tym samym procesie, a .NET trzyma poświadczenia TLS dla certyfikatu. Test przeszedł.
- Czytnik żądania w serwerze testowym zgłasza `request` po pierwszym bajcie HTTP, więc wiersz E03-REQ-12 b jest ostrzejszy niż „cały nagłówek”.
- Próba wariantów z etapu planu biegła jeszcze raz (log `%TEMP%\mediastation-briefs\3.1-dev-probe.log`, kod 0, na `f82da111`): wynik zgodny z tabelą, `store` same zera.
- Pełny `dotnet test` na `07af0f54` dał 1 czerwony test spoza biletu: `MediaStation.Core.Tests.RemovedProfileTests.A_profile_in_use_is_deleted_when_the_browser_lets_go` (`DW-NEW-3.1-1`). Stąd zmiana w `deferred-work.md`, której nie ma w oczekiwaniu `git diff --stat`.
- Bramka biegnie po przeglądzie, na końcowym kodzie, i jest też jednym ponownym biegiem po czerwonym teście.

## Plan Change Log

## Review Triage Log

### 2026-12-26 — Review pass
- verdicts: 29 findings — high 0, medium 5, low 22, false 2, maybe-false 0
- findings:
  - `[medium]` `[patch]` blind 1: test trzech rund może przejść przez wznowienie sesji TLS; inne testy tylko z `SslProtocols.None` — serwer testowy domyślnie pozwala wznawiać; poprawka: `AllowTlsResume = false` w `LoopbackTlsServer`. Wersje TLS dla `Dispose`, awarii i pięciu żądań: macierz ich nie wymaga, a kontener nie zależy od wersji TLS.
  - `[medium]` `[patch]` blind 2: ścieżka pary niezgodnej z certyfikatem nie ma testu — dodany test; puste i publiczne PEM idą tą samą gałęzią co klucz EC.
  - `[low]` `[patch]` blind 3: nadpisanie pozostałego kontenera nie ma testu — dodany test `Create` na zajętej nazwie.
  - `[low]` `[patch]` blind 4: reguła jednego właściciela jest tylko tekstem, a sprzątanie przy starcie przed blokadą jednej instancji usunęłoby cudzy klucz — Notes: sprzątanie po blokadzie jednej instancji i bez otwartego połączenia.
  - `[low]` `[patch]` blind 5: `Dispose` ustawia `_disposed` przed `Sweep`, a Notes nie mówią o nieudanym usunięciu — kolejność zmieniona; Notes: błąd sprzątania nie zatrzymuje startu.
  - `[low]` `[patch]` blind 6: po awarii i odinstalowaniu kopia klucza zostaje w magazynie — zdanie w Notes; to część przyjętego ryzyka.
  - `[low]` `[defer]` blind 7: AD-29 i ADR `adr-supervisor-stand-in-startup-hook.md` nie opisują wyniku — intencja zakazuje zmiany architektury; idzie pod `Open` handoffu.
  - `[low]` `[patch]` blind 8: przepis nie mówi o terminie, rozmiarze odpowiedzi, `EnabledSslProtocols` i o `TestWait` w `CreateClient` — zdanie w Notes; termin i limit należą do 3.3.
  - `[low]` `[reject]` blind 9: plan nie ma wyników weryfikacji — dotyczy tylko pliku planu; zapisuje je Finalize.
  - `[low]` `[patch]` blind 10: dowód wariantów odrzuconych jest tylko w `%TEMP%` — Notes dostały budowę każdego wariantu i tekst błędu.
  - `[low]` `[patch]` blind 11: test złego certyfikatu nie sprawdza, że serwer dostał certyfikat klienta — dodana asercja.
  - `[low]` `[patch]` blind 12: test pliku kontenera szuka tylko P — dodane Q i D.
  - `[low]` `[patch]` blind 13: nieudany test zabicia nie pokazuje kodu wyjścia; limit 60 s obejmuje tylko żądanie — kod wyjścia w komunikacie; osobnego limitu procesu nie ma, bo poza żądaniem proces nie czeka.
  - `[low]` `[reject]` blind 14: cała klasa nie biegnie równolegle — koszt ok. 3 s; osobna klasa to przebudowa bez zysku.
  - `[low]` `[patch]` blind 15: blob klucza prywatnego nie jest zerowany — `ZeroMemory` po `CngKey.Create`.
  - `[low]` `[patch]` edge 1: `Stop()` między `accept` a kolejnym `AcceptTcpClientAsync` daje `InvalidOperationException` — filtr wyjątku łapie ten typ (obejmuje `ObjectDisposedException`).
  - `[low]` `[patch]` edge 2: wyjątek `Sweep` w `Dispose` po `_disposed = true` — ta sama zmiana co blind 5.
  - `[medium]` `[patch]` edge 3: przepis sprawdza tylko `401`, więc inna treść bez `currentgame` może dać `none` — Notes: tylko `status_code="200"` z `currentgame` daje odpowiedź.
  - `[medium]` `[patch]` verification 1: test ponownego połączenia może przejść bez użycia nowego klucza — ta sama zmiana co blind 1.
  - `[medium]` `[patch]` verification 2: brak testu sprzątania pary niezgodnej — ta sama zmiana co blind 2.
  - `[low]` `[patch]` verification 3: brak testu `OverwriteExistingKey` — ta sama zmiana co blind 3.
  - `[low]` `[patch]` intent a: porównania wariantów nie ma w repo — zgodnie z planem test ma tylko wybrany wariant; Notes dostały budowę wariantów (jak blind 10).
  - `[low]` `[reject]` intent b: przepis mówi więcej niż testy — to reguły dla 3.3, które 3.3 buduje i sprawdza; para niezgodna ma już test.
  - `[low]` `[patch]` intent c: pomiar jest z ALDER, nie z UM760 — zdanie w Notes.
  - `[low]` `[patch]` intent d: komentarz `NewPair` mówi, jak Moonlight przechowuje parę, a tego nikt nie zmierzył — komentarz poprawiony.
  - `[low]` `[defer]` intent e: klucz po awarii leży na dysku, a AD-29 mówi „na czas połączenia” — jak blind 7.
  - `[low]` `[reject]` intent f: brak wyniku `certutil` w Implementation Notes — dotyczy tylko pliku planu.
  - `[false]` `[reject]` intent g: nazwa `ALDER` w repo łamie INV-8 — kryterium mówi o komputerach w sieci, a `AGENTS.md` wymaga nazwy maszyny w planie i biletach.
  - `[false]` `[reject]` intent h: dodatki ponad intencję (wpis DW, jeden test, kolekcja) — żaden nie jest wadą; wszystkie są w Implementation Notes.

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

Status: built

Etap dev, ran on ALDER (płyta `B760 Pro RS/D4`), 2026-12-26.

**Zmiana.** SChannel nie przyjmuje klucza klienta, który jest tylko w pamięci. Spike zostawia wariant z nazwanym kontenerem CNG i testy L1 na loopbacku. `## Notes` biletu 3.1 ma tabelę wariantów, decyzję `(auto)`, przepis dla biletu 3.3 i zdanie o próbie u użytkownika.

**Pliki:**
- `tests/MediaStation.App.Tests/TransientClientKey.cs` -- prototyp: klucz w nazwanym kontenerze, usunięcie i sprzątanie po nazwie.
- `tests/MediaStation.App.Tests/LoopbackTlsServer.cs` -- serwer testowy z wymaganym certyfikatem klienta, bez wznawiania sesji.
- `tests/MediaStation.App.Tests/TlsClientStandIn.cs` -- klient HTTPS i rola procesu, który test zabija.
- `tests/MediaStation.App.Tests/MoonlightHttpsSpikeTests.cs` -- 19 przypadków testowych; każdy wiersz macierzy ma test.
- `tests/MediaStation.App.Tests/StartupHook.cs` -- hook włącza też rolę klienta.
- bilet 3.1 -- wynik spike'a w `## Notes`.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- wpis `DW-NEW-3.1-1`.

**Przegląd** (thorough, 4 soczewki, 29 uwag; wiersze w `## Review Triage Log`):
- Poprawione: 16 wpisów, w tym medium 3 (wznowienie sesji TLS w teście ponownego połączenia; para niezgodna bez testu; reguła odpowiedzi tylko dla `status_code` 200) i low 13.
- Odłożone: `DW-NEW-3.1-1` (medium, test spoza biletu) oraz AD-29 i ADR o hooku (low).
- Odrzucone: brak wyników weryfikacji w planie i brak wyniku `certutil` (tylko plik planu); klasa testów nie biegnie równolegle (koszt ok. 3 s, podział bez zysku); przepis mówi więcej niż testy (to reguły dla 3.3, które 3.3 buduje i sprawdza); nazwa `ALDER` w repo (fałsz: kryterium mówi o komputerach w sieci, a `AGENTS.md` wymaga nazwy maszyny); dodatki ponad intencję (fałsz: żaden nie jest wadą).

**Osobny przegląd:** `followup_review_recommended: true`, bo przegląd poprawił trzy wpisy medium. Niesprawdzone zachowania zmienionego kodu: `TransientClientKey.Dispose`, gdy `Sweep` rzuca wyjątek (ponowne `Dispose` próbuje znowu), i `LoopbackTlsServer`, gdy `Stop` przychodzi między dwoma `accept`. Żaden test ich nie uruchamia.

**Weryfikacja:**

| Polecenie | Kod wyjścia | Commit | Wynik |
| --- | --- | --- | --- |
| `dotnet run --project $env:TEMP\mediastation-briefs\3.1-plan-probe\probe.csproj` | 0 | `f82da111` | zgodny z tabelą; `store` same zera (`3.1-dev-probe.log`) |
| `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~MoonlightHttpsSpikeTests&Category!=Desktop"` | 0 | `6ba8a92a` | 19 z 19 (`3.1-dev-test-3.log`) |
| `dotnet test --filter "Category!=Desktop"` | 0 | `6ba8a92a` | 7519 z 7519 (`3.1-dev-test-4.log`) |
| `certutil -user -key -csp "Microsoft Software Key Storage Provider" \| Select-String 'MediaStation'` | 0 | `6ba8a92a` | brak linii, po testach i po bramce |
| `git diff --stat 5dafeba86acd77acb67f160f6fe3d1cc958dffe8` | 0 | `6ba8a92a` | testy App, bilet, plan i `deferred-work.md`; nic w `src/` |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1` | nie zapisany | `6ba8a92a` | ostatnia linia `GATE PASS`; kroki razem 2301.9 s (`3.1-dev-gate-1.log`) |

Logi leżą w `%TEMP%\mediastation-briefs\`. Pierwszy pełny przebieg (`3.1-dev-test-2.log`, `07af0f54`) miał jeden czerwony test: `RemovedProfileTests.A_profile_in_use_is_deleted_when_the_browser_lets_go`.

**Bramka i restart.** ALDER uruchomił się ponownie o 13:48:49, a sesja etapu się przerwała. Dlatego kod wyjścia bramki nie jest zapisany. Sama bramka skończyła się wcześniej: log ma `GATE PASS`, `DOTNET passed=7519 failed=0` i czas 13:48:32, a logi kroków w `3.1-gate\` są z tego biegu. Etap nie uruchomił jej drugi raz, choć Ticket Lead o to prosił z założeniem, że log jest ucięty.

**Live:** `not-applicable`, powód `live checks off`.

**Ryzyka.** Pomiar jest tylko z Windows na ALDER. Po awarii klucz leży w magazynie użytkownika do następnego sprzątania. Odpowiedź prawdziwego Vibepollo sprawdzi akceptacja epiki na UM760.

## Independent review

Osobna sesja `bmad-review`, ran on ALDER (płyta `B760 Pro RS/D4`), 2026-12-26. Baza `5dafeba8`, przejrzany kod do `497088a4`. Soczewki: adversarial (18), edge-case-hunter (11), verification-gap (3). Razem 32 znaleziska: patch 23, defer 1, reject 8.

**Patch** (`cd6f7bbc` kod i testy, `8d0d6b92` Notes i DW):
- adversarial 2, edge 3: `Create` nadpisywał, a potem usuwał dobry kontener, gdy nowa para była niezgodna -- kod porównuje klucz publiczny przed `CngKey.Create`; test `A_key_that_does_not_fit_the_certificate_leaves_the_container_that_has_the_name`.
- adversarial 3, edge 11, verification 2: nic nie chroniło cudzych kontenerów -- `Create` i `Sweep` przyjmują tylko nazwę z przedrostkiem `MediaStation.`; test przedrostka i asercja, że sąsiedni kontener zostaje po sprzątaniu.
- adversarial 4, edge 1, verification 1: `Dispose`, gdy `Sweep` rzuca wyjątek -- test trzyma plik kontenera otwarty: pierwsze `Dispose` rzuca `CryptographicException`, następne usuwa kontener. Notes: bilet 3.3 łapie ten wyjątek i nie zmienia wyniku odczytu.
- adversarial 1, edge 2: stary obiekt usuwa klucz nowego obiektu o tej samej nazwie -- reguła w komentarzu klasy i w Notes; wspólnego właściciela buduje bilet 3.3.
- adversarial 5, edge 5: wyścig między `Exists` a `Delete` w `Sweep` -- brak kontenera po wyjątku nie jest błędem. Test nie wymusza tego wyścigu.
- adversarial 6, edge 6, verification 3: blob klucza nie był zerowany po błędzie -- `finally`; komentarz mówi, że `CngProperty` i tekst PEM mają swoje kopie.
- edge 4: błąd `Delete` w `catch` zastępował pierwszy błąd -- pierwszy błąd zostaje.
- adversarial 8: ponowne połączenie sprawdzono tylko bez wznawiania sesji -- test biegnie w TLS 1.2 i 1.3, z `AllowTlsResume` i bez.
- adversarial 9: brak testu anulowania -- test `A_cancelled_request_leaves_no_container_and_the_next_one_connects`.
- adversarial 10, edge 10: `LoopbackTlsServer.DisposeAsync` czekał bez limitu i po wyjątku nie sprzątał -- `HangGuard` i `finally`; test 50 rund zatrzymuje serwer zaraz po dwóch połączeniach. Test nie wymusza chwili między dwoma `accept`.
- adversarial 13, edge 9: błąd `Sweep` w teście zabicia zostawiał folder z `client.key` -- `finally`.
- adversarial 18: zapas ukrywa błąd HTTPS na UM760 -- zdanie w Notes: akceptacja sprawdza w logu, że wartość przyszła z HTTPS.

**Defer:**
- adversarial 16: odinstalowanie nie usuwa kontenera po awarii -- `DW-NEW-3.1-2` (low, backlog).

**Reject:**
- adversarial 7, edge 7: błąd CNG w `PrivateBlob` też daje `null` -- przepis kończy oba przypadki tym samym zapasem; osobny kod do logu wybiera bilet 3.3.
- adversarial 11: wyjątki serwera testowego widać dopiero w `DisposeAsync` -- wyjątek i tak robi test czerwonym, a zdarzenia mówią, dokąd doszło połączenie.
- adversarial 12, edge 8: przerwany bieg testów zostawia kontenery z losową nazwą -- klucze są sztuczne, a intencja zakazuje przeglądania kluczy użytkownika.
- adversarial 14: proces potomny nie podaje przyczyny błędu -- komunikat testu ma kod wyjścia i zdarzenia serwera.
- adversarial 15: brak testu wariantów odrzuconych -- świadoma decyzja w Design Notes; próba wariantów dała teraz ten sam wynik.
- adversarial 17: `CreateClient` bierze limit czasu z kodu testów -- Notes mówią to wprost, a termin i limit rozmiaru ustala bilet 3.3.

**Weryfikacja** (kod na `8d0d6b92`; po niej zmienił się tylko ten plan; logi w `%TEMP%\mediastation-briefs\`):

| Polecenie | Kod wyjścia | Wynik |
| --- | --- | --- |
| próba wariantów (`3.1-plan-probe`) | 0 | zgodna z tabelą; `store` same zera (`3.1-review-probe.log`) |
| `dotnet test tests/MediaStation.App.Tests --filter "FullyQualifiedName~MoonlightHttpsSpikeTests&Category!=Desktop"` | 0 | 27 z 27 (`3.1-review-test-2.log`; bieg przed commitem, na tym samym kodzie) |
| `pwsh -NoProfile -File tools/run-gates.ps1 -Ref 3.1-review` | 0 | `GATE PASS`; `DOTNET passed=7527 failed=0 skipped=0 desktopExcluded=110`; kroki razem 2232.6 s (`3.1-review-gate-1.log`) |
| `run-gates.ps1 -SelfTest` w `powershell` | 0 | `SELFTEST PASS (55 cases)` (`3.1-review-selftest-ps5.log`) |
| `run-gates.ps1 -SelfTest` w `pwsh` | 0 | `SELFTEST PASS (55 cases)` (`3.1-review-selftest-ps7.log`) |
| `certutil -user -key` po testach i bramce | 0 | brak kontenera `MediaStation` |

Pełny `dotnet test --filter "Category!=Desktop"` nie biegł osobno: jest krokiem bramki. Czerwonych testów nie było. Punkty żywe: `not-applicable`, powód `live checks off`.
