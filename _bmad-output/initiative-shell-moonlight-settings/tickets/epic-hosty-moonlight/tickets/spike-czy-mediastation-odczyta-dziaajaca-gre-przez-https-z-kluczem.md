---
id: 1
type: spike
title: "Czy MediaStation odczyta działającą grę przez HTTPS z kluczem tylko w pamięci?"
parent: epic-hosty-moonlight
covers: [E03-REQ-12]
invariants: [INV-8]
after: []
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-205"
remote: "nimbalyst://MED-205"
tracker_status: in-progress
---

# Czy MediaStation odczyta działającą grę przez HTTPS z kluczem tylko w pamięci?

## Description

Pytanie: czy .NET na Windows (SChannel) zrobi `GET /serverinfo` przez HTTPS z certyfikatem i kluczem klienta, które są tylko w pamięci? Od odpowiedzi zależy bilet 3.3, a przez niego chip „W grze” na Vibepollo i ocena końca gry (AD-30).

## Approach

1. Wygeneruj sztuczną parę klienta i certyfikat serwera w formacie PEM.
2. Postaw w teście serwer HTTPS na loopbacku, który wymaga certyfikatu klienta.
3. Porównaj warianty: klucz efemeryczny, `PersistKeySet` wyłączony, chwilowy kontener w magazynie użytkownika.
4. Sprawdź magazyn kluczy przed, po i po zabiciu procesu w trakcie połączenia.
5. Zapisz wybrany wariant albo „nie da się” w Notes tego biletu. Czas: jedna sesja.

## Acceptance Criteria

1. **Porównanie:** tabela wariantów: działa, co zostaje po sobie, co zostaje po awarii.
   Verify: tabela w Notes tego biletu.
2. **Prototyp:** gdy któryś wariant działa, łączy się z serwerem testowym i odrzuca zły certyfikat serwera; gdy żaden, Notes mają dowód z każdej próby.
   Verify: test w repo, w projekcie testów App, bez `Desktop`, albo zapis prób w Notes.
3. **Decyzja:** Notes mówią, jak bilet 3.3 łączy się i sprząta, albo że droga HTTPS odpada.
   Verify: Notes tego biletu z datą i `(auto)`.
4. **Próba u użytkownika:** instrukcja dla użytkownika, jeśli coś da się sprawdzić tylko na prawdziwym Vibepollo.
   Verify: instrukcja w folderze epiki albo zdanie w Notes, że nie jest potrzebna.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Odczyt przez HTTPS”, AD-30, AD-18 L1)

## Notes

- Spike pracuje tylko na danych testowych. Nie czyta magazynu Moonlight i nie łączy się z komputerem w sieci. Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Właścicielem zatwierdzenia jest sesja Epic Lead (auto). Cofnięcie czytania klucza należy do autora.

### Wynik spike'a

Próba: 2026-12-26, ran on ALDER (płyta `B760 Pro RS/D4`, Windows `10.0.26300`, SDK `10.0.402`), dane sztuczne, RSA 2048, serwer na loopbacku.

| Wariant | Działa w TLS 1.2 i 1.3 | Co zostaje po `Dispose` | Co zostaje po zabiciu procesu |
| --- | --- | --- | --- |
| bez certyfikatu klienta (kontrola) | nie, serwer odrzuca | nic (nie ma klucza) | nie sprawdzono, bo nie działa |
| klucz efemeryczny z PEM | nie, `0x8009030D` | nic | nie sprawdzono, bo nie działa |
| PFX z `EphemeralKeySet` | nie, `0x8009030D` | nic | nie sprawdzono, bo nie działa |
| PFX bez `PersistKeySet` | tak | nic | plik klucza z losową nazwą |
| PFX z `PersistKeySet` | tak | plik klucza | plik klucza |
| nazwany kontener CNG | tak | nic (po `CngKey.Delete`) | plik klucza pod znaną nazwą |

- Budowa wariantów: klucz efemeryczny to `X509Certificate2.CreateFromPem(cert, key)`. Warianty PFX to eksport takiego certyfikatu do PKCS#12 i `X509CertificateLoader.LoadPkcs12` z flagą `EphemeralKeySet`, `DefaultKeySet` albo `PersistKeySet`. Błąd `0x8009030D` to `Win32Exception` „The credentials supplied to the package were not recognized” w `AuthenticationException`.
- Nazwany kontener z całym żądaniem zajmuje ok. 10 ms. Plik kontenera leży w `%APPDATA%\Microsoft\Crypto\Keys` i nie ma w nim jawnej liczby pierwszej P.
- Przy złym certyfikacie serwera serwer dostaje certyfikat klienta (część jawną), bo .NET sprawdza serwer po uzgodnieniu TLS. Żądania HTTP i klucza prywatnego nie dostaje.
- Wybrany wariant sprawdzają testy `tests/MediaStation.App.Tests/MoonlightHttpsSpikeTests.cs`, także RSA 4096. Prototyp dla biletu 3.3: `TransientClientKey` i `TlsClientStandIn.CreateClient` w tym samym projekcie.

### Decyzja (2026-12-26 (auto), sesja dev biletu 3.1, ran on ALDER)

Klucz tylko w pamięci nie działa w SChannel. Droga HTTPS zostaje z nazwanym kontenerem CNG w magazynie kluczy użytkownika, na czas połączenia. Stała nazwa wygrywa z PFX bez `PersistKeySet`, bo po awarii program znajduje swój kontener po nazwie i nie przegląda cudzych kluczy.

### Przepis dla biletu 3.3

**Klucz.** `RSACng` czyta PEM (`ImportFromPem`) i daje blob `RSAFULLPRIVATEBLOB`. `CngKey.Create` dostaje ten blob jako `CngProperty`, dostawcę `MicrosoftSoftwareKeyStorageProvider`, `ExportPolicy = None` i `OverwriteExistingKey`. Przed `CngKey.Create` kod porównuje klucz publiczny pary z certyfikatem, więc zła para nie nadpisuje dobrego kontenera. Potem `CopyWithPrivateKey` łączy klucz z certyfikatem.

**Połączenie.** `SocketsHttpHandler`: bez proxy, bez przekierowań, bez trzymania połączeń, certyfikat klienta z `LocalCertificateSelectionCallback`. `RemoteCertificateValidationCallback` porównuje cały DER z `srvcert`. `CertificateChainPolicy` ma `DisableCertificateDownloads` i `NoCheck`, żeby budowa łańcucha nie szła do sieci. `EnabledSslProtocols` zostaje `None`. Termin (AD-29: 5 s na HTTP i HTTPS razem) i limit rozmiaru odpowiedzi ustala bilet 3.3; prototyp bierze limit czasu z kodu testów.

**Odpowiedź.** Tylko treść ze `status_code="200"` w elemencie `root` i z polem `currentgame` daje `game` albo `none`. Każda inna treść, także bez tych pól, przechodzi na zapas i nie znaczy `none`. Sunshine odpowiada niesparowanemu klientowi po udanym TLS treścią ze `status_code="401"` (źródło Sunshine, odczyt 2026-12-26; Vibepollo nie sprawdzono).

**Sprzątanie.**

1. Jedna stała nazwa kontenera w produkcie, np. `MediaStation.MoonlightClient`. Moonlight ma jedną parę klienta dla wszystkich komputerów.
2. Kontener ma jednego właściciela. Usuwa go dopiero koniec ostatniego połączenia, bo runda i „Sprawdź ponownie” mogą biec naraz. Usunięcie jest w `finally`, także po terminie i anulowaniu.
3. Ta sama nazwa i ten sam certyfikat działają ponownie po usunięciu, w tym samym procesie (test: trzy rundy w TLS 1.2 i 1.3, gdy serwer pozwala wznowić sesję i gdy nie pozwala).
4. Usuwanie działa po nazwie, więc stary obiekt usunąłby klucz nowego. Dlatego dwa żywe obiekty z tą samą nazwą są zakazane. `Create` i `Sweep` przyjmują tylko nazwę z przedrostkiem `MediaStation.`.
5. `Dispose` rzuca `CryptographicException`, gdy Windows nie pozwala usunąć kontenera. Bilet 3.3 łapie ten wyjątek, zapisuje kod w logu i zostawia wynik odczytu bez zmian. Następne sprzątanie próbuje znowu.

**Po awarii.** Sprzątanie po nazwie (`CngKey.Exists`, `CngKey.Open`, `Delete`) biegnie przy starcie aplikacji, dopiero po blokadzie jednej instancji, i przed utworzeniem kontenera, gdy nie ma otwartego połączenia. Błąd sprzątania nie zatrzymuje startu; następne sprzątanie próbuje znowu. Do następnego startu klucz leży na dysku, a po awarii i odinstalowaniu zostaje. To przyjęte ryzyko: plik chroni Windows, a ten sam klucz leży już w magazynie Moonlight u tego samego użytkownika.

**Błędy.** Klucz inny niż RSA, brak klucza, para niezgodna z certyfikatem i błąd magazynu (`ArgumentException`, `CryptographicException`) kończą odczyt HTTPS. Dalej działa zapas z biletu 3.3: wartość z HTTP, a gdy ona nie rozstrzyga, `unknown`. Moonlight 6.1.0 i 6.2.0 tworzy RSA 2048, a `master` RSA 4096 (źródła, odczyt 2026-12-26). EC wymaga zmiennej środowiska.

**Log.** Log dostaje tylko kod. Tekst `HttpRequestException` może mieć adres komputera.

### Próba u użytkownika

Nie jest potrzebna. Wariant klucza zależy od Windows, a nie od hosta. Pomiar jest z Windows na ALDER; Windows na UM760 sprawdza ta sama akceptacja epiki. Zapas ukrywa błąd HTTPS, więc akceptacja musi sprawdzić w logu, że wartość przyszła z HTTPS. Odpowiedź prawdziwego Vibepollo sprawdza akceptacja epiki na UM760, po biletach 3.3 i 3.10. Nieudany odczyt HTTPS uruchamia zapas i niczego nie psuje. Osobny skrypt musiałby czytać prawdziwy klucz bez zysku dla decyzji.
