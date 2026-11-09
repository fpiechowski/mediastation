---
title: 'Review: weryfikacja poprawki AD-10 „Dokument spoza aplikacji” i „Przerwa MediaStation” (DW-160, 2026-11-09)'
target: ../architecture-mediastation.md
decision-log: ../.memlog.md
date: 2026-11-09
lenses: [verification]
scope: niezacommitowany diff spine na HEAD e9f96a3 (AD-1 zdanie o `Page.navigate`, AD-6 zdanie o `matches`, AD-10 „Dokument spoza aplikacji”, „Przerwa MediaStation”, wiersz Deferred o `ConfigureKeyboardShortcuts`)
machine: UM760 (COMPUTERNAME MEDIASTATION, płyta F7BSI, model EliteMini Series)
---

# Review: weryfikacja poprawki AD-10 (DW-160)

**Werdykt:** poprawka w większości stoi na sprawdzonych faktach. Dane polityki `ConfigureKeyboardShortcuts` i `HomepageLocation`, metody CDP oraz odniesienia do kodu zgadzają się ze źródłami i z repo. Dwie rzeczy trzeba poprawić w tekście. Pierwsza to uzasadnienie odrzucenia `--edge-kiosk-type`: dokumentacja mówi, że oba tryby działają w sesji InPrivate, więc gubią logowanie profilu, a nie tylko „zmieniają tryb okna”. Druga to zasięg polityki: strona polityki podaje „Per Profile: Yes” i „Applies to a profile that is signed in with a Microsoft account: No”, więc zdanie „na każdy profil Edge na koncie, także na zwykłą przeglądarkę domowników” jest za mocne. Zdanie „Chromium i Edge nie mają flagi” to twierdzenie o braku i powinno brzmieć „nie znaleziono”. Do wiersza Deferred warto dopisać ryzyko z kodu Chromium: klawisze `VK_BROWSER_*` idą przez `WM_APPCOMMAND`, a nie przez tabelę skrótów, więc polityka może ich wcale nie objąć.

Źródła odczytane 2026-11-09. „Lokalnie” to komendy tylko do odczytu na UM760 (HEAD e9f96a3). Spine nie był edytowany. Aplikacji, Edge ani `tools/check-*` nie uruchamiano.

## Podsumowanie

| # | Status | Punkt | Wniosek |
| --- | --- | --- | --- |
| V1 | confirmed + caveat (medium) | `ConfigureKeyboardShortcuts`: Windows ≥ 101, tylko obowiązkowa, restart, `home` = Alt+Home, `back` = Alt+Left, ścieżka rejestru, milczenie o Browser Home/Back | Wszystkie fakty zgodne z Microsoft Learn. W Chromium klawisze `VK_BROWSER_*` nie są skrótami, tylko `WM_APPCOMMAND`, więc wynik pomiaru z Deferred może być negatywny |
| V2 | caveat (medium) | Zasięg polityki: „każdy profil Edge na koncie, także zwykła przeglądarka domowników”, „instalacja wymaga administratora” | Administrator potwierdzony lokalnie (ACL). Zasięg nie: polityka jest per profil i według strony polityki nie obejmuje profilu zalogowanego kontem Microsoft |
| V3 | confirmed | `HomepageLocation` tylko w AD, Azure AD albo MDM; UM760 w żadnym | Cytat z dokumentacji zgodny; lokalnie brak dołączenia do AD/Azure AD i brak zapisu MDM |
| V4 | not confirmed (low) | „Chromium i Edge nie mają flagi wyłączającej klawisze nawigacji” | Nie znaleziono takiej flagi, ale to twierdzenie o braku; przegląd listy przełączników był częściowy |
| V5 | **wrong rationale (medium)** | „Tryby `--edge-kiosk-type` zmieniają tryb okna z AD-1 i nie są zmierzone” | Flaga istnieje (`fullscreen`, `public-browsing`), ale według dokumentacji oba tryby działają jako sesja InPrivate, a lista blokowanych klawiszy nie obejmuje Home ani Back |
| V6 | confirmed | `Page.getNavigationHistory`, `Page.navigateToHistoryEntry`, `Page.navigate`, `Page.getFrameTree` (`frame.url`) | Wszystkie istnieją w tip-of-tree, bez `deprecated`; `Frame.url` to pole wymagane, „URL without fragment” |
| V7 | caveat (low) | `edge://newtab/` jako URL głównej ramki i `origin` `edge:` | Dowód z S31 to URL celu z `/json/list`, a nie `frame.url` z `Page.getFrameTree`; klasyfikacja „spoza aplikacji” się nie zmienia, ale przykład `origin` nie jest zmierzony |
| V8 | confirmed + caveat (low) | Kod: `Page.navigate` tylko na `startUrl`, kiosk startuje od `about:blank`, VK 0xAC/0xA6, `matches` w manifeście | Wszystko zgodne; komentarz w `DriverManifest.cs` („host ich jeszcze nie używa”) zestarzeje się przy budowie |
| V9 | caveat (low) | „Back cofa historię, także do `about:blank`” i „Home może otworzyć domyślną przeglądarkę Windows” | Pierwsze wynika z kodu, a nie z obserwacji; drugie ma udokumentowany mechanizm (`HSHELL_APPCOMMAND`), który warto przywołać |
| V10 | info | Wersja Edge na UM760 | `msedge.exe` FileVersion dziś 157.0.4341.42; notatka w `.memlog.md` mówi o Edge 156. Pomiar z Deferred powinien zapisać wersję z chwili pomiaru |

## Szczegóły

### V1 — `ConfigureKeyboardShortcuts`: fakty potwierdzone, ryzyko dla pomiaru (confirmed + caveat, medium)

Źródło: https://learn.microsoft.com/en-us/deployedge/microsoft-edge-browser-policies/configurekeyboardshortcuts (kanoniczny adres `.../microsoft-edge-policies/configurekeyboardshortcuts`, `updated_at` 2026-11-03).

- „Windows: ≥ 101”, „macOS: Not supported”: zgodne z „Edge na Windows od 101”.
- „Can be mandatory: Yes”, „Can be recommended: No”: zgodne z „tylko obowiązkowa”.
- „Dynamic Policy Refresh: No - Requires browser restart”: zgodne z „działa po restarcie przeglądarki”.
- „Path (Mandatory): SOFTWARE\Policies\Microsoft\Edge”, „Value type: REG_SZ”, przykład `{"disabled": ["new_tab", "fullscreen"]}`: składnia `{"disabled": ["home", "back"]}` z poprawki jest zgodna.
- Nota: „Disabling a command only removes its shortcut mapping. Commands in the 'disabled' list still function if accessed via browser UI.”

Źródło: https://learn.microsoft.com/en-us/deployedge/edge-learnmore-configurable-edge-commands (`updated_at` 2026-11-05).

- `back` | Alt + Left arrow | „Go back one page”; `home` | Alt + Home | „Open your home page in the current tab”: zgodne.
- Na żadnej z dwóch stron nie ma słowa o klawiszach Browser Back i Browser Home, `VK_BROWSER_*` ani klawiszach sprzętowych. „Dokumentacja milczy” jest więc prawdą.

Ryzyko, którego poprawka nie zapisuje: w Chromium na Windows klawisze `VK_BROWSER_*` nie są skrótami klawiszowymi. `chrome/app/chrome_dll.rc` (https://chromium.googlesource.com/chromium/src/+/HEAD/chrome/app/chrome_dll.rc) mówi: „Note that we don't handle any of the VK_BROWSER_* commands here. We will pick those up in the WM_APPCOMMAND message.” W tej samej tabeli są `VK_HOME, IDC_HOME, VIRTKEY, ALT` i `VK_LEFT, IDC_BACK, VIRTKEY, ALT`, czyli dokładnie skróty, które wymienia dokumentacja polityki. Wpisy `VKEY_BROWSER_BACK → IDC_BACK` w tabeli widoków są tylko pod `OS_LINUX` i ChromeOS (https://codereview.chromium.org/149273002/diff/1/chrome/browser/ui/views/accelerator_table.cc). Polityka, która „usuwa mapowanie skrótu”, może więc nie dotknąć ścieżki `WM_APPCOMMAND` (`APPCOMMAND_BROWSER_BACKWARD`, `APPCOMMAND_BROWSER_HOME`). To kod Chromium, a nie Edge, więc nie rozstrzyga sprawy. Rozstrzyga ją dopiero pomiar, który Deferred i tak przewiduje.

**Proponowana zmiana wiersza Deferred:** po „Najpierw pomiar na UM760, czy polityka wyłącza klawisze Browser Home i Browser Back pilota w kiosku” dopisać: „Pomiar wysyła prawdziwe `VK_BROWSER_HOME` i `VK_BROWSER_BACK` (pilot albo `SendInput` 0xAC i 0xA6), a nie Alt+Home i Alt+Left, i sprawdza w `edge://policy`, że polityka działa w profilu kiosku. Chromium obsługuje te klawisze przez `WM_APPCOMMAND`, a nie przez tabelę skrótów, więc wynik negatywny jest możliwy.”

### V2 — zasięg polityki i uprawnienia (caveat, medium)

Ta sama strona polityki podaje:

- „Per Profile: Yes”
- „Applies to a profile that is signed in with a Microsoft account: No”

Strona https://learn.microsoft.com/en-us/deployedge/edge-learnmore-personal-browser-policies wymienia `ConfigureKeyboardShortcuts` (i `HomepageLocation`) wśród polityk, które „only apply to the Microsoft Edge work browser profile”, a nie do profilu MSA. Ta strona opisuje urządzenia zarządzane. Dla urządzenia niezarządzanego, jak UM760, dokumentacja nie mówi tego wprost. Pole „No” na stronie polityki wskazuje jednak, że profil zalogowany kontem Microsoft polityki nie dostaje.

Skutki dla tekstu poprawki:

- „na każdy profil Edge na koncie, także na zwykłą przeglądarkę domowników” jest za mocne. Zwykła przeglądarka domowników to zwykle profil zalogowany kontem Microsoft, a tego polityka według dokumentacji nie obejmuje. Dla profili bez konta Microsoft zdanie się zgadza: klucz w HKCU działa na każdy profil tego konta Windows, a klucz w HKLM na każde konto na komputerze.
- Odwrotna strona jest ważniejsza dla pomiaru: polityka zadziała w kiosku tylko wtedy, gdy profil `profiles\<appId>` nie jest zalogowany kontem Microsoft.
- „instalacja wymaga administratora”: **potwierdzone lokalnie** (UM760). ACL `HKCU:\Software\Policies` daje `MediaStation\Użytkownik` tylko `ReadKey`, a `FullControl` mają `SYSTEM` i `Administratorzy`, więc nawet wariant HKCU wymaga podniesienia uprawnień. Dla HKLM to oczywiste. Dziś nie istnieje ani `HKLM:\SOFTWARE\Policies\Microsoft\Edge`, ani `HKCU:\SOFTWARE\Policies\Microsoft\Edge`.

**Proponowane brzmienie:** „Działa przez `SOFTWARE\Policies\Microsoft\Edge` (HKLM: wszystkie konta Windows, HKCU: to konto; zapis w obu wymaga administratora) na profile Edge bez konta Microsoft, więc także na zwykłą przeglądarkę domowników, jeśli nie jest zalogowana; według strony polityki nie obejmuje profilu zalogowanego kontem Microsoft (»Applies to a profile that is signed in with a Microsoft account: No«).”

### V3 — `HomepageLocation` (confirmed)

Źródło: https://learn.microsoft.com/en-us/deployedge/microsoft-edge-browser-policies/homepagelocation (`updated_at` 2026-11-03): „This policy is available only on Windows instances that are joined to a Microsoft Active Directory domain, joined to Microsoft Azure Active Directory, or instances that enrolled for device management.” Brzmienie poprawki („AD, Azure AD albo MDM”) jest zgodne.

Lokalnie (UM760):

- `dsregcmd /status`: `AzureAdJoined : NO`, `EnterpriseJoined : NO`, `DomainJoined : NO`, `WorkplaceJoined : NO`; brak wierszy `MdmUrl`.
- `Win32_ComputerSystem.PartOfDomain`: `False`.
- `HKLM:\SOFTWARE\Microsoft\Enrollments`: tylko systemowe wpisy bez `UPN` i `ProviderID` (szablony „Local/Cloud/Deploy Authority”), czyli brak zapisu do MDM.

Zdanie „UM760 w żadnym nie jest” stoi.

Ta sama strona potwierdza też zdanie z „Przerwa MediaStation”, że Home otwiera stronę nowej karty: „By default, the Home button opens the new tab page”.

### V4 — „nie mają flagi wyłączającej klawisze nawigacji” (not confirmed, low)

- Microsoft Learn, tryb kiosku Edge (https://learn.microsoft.com/en-us/deployedge/microsoft-edge-configure-kiosk-mode): z linii poleceń są tylko `--kiosk`, `--edge-kiosk-type`, `--kiosk-idle-timeout-minutes` i `--no-first-run`. Żaden nie dotyczy klawiszy nawigacji.
- Lista przełączników Chromium (https://peter.sh/experiments/chromium-command-line-switches/, stan „as of November 9, 2026”): w przejrzanej części nie ma przełącznika dla skrótów, nawigacji historią, Home i Back, app commands ani klawiszy multimedialnych. Najbliższe dotyczą gestów (`--back-gesture-horizontal-threshold`) i back/forward cache (`--disable-back-forward-cache`). Przegląd był częściowy, bo narzędzie nie odczytało całej strony.
- Wątek chromium-dev o wyłączeniu skrótów w kiosku (https://groups.google.com/a/chromium.org/g/chromium-dev/c/wb59RuSQpnE/m/4F0A8alCAgAJ) nie podaje takiego przełącznika.

Nic temu zdaniu nie przeczy, ale to twierdzenie o braku i spine podaje je jak fakt.

**Proponowane brzmienie:** „Nie znaleziono flagi Chromium ani Edge, która wyłącza klawisze nawigacji (lista przełączników Chromium i dokumentacja kiosku Edge, odczyt 2026-11-09).”

### V5 — `--edge-kiosk-type` (wrong rationale, medium)

Flaga istnieje. Microsoft Learn (https://learn.microsoft.com/en-us/deployedge/microsoft-edge-configure-kiosk-mode, `updated_at` 2026-10-06) podaje `msedge.exe --kiosk www.contoso.com --edge-kiosk-type=fullscreen` (Digital/Interactive Signage) i `--edge-kiosk-type=public-browsing`. Dokumentacja opisuje jednak co innego niż „zmieniają tryb okna”:

- „Both experiences are running a Microsoft Edge InPrivate session, which protects user data.” Sesja InPrivate nie korzysta z cookies profilu `--user-data-dir`, więc kiosk zgubiłby logowanie do Netflixa przy każdym starcie. To dokumentowany powód odrzucenia i żaden pomiar trybu okna go nie zmienia.
- `--kiosk-idle-timeout-minutes`: domyślnie „Public browsing - 5 minutes”, po którym Edge „resets the user's session by closing the browser”.
- Tabela „Kiosk mode supported features” blokuje F11, F12, Ctrl+N i Ctrl+T, ale nie wymienia Home, Back ani klawiszy Browser Home i Browser Back. Te tryby nie są więc nawet udokumentowaną drogą do celu DW-160.
- Ta sama strona zaleca `ConfigureKeyboardShortcuts` do zablokowania skrótów w kiosku, co jest spójne z wyborem poprawki: polityka jako jedyny kandydat w Deferred.

**Proponowane brzmienie:** „Tryby `--edge-kiosk-type` (`fullscreen`, `public-browsing`) według Microsoft Learn działają w sesji InPrivate, więc zgubiłyby logowanie w profilu `--user-data-dir`, a ich lista blokowanych klawiszy (F11, F12, Ctrl+N, Ctrl+T) nie obejmuje Home ani Back.”

### V6 — metody CDP (confirmed)

Źródło: domena Page w tip-of-tree, `https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/Page.pdl`. Strona https://chromedevtools.github.io/devtools-protocol/tot/Page/ to dziś tylko przekierowanie, więc odczytano plik PDL.

- `getNavigationHistory` zwraca `currentIndex`, `entries` (`NavigationEntry`: `id`, `url`, `userTypedURL`, `title`, `transitionType`). `navigateToHistoryEntry` ma parametr `entryId`. Obie istnieją i nie są na liście AD-1, więc zdanie „dwie nowe metody CDP” w odrzuconej opcji jest prawdziwe.
- `navigate` przyjmuje `url`, opcjonalnie `referrer`, `transitionType` i `frameId` („if not specified navigates the top frame”). Zwraca `frameId`, opcjonalny `loaderId` („omitted in case of same-document navigation”) i `errorText` („present if and only if navigation has failed”).
- `getFrameTree` zwraca `frameTree`. `Frame.url` to pole wymagane, bez `experimental`: „Frame document's URL without fragment”. Obok jest `loaderId` (wymagane) i `securityOrigin` (wymagane). Zdanie „URL pochodzi z tego samego odczytu `Page.getFrameTree`, który daje odniesienie `loaderId`” stoi.
- Żadna z tych metod nie ma znacznika `deprecated`. `addScriptToEvaluateOnNewDocument`: „Evaluates given script in every frame upon creation”, co zgadza się ze zdaniem, że skrypt z sesji adopcji uruchamia PageRuntime w dokumencie po nawigacji.

Uwaga do kodu (low, poza ścisłą weryfikacją): przy starcie `errorText` z `Page.navigate` daje tylko wpis `pageNavigateFailed` i nie przerywa startu (`src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs:65-76`). Odpowiedź na `Page.navigate` przychodzi dopiero po commicie, a czekanie na nią ma tylko `StopToken` (komentarz w liniach 60-61). Zdanie „brak `hello` w `cdpReconnectTimeout` od nawigacji albo jej błąd daje `CdpLost`” powinno mówić, czy „błąd” obejmuje `errorText`, czy tylko błąd CDP, i czy termin liczy się od wysłania, czy od odpowiedzi. Inaczej wykonawca 12.3 zgadnie.

### V7 — `edge://newtab/` jako URL głównej ramki (caveat, low)

Dowód z odbioru (bilet `bug-po-adopcji-kiosku-na-stronie-nowej-karty-ok-na-kafelku-pokaz.md`, S31) to „`/json/list` na porcie 9224 pokazuje `edge://newtab/`”, czyli URL celu, a nie `frame.url` z `Page.getFrameTree`. W Chromium URL celu może być adresem widocznym, a dokument nowej karty Edge bywa ładowany z `ntp.msn.com` (Microsoft Q&A, https://learn.microsoft.com/en-us/answers/questions/507112/unable-to-customize-new-tab-page-in-edge-(version; źródło słabe i stare). Nie zmierzono, co `Page.getFrameTree` zwraca na tej stronie.

Klasyfikacji to nie zmienia: wszystko, co nie pasuje do `https://www.netflix.com/*`, jest dokumentem spoza aplikacji. Może się zmienić wartość `origin` w `adoptionProbed` (`edge:` albo `https://ntp.msn.com`).

**Proponowana zmiana:** w punkcie o polu `origin` zostawić `edge:` i `about:` jako przykłady, a w weryfikacji 12.3 nie zakładać konkretnej wartości dla nowej karty. Żywa kontrola zapisuje faktyczny `origin`.

### V8 — odniesienia do kodu (confirmed + caveat, low)

- `Page.navigate` tylko na `startUrl`: jedyne wywołanie to `src/MediaStation.App/Hosts/Browser/BrowserHost.Cdp.cs:62` (`["url"] = manifest.StartUrl`). Pozostałe trafienia grep w `src` to komentarze (`BrowserHost.Probe.cs:174, 231`, `BrowserHost.Reconnect.cs:234`, `SmokeFlow.cs:70`). Zdanie dopisane do AD-1 opisuje stan dzisiejszy plus nowe użycie przy adopcji.
- Kiosk startuje od `about:blank`: `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:17` (`InitialUrl = "about:blank"`), ostatni argument w `BuildArguments` (linia 190).
- VK pilota: `src/MediaStation.Core/Input/InputPolicy.cs:91-92` (`BrowserBackVirtualKey = 0xA6`, `BrowserHomeVirtualKey = 0xAC`). Zgodne z https://learn.microsoft.com/en-us/windows/win32/inputdev/virtual-key-codes (`VK_BROWSER_BACK` 0xA6 „Browser Back key”, `VK_BROWSER_HOME` 0xAC „Browser Start and Home key”).
- `matches`: `web/page/drivers/netflix/manifest.json` ma `"matches": ["https://www.netflix.com/*"]`. `src/MediaStation.Core/Config/DriverManifest.cs` parsuje go jako niepustą tablicę niepustych tekstów (linie 62-80). W `web/page` nikt `matches` nie czyta (trafienia grep to `Element.matches` z DOM), więc poprawka nie koliduje z istniejącą semantyką wzorca. Dokumentacja XML w `DriverManifest.cs:12` („host ich jeszcze nie używa”) zestarzeje się przy budowie 12.3 i trzeba ją wtedy poprawić. To sprawa biletu, nie spine.

### V9 — „Back do `about:blank`” i „Home otwiera domyślną przeglądarkę” (caveat, low)

- „Back cofa historię, także do `about:blank`, od którego kiosk startuje” wynika z kodu (V8: start od `about:blank`, potem `Page.navigate`), a nie z obserwacji. W odbiorze `about:blank` widziano w osobnym oknie domyślnej przeglądarki (S29, pierwsze podejście, DW-160), a nie po Back w kiosku. Wniosek jest prawdopodobny, ale nie zmierzony. Spine mógłby to zaznaczyć („wynika z startu od `about:blank`”) albo 12.3 może to sprawdzić w żywej kontroli.
- „Gdy na wierzchu nie ma okna przeglądarki, Home może otworzyć domyślną przeglądarkę Windows” ma udokumentowany mechanizm. https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-appcommand: „If a top level window does not process this message and instead calls DefWindowProc, DefWindowProc will call a shell hook with the hook code equal to HSHELL_APPCOMMAND.” `APPCOMMAND_BROWSER_HOME` (7) to „Navigate home”. Warto przywołać to źródło obok obserwacji z S29, bo dziś zdanie opiera się na jednym przebiegu zakłóconym ręcznym zamknięciem okna.

### V10 — wersja Edge (info)

Lokalnie: `C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe` FileVersion `157.0.4341.42`. Poprawka nie podaje wersji dla polityki (podaje tylko minimum 101, co jest prawdą), ale pytanie w `.memlog.md` mówi o „kiosku Edge 156 na UM760”. Pomiar z wiersza Deferred powinien zapisać wersję Edge z chwili pomiaru, bo zachowanie `WM_APPCOMMAND` w Edge może się zmieniać między wersjami.

## Źródła

- https://learn.microsoft.com/en-us/deployedge/microsoft-edge-browser-policies/configurekeyboardshortcuts
- https://learn.microsoft.com/en-us/deployedge/edge-learnmore-configurable-edge-commands
- https://learn.microsoft.com/en-us/deployedge/edge-learnmore-personal-browser-policies
- https://learn.microsoft.com/en-us/deployedge/microsoft-edge-browser-policies/homepagelocation
- https://learn.microsoft.com/en-us/deployedge/microsoft-edge-configure-kiosk-mode
- https://raw.githubusercontent.com/ChromeDevTools/devtools-protocol/master/pdl/domains/Page.pdl (cel przekierowania z https://chromedevtools.github.io/devtools-protocol/tot/Page/)
- https://chromium.googlesource.com/chromium/src/+/HEAD/chrome/app/chrome_dll.rc
- https://codereview.chromium.org/149273002/diff/1/chrome/browser/ui/views/accelerator_table.cc
- https://peter.sh/experiments/chromium-command-line-switches/
- https://groups.google.com/a/chromium.org/g/chromium-dev/c/wb59RuSQpnE/m/4F0A8alCAgAJ
- https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-appcommand
- https://learn.microsoft.com/en-us/windows/win32/inputdev/virtual-key-codes
- https://learn.microsoft.com/en-us/answers/questions/507112/unable-to-customize-new-tab-page-in-edge-(version
- Lokalnie (UM760, tylko odczyt): `dsregcmd /status`, `Win32_ComputerSystem.PartOfDomain`, `HKLM:\SOFTWARE\Microsoft\Enrollments`, `Get-Acl HKCU:\Software\Policies`, `Test-Path` kluczy polityk Edge, FileVersion `msedge.exe`, grep w `src/` i `web/page/`.
