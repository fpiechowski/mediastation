---
title: 'Fokus na profilu bez wyboru oraz na głównej akcji `limit` i `error`'
type: 'feature'
ticket: '11'
created: '2026-10-31'
status: done
baseline_revision: '363b072b989474d508b8ad42d0835d242c57499b'
route: 'full'
route_source: 'auto'
risk: 'medium'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      OK na kafelku zablokowanym PIN-em może klikać pod nakładką, której pilot nie obsługuje.
    evidence: |-
      Ekran zostaje `profiles`, więc jedynymi celami są kafelki. Sonda wybrała kafelek bez PIN, więc nakładki nie widziano. Rozstrzygnie próba na profilu z blokadą przy odbiorze.
    location: >-
      web/page/drivers/netflix/driver.ts:229
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** Na ekranie `profiles` pilot nie ma żadnego celu, a na `limit` i `error` nie ma ringu, więc Eliza nie wybierze profilu ani nie wyjdzie z ekranu błędu samym D-padem. Netflix nie oznacza w DOM ostatnio używanego profilu, a po wybudzeniu wraca właśnie na bramkę.

**Approach:** Driver zapamiętuje wybrany kafelek w `localStorage` strony i przy `onScreen` stawia ring na zapamiętanym, a bez niego na pierwszym, nigdy go nie klikając. Na `limit` i `error` ring trafia bez klawisza na główną akcję ekranu. Silnik fokusu, runtime i host zostają bez zmian. Maszyna planowania: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

## Boundaries & Constraints

**Always:**
- Selektory Netflixa tylko w `web/page/drivers/netflix/` i w narzędziach kontroli (AD-6). `web/page/runtime/focus.ts`, `runtime.ts`, `screen.ts`, `driver.ts` i `src/` zostają bez zmian.
- Jedyny `click()` kafelka w produkcie to OK użytkownika na kafelku z ringiem. Jedyny `click()` głównej akcji to OK na niej z ringiem. Żaden `onScreen`, wybudzenie ani klawisz bez ringu na celu niczego nie kliknie.
- Dokładnie jeden element ma ring. Ring to dalej inline `box-shadow`, bez nowego węzła i bez własnego UI MediaStation na stronie.
- Wartość z `data-uia` kafelka zawiera identyfikator profilu, więc trafia wyłącznie do `localStorage` strony. Nie trafia do logów, komunikatów, `measurements.jsonl`, repo ani fixture'ów.
- Żywa kontrola działa na kopii profilu i kopii instalacji, czeka na `foreground.lock`, sprząta i przywraca `apps.json` w `finally`. Nie odtwarza tytułu. Wybór profilu innego niż pierwszy tylko na kopii.

**Never:**
- `Runtime.enable`, nowy global na stronie, `SW_HIDE`, nowa metoda CDP w produkcie.
- Cele fokusu na bramce: `profile-selector+add`, `profile-gate-screen+manage`. Cele na `limit` i `error`: druga akcja ekranu (pomoc Netflixa, zewnętrzny adres), logo.
- `back` (wpis 12), klawisze `/watch` (wpis 13), reload po `page-error`, `textFocus`. Zmiany w sanitizerze i w strażniku fixture'ów: `sanitize-fixture.test.ts:148` i `fixture-guard.test.ts:72` zakazują identyfikatora w fixture'ach, więc testy nadają `data-uia` same.
- Zmiany plików ticketów i `deferred-work.md`. Oznaczanie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane | Obsługa błędów |
|---|---|---|---|
| Bramka bez zapamiętania | `screen` `profiles`, pusty klucz | Ring na pierwszym kafelku bez klawisza, 0 `click` | Brak |
| Bramka z zapamiętaniem | Klucz wskazuje kafelek 3 | Ring na kafelku 3 bez klawisza, 0 `click` | Brak |
| Zapamiętany profil zniknął | Klucz bez kafelka na stronie | Ring na pierwszym | Brak |
| `localStorage` rzuca | Getter albo `getItem`, `setItem` rzuca | Ring na pierwszym, OK dalej klika, bez wyjątku | Brak zapisu |
| OK na kafelku | Ring na kafelku 2 | Dokładnie jeden `click` tego kafelka, zapis jego `data-uia`, ring zostaje | Pierwszy klik bez skutku: kolejne OK |
| Klik myszą w kafelek | Fizyczna mysz na kafelku | Zapis tego kafelka, driver nie klika | Brak |
| Klik w `add` albo `manage` | Mysz | Klucz bez zmian | Brak |
| Lewo, prawo | Ring na kafelku | Kolejny kafelek, krawędź stoi; `add` nie jest celem | Brak |
| Góra, dół | Ring na kafelku | Ring stoi, `handled`, `manage` nie jest celem | Brak |
| Klawisz bez ringu | Ring zniknął (przerysowana bramka), także OK | Tylko ring na zapamiętanym albo pierwszym, 0 `click` | Brak |
| Ring poza kafelkami | Karta w DOM ma ring, bramka nad nią, OK | Ring na zapamiętanym albo pierwszym, 0 `click`, karta niekliknięta | Brak |
| Powrót na bramkę w tym samym dokumencie | `browse` zmienione na `profiles` (wybudzenie) | Ring na zapamiętanym bez klawisza, 0 `click`, pamiętana karta nie dostaje ringu | Brak |
| Powrót na bramkę w nowym dokumencie | Nowy bundle, klucz zapisany wcześniej | Ten sam kafelek | Brak |
| Bfcache | `resend`, ring użytkownik przesunął na kafelek 3 | Ring zostaje na kafelku 3 | Brak |
| Po wyborze | Bramka zniknęła, `browse`, pierwszy klawisz | Ring na pierwszej karcie jak dotąd | Brak |
| `limit` | Fixture `limit.html` | Ring na przycisku `.error-page--content--buttons` bez klawisza, 0 `click` | Brak |
| `error`, dwie akcje | `/watch/1`: dwa przyciski | Ring na pierwszym; prawo, lewo, góra, dół stoją | Brak |
| OK na głównej akcji | Ring na niej | Dokładnie jeden `click`, ring zostaje | Brak |
| OK bez ringu na `error` | Ring zniknął | Tylko ring, 0 `click` | Brak |
| `error` bez przycisku | `.error-page` bez `button` | Bez ringu, bez wyjątku | Klawisz: zwykłe rzędy |
| Nierozpoznany: logowanie | Po terminie `error`, `continue-button` | Ring na `continue-button`, 0 `click`, formularz bez `focusin` | Brak |
| Nierozpoznany bez nawigacji | Po terminie `error`, strona z widocznym `button` i ukrytym | Ring na pierwszym widocznym | Bez przycisku: bez ringu |
| Nierozpoznana strona członka | Po terminie `error`, jest `nav-home`, przyciski treści | Bez ringu bez klawisza, klawisz daje zwykłe rzędy, `play-video-button` nietknięty | Brak |
| Błąd nad modalem | `.error-page` i modal naraz | Ring na głównej akcji, nie w modalu | Brak |
| Bez UI MediaStation | Każdy z ekranów wyżej | Liczba węzłów DOM bez zmian | Brak |

</intent-contract>

## Code Map

- `web/page/drivers/netflix/driver.ts:153-213` -- `onAction`, `onScreen`: nowa gałąź na początku obu funkcji, przed OK i przed modalem. `:3` -- komentarz nagłówka nieaktualny. `firstScreen` zostaje na początku `onScreen`.
- `web/page/drivers/netflix/driver.ts:133-151` -- `recognizeScreen` tylko do wywołania: czysty, więc `onAction` może pytać o bieżący ekran. Kolejność `ERROR` przed `GATE` decyduje o bramce kontra błąd.
- `web/page/runtime/focus.ts:26-35,197-209` -- tylko do odczytu. `set` nie sprawdza widoczności, `move` przy jednym rzędzie bez `page` stoi na krawędzi, a ring spoza listy poszedłby na pierwszy, dlatego driver sam stawia ring przed `move`.
- `web/page/runtime/screen.ts:40-50` -- tylko do odczytu. `onScreen` tylko przy zmianie pary i z bfcache. `:64` -- po 10 s `report(recognize() ?? UNRECOGNIZED)` woła `onScreen` z `error`, ale `recognizeScreen` dalej daje `null`.
- `web/page/drivers/netflix/focus-gate.test.ts` (nowy) -- wzór: `focus-header.test.ts`, `focus-modal.test.ts:20-68` (`rect`, `load`, `press`, `start`), `vi.resetModules` i dynamiczny import przed każdym testem. Fixture'y `profiles.html`, `limit.html`, `error.html`, `login.html`. Testy nadają kafelkom `data-uia` z sufiksem (`profile-selector+tile-A`...), bo fixture ma pusty sufiks.
- `web/page/runtime/bundle.dom.test.ts` -- dowód na artefakcie, jak we wpisie 10.
- `tools/check-netflix-dpad.ps1` -- rozszerzyć, bez nowego pliku. `Wait-Browse:475`, `Install-Recorder:506`, `$StateExpression`, `Assert-Ring:718`, `Invoke-ProbeCommand:417`, `Wait-NewDocument:750`, `Start-Run:315`. Gałąź „gate” to już klik sondy: krok bramki idzie przed nim.
- `tools/inject-power.ps1` -- wołane z kontroli z `-KeepRunning`. `Find-App:189` wymaga `MainWindowHandle`, `Get-WakeSnapshotProblems:206` liczy dokładnie 2 snapshoty po pierwszym znaczniku, co było pisane bez działającej aplikacji `web`. Jeśli przy działającym kafelku któryś warunek nie przechodzi, dodać jawny przełącznik z przypadkami `-SelfTest`, a domyślnego zachowania nie zmieniać; powód w Implementation Notes.
- `architecture-mediastation/architecture-mediastation.md:170-171` -- AD-6, punkty `profiles`, `limit`, `error`. `architecture-mediastation/.memlog.md` -- `(decision)`, `(event)`.

**Pomiar (sonda planowania, surowe CDP bez `Runtime.enable`, Edge, kopia profilu, `innerWidth` 1899, `devicePixelRatio` 2, 2026-10-31, UM760). Bez odtwarzania, bez klawiszy. Skrypt poza repo.**
- Bramka to `/browse` przy starcie każdej kopii, także po wyborze profilu i po restarcie Edge. Powrót: `Page.navigate` na `/profiles` albo `/ProfilesGate` daje nowy dokument, bramkę, adres `/browse`. `/SwitchProfile` daje stronę członka bez bramki.
- `data-uia` kafelka to `profile-selector+tile-` i 26 znaków `[A-Z0-9]`, te same wartości i kolejność w 5 zrzutach, więc tożsamość jest stabilna. DOM nie oznacza ostatniego profilu: bez `autofocus`, `aria-current`, `aria-selected` na kafelku, `activeElement` to `BODY`. Kafelek nie ma `aria-label` ani tekstu dostępnego dla sondy poza nazwą.
- Korzeń bramki i kafelki powstają razem (`gate:4` w 4-125 ms od startu dokumentu). `/profiles/manage` ma `gate:0`, kafelki po 15 ms. Rozmiar od razu, wejście to animacja skali: 151×194 na początku, 160×206 po 2,5 s, x od 534, krok 168, y = 660, promień 16, `overflow: visible` rodzica. `add` w tym samym wierszu, x = 1206; `manage` pod nim.
- `localStorage` działa, przeżywa wybór profilu, `/profiles` i zamknięcie Edge przez `CloseMainWindow`. Netflix go nie czyści.
- Jeden `click()` kafelka po 2,5 s od bramki wybiera profil (2,6 s do strony członka). Wcześniejszy pomiar (wpis 7): klik zaraz po pojawieniu się bramki bywa bez skutku.
- Prawdziwy `/watch/1` (`.error-page.player`): `.error-page--content--buttons` z `a[href="/"][tabindex="-1"] > button.color-primary` i `a[href="https://help..."] > button.color-secondary`. Nieznany adres (`.error-page.not-found`): jeden przycisk. Logo to `a` poza `--buttons`. Klik przycisku idzie bąbelkiem do `a`.
- Wylogowana strona: `field-userLoginId`, `field-password`, `continue-button` (`submit`), `help-menu-toggle-expanded` po nim, przyciski OneTrust ukryte. Strona członka z nieznaną ścieżką ma `play-video-button` w treści, stąd brak głównej akcji na stronie członka.

## Tasks & Acceptance

**Execution:**
- [x] `web/page/drivers/netflix/driver.ts` -- zapamiętanie, cele bramki, główna akcja, gałęzie `onAction` i `onScreen`, według Design Notes. -- Logika serwisu.
- [x] `web/page/drivers/netflix/focus-gate.test.ts` (nowy) -- wszystkie wiersze macierzy na fixture'ach, z rozmiarami z pomiaru, `click` liczony na `document`, węzły DOM liczone przed i po. -- `verify` ticketu.
- [x] `web/page/runtime/bundle.dom.test.ts` -- bundle na jsdom: `profiles` daje ring bez klawisza i 0 `click`, OK daje `click`; w `dist/runtime.js` nie ma nazw z fixture'ów. -- Dowód na artefakcie.
- [x] `tools/check-netflix-dpad.ps1` -- kroki według Design Notes, opis w nagłówku, numeracja. Przy potrzebie `tools/inject-power.ps1` według Code Map. -- Żywy przebieg z `verify`.
- [x] `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6: zapamiętanie w `localStorage`, cele bramki, wybór głównej akcji, co nie jest celem; pomiary. -- Spine zgodny z kodem.
- [x] Mutacje według Verification, oblane testy w Implementation Notes. -- Dowód, że testy coś pilnują.

**Acceptance Criteria:**
- Given opublikowana aplikacja z sesją Netflixa i kopia bez klucza, when kafelek MediaStation startuje Netflixa i pojawia się bramka, then po 3 s bez klawisza ring stoi na pierwszym profilu, a adres, licznik kliknięć kafelków i liczba kart się nie zmieniły.
- Given ring na bramce, when pada prawo i OK na innym profilu, then Netflix przechodzi na `browse`; when sonda wraca na `/profiles` w nowym dokumencie, then ring stoi na tym profilu bez klawisza i bez kliknięcia.
- Given bramka z ringiem, when `tools/inject-power.ps1 -KeepRunning` daje odnowienie sesji (`cdpReconnected` z `trigger` `renewSession` w logu), then ring dalej stoi na zapamiętanym profilu, kliknięć kafelków 0, a po powrocie kafelkiem na Netflixa OK wybiera ten profil.
- Given strona członka po wybudzeniu syntetycznym, when sonda wraca na `/profiles`, then host loguje `pageScreen profiles`, a ring stoi na zapamiętanym profilu bez klawisza.
- Given restart aplikacji na tej samej kopii, when pojawia się bramka, then ring stoi na zapamiętanym profilu.
- Given `/watch/1` i nieznany adres, when `pageScreen error`, then ring stoi na `button.color-primary` w `--buttons` bez klawisza, a na `/watch/1` strzałki go nie ruszają; when OK na nieznanym adresie, then strona przechodzi z `/`.
- Given `Network.clearBrowserCookies` na kopii, when po ~10 s host loguje `error` na logowaniu, then ring stoi na `continue-button`, a pole formularza nie ma fokusu.
- Given brak sesji, `limit` albo brak bramki, when biegnie kontrola, then kod 2 z powodem, a plan zapisuje „nie dotyczy”.
- Given `tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1` i `tools/check-browserhost-e2e.ps1`, when biegną po tej zmianie, then PASS.
- Given `measurements.jsonl` i log przebiegu, when czytelnik szuka 26-znakowego identyfikatora, then go nie ma.
- Given `git diff <baseline_revision> --stat`, when czytelnik go przegląda, then pliki ticketów poza tym planem są bez zmian, a `src/` i `web/page/runtime/{focus,runtime,screen,driver}.ts` też.

## Implementation Notes

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31 poleceniem z AGENTS.md. `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` brak.

**Wynik.**
- `npm ci`, `npm run contracts:generate`, `npm test` (26 plików, 958 testów), `npm run typecheck`, `npm run build:page` -- kod 0.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów. `dotnet test --no-build` -- 1844 przechodzi, 0 pominiętych. `dotnet publish` -- kod 0.
- `tools/inject-power.ps1 -SelfTest` -- kod 0, 9 przypadków.
- `tools/check-netflix-dpad.ps1` -- kod 0, dowody `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261031-185056`. Wcześniejszy przebieg `...-184254`: FAIL z jednym problemem, opis niżej.
- `tools/check-netflix-screens.ps1`, `tools/check-browserhost-action.ps1`, `tools/check-browserhost-e2e.ps1` (5 faz, 11 pass) -- kod 0, po zmianie.
- Po przebiegu: katalog kopii profilu usunięty, `apps.json` bez kafelka kontroli, brak procesu `MediaStation`.

**Żywy przebieg PASS, bramka kopii ma 4 kafelki.**
- Bez klucza po 3 s: ring na indeksie 0, 0 kliknięć, 0 kart, ten sam adres. Prawo do krawędzi i lewo do krawędzi, `down`, `up`: ring tylko na kafelkach, 0 kliknięć.
- OK na indeksie 1: `browse` za pierwszym razem. `/profiles`: klucz na indeksie 1, ring na indeksie 1.
- `inject-power.ps1 -KeepRunning`: kod 0, `cdpReconnected {trigger: renewSession}` po znaczniku, ring na indeksie 1, 0 kliknięć. OK na kafelku shella wraca z tym samym ringiem, OK daje `browse`.
- `/profiles` po wybudzeniu: `pageScreen profiles`, ring na indeksie 1. Klucz niepasujący: ring na indeksie 0.
- `/watch/1`: `watch`, potem `error`, ring na `button.color-primary`, strzałki stoją. Nieznany adres: ten sam ring, OK daje nowy dokument z `/`.
- Restart na tej samej kopii: bramka, ring na indeksie 1, klucz na indeksie 1.
- `Network.clearBrowserCookies`, `/browse`: `pageScreen error` po ok. 10 s, ring na `continue-button`, fokus poza polem formularza.
- `measurements.jsonl` i log obu uruchomień: 0 trafień wzorca 26 znaków `[A-Z0-9]`. Sprawdza to sama kontrola, a treść trafienia nie wychodzi z niej.
- Zrzuty obejrzane (`ring-profile-remembered.png`, `ring-error.png`, `ring-login.png`): biały obrys z ciemną obwódką, cały na elemencie. Zostają poza repo, bo pokazują nazwy profili.

**Odstępstwa i decyzje poza literą Design Notes.**
- `onScreen` `profiles` kasuje też `clicked`. Bez tego karta kliknięta przez OK tuż przed bramką dostawałaby ring po wyborze profilu bez klawisza, wbrew wierszowi „Po wyborze” i „pamiętana karta nie dostaje ringu”. Pilnuje tego dodatkowa mutacja.
- Brak bramki przy starcie: Design Notes mówią „kroku nie dotyczy”, a AC „kod 2”. Kontrola robi jedno i drugie: pomija kroki bramki z powodem w dowodach, biegnie dalej i na końcu daje kod 2, chyba że są problemy, wtedy 1.
- `Wait-Browse` klika sondą kafelek z ringiem, a bez ringu pierwszy. Klik pierwszego nadpisałby klucz, bo listener zapamiętuje każdy klik kafelka, i krok restartu nic by nie sprawdzał.
- `/profiles` w kroku 12 zostawia klucz niepasujący, więc sonda przywraca indeks 1 na stronie: identyfikator nie wychodzi z dokumentu.
- Stan w kontroli ma `uia` bez sufiksu kafelka. Bez tego identyfikator trafiałby do `measurements.jsonl` przez `Assert-Ring`.
- `tools/inject-power.ps1` bez zmian: przy działającym kafelku `web` warunki `Find-App` i `Get-WakeSnapshotProblems` przechodzą (kod 0 w 2 z 2 przebiegów), więc przełącznik jest niepotrzebny. Skrypt trwa ok. 105 s, bo parsuje cały log.
- Krok 11a kontroli: pierwszy przebieg dał jeden problem, ring wszedł do nagłówka na ikonie wyszukiwania, a nie na `nav-*`. To nie regresja: trzymane prawo może skończyć na ostatniej kolumnie (środek x = 1720), a góra idzie do najbliższego `x` (AD-6). Kontrola idzie teraz w lewo do linku, z tymi samymi asercjami; w przebiegu PASS: `up`, `up`, `left`, `nav-audioSubtitles`.

**Obserwacje na prawdziwej stronie, ważne dla kolejnych wpisów.**
- Stary dokument `/watch/1` przy odchodzeniu wysyła jeszcze `watch` przed `pageHello` nowego dokumentu, stąd `watch,error` także przy nieznanym adresie.
- OK na głównej akcji nieznanego adresu daje `/`, a tam bramkę (`pageScreen profiles`). Pierwszy klik sondy bywa bez skutku, drugi po 8 s wybiera profil, zgodnie z pomiarem z wpisu 7.
- Logowanie na kopii bez ciasteczek pokazuje baner cookies nad formularzem. `continue-button` ma pierwszeństwo, więc ring stoi na „Kontynuuj”, a przyciski banera nie są celem.

**Mutacje, każda oblała test, kod przywrócony (`focus-gate.test.ts`, liczba oblanych testów):** `onScreen` klika kafelek 23; OK bez ringu klika 4; ring poza kafelkami i OK klika stary element 1; bez odczytu klucza 8; bez zapisu klucza 3; `localStorage` bez `try/catch`, odczyt 2, zapis 2; `add` jest celem 1; `manage` jest celem 1; `onScreen` resetuje ring użytkownika 1; główna akcja to pierwszy `a` 6; druga akcja jest celem 2; bez `isInView` w głównej akcji 2; `continue-button` nie ma pierwszeństwa 1; strona członka ma główną akcję 1; bez `reported` 4; gałąź błędu po modalu, `onScreen` 1, `onAction` 1; `clicked` zostaje na bramce 1.

**Nie dotyczy na tym bilecie, zostaje dla odbioru epiki na UM760:** prawdziwy `limit` (bez nadzoru nie da się go wywołać, więc ring sprawdza tylko fixture `limit.html`), prawdziwe uśpienie (tu syntetyczne), fizyczny pilot, TV.

**Poprawki po review (bez żywego przebiegu: pełną weryfikację robi koordynator, tu tylko `focus-gate`, `focus-header`, `bundle.dom`).**
- `mainAction`: tylko pierwszy przycisk `--buttons`, na ekranie albo brak głównej akcji; `BUTTON` tylko, gdy `--buttons` nie ma przycisku. Główna akcja poza ekranem nie oddaje już ringu pomocy Netflixa. Wyżej w notatkach „pierwszy widoczny” dotyczy stanu sprzed tej poprawki.
- `onScreen`: gdy nie ma jedynych celów, a poprzedni `screen` to `profiles`, `limit` albo `error`, ring jest zdejmowany, także przy ponownym wysłaniu tego samego ekranu z bfcache.
- Wspólny `ringTarget` w `onAction` i `onScreen`: `focus.set(preferred(...))` i `releaseField`.
- Testy: główna akcja poza ekranem bez ringu; `limit` z tekstu `body` i przejście na `watch`; ring po terminie i przejście na `browse`; pole z fokusem pod bramką; `onScreen` przenosi ring spoza celów na bramce i na `.error-page`; capture listenera; `focus-header` bez kafelków; brak `profile-selector+tile-` w wiadomościach bundla.
- `tools/check-netflix-dpad.ps1`: krok 2 sprawdza najpierw dokument, który dał start kafelka; `Invoke-GateOk` przy zniknięciu bramki czeka na karty do `$CardsSeconds` zamiast rzucać; oczekiwanie na ring i `Confirm-Recorder` odporne na podmianę dokumentu.
- AD-6: główna akcja, wyjątek `blur()` przy ringu na jedynym celu, zdjęcie ringu po wyjściu z tych ekranów.

## Plan Change Log

## Review Triage Log

### 2026-10-31 — Review pass
- verdicts: 44 findings — high 0, medium 3, low 37, false 3, maybe-false 1
- findings:
  - `[low]` `[patch]` Blind: druga akcja dostaje ring, gdy główna jest poza ekranem — prawda, a test to zapisywał, wbrew liście Never; `mainAction` bierze tylko pierwszy przycisk `--buttons`, a poza ekranem nie ma głównej akcji.
  - `[low]` `[patch]` Blind: `limit` z tekstu `body` bez elementu błędu nie ma testu — test na `/watch` bez `video` i bez elementu błędu.
  - `[low]` `[reject]` Blind: pierwszy widoczny przycisk to lista otwarta — prawda, ale wiersz macierzy tego wymaga, bo struktura `limit` nie jest znana, a ring niczego nie klika bez OK użytkownika; zawężenie zgubiłoby prawdziwy `limit`.
  - `[medium]` `[patch]` Blind: ring z ekranu `error` po terminie zostaje na stronie członka, a OK klika go i może uruchomić tytuł — `onScreen` zdejmuje ring przy wyjściu z `profiles`, `limit` albo `error`, gdy nowy ekran nie ma celów; test `nav-home` po terminie.
  - `[low]` `[reject]` Blind: `reported` trzyma `error` przez nierozpoznane strony w tym samym dokumencie — wymaga wyjścia z `error` bez nowego dokumentu (główna akcja to `a[href="/"]`, nowy dokument) i klawisza w oknie ładowania; poprawka to nowy stan.
  - `[low]` `[reject]` Blind: brak ponawiania, gdy główna akcja powstaje po `screen` — pierwszy klawisz stawia wtedy ring i niczego nie klika, żywe przebiegi na `/watch/1`, nieznanym adresie i logowaniu dały ring bez klawisza; obserwator to nowy mechanizm, a plan świadomie go nie ma.
  - `[low]` `[reject]` Blind: klucz zapisuje klik, a nie użyty profil (PIN, klik bez skutku, `/profiles/manage`) — klik bez skutku to ten sam profil, ponawiany przez użytkownika, `/profiles/manage` jest osiągalne tylko myszą; zapis po opuszczeniu bramki to nowy stan. Ryzyko w Auto Run Result.
  - `[low]` `[reject]` Blind: skan identyfikatora może przejść bez sprawdzenia (przejście doby UTC, brak kontroli dodatniej) — prawda tylko w wąskim oknie przebiegu, a dodatkowo poszukałem po przebiegu `191701`: 0 trafień w `measurements.jsonl`; kod niczego nie wysyła, a szybki test pilnuje teraz komunikatów.
  - `[low]` `[patch]` Blind: żaden szybki test nie pilnuje, że identyfikator nie trafia do komunikatów — asercja w `bundle.dom.test.ts` na `sent` po OK.
  - `[low]` `[reject]` Blind: konto z jednym kafelkiem przerywa kontrolę, a bez bramki nie próbuje `/profiles` — konto ma 4 kafelki, kontrola kończy się kodem 2 z powodem, a to narzędzie, nie produkt.
  - `[low]` `[patch]` Blind: dokument ze startu kafelka nie ma asercji — krok 2 sprawdza go przed usunięciem klucza: ring, 0 kliknięć, 0 kart, adres po 3 s.
  - `[low]` `[patch]` Blind: `Invoke-GateOk` daje fałszywy FAIL przy wolnym wyborze — ponowienie z chronionym `Get-State`, a przy `tileCount` 0 czeka na `/browse` do `$CardsSeconds`.
  - `[low]` `[reject]` Blind: powielone sekwencje w kontroli — prawda, ale to styl całego skryptu, a szkoda ogranicza się do jego czytelnika.
  - `[low]` `[reject]` Edge: `driver.ts:291-296`, brak ponawiania — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Edge: `driver.ts:170`, ukryty albo wyłączony przycisk jako cel — `isInView` sprawdza tylko poziom, ale przyciski OneTrust mają szerokość 0, a żywy przebieg trafia we właściwe; brak dowodu na taką stronę, a poprawka to dodatkowy warunek.
  - `[low]` `[reject]` Edge: `driver.ts:180-187`, `reported` zostaje `error` — ten sam powód co wiersz Blind.
  - `[medium]` `[patch]` Edge: `driver.ts:175,291-297`, chwilowy `limit` na `/watch` zostawia ring na przycisku odtwarzacza — ta sama poprawka co wiersz Blind; test `limit`, potem `video` i `watch`.
  - `[low]` `[reject]` Edge: `driver.ts:182,226,295`, kafelek poza ekranem — pomiar ma kafelki i `add` od x = 534 do 1366 przy szerokości 1899, a rozmiar od pierwszej chwili; poprawka to dodatkowa gałąź.
  - `[low]` `[patch]` Edge: `driver.ts:226,295`, pole z fokusem pod bramką — wspólny `ringTarget` woła `releaseField`; test, AD-6 nazywa ten wyjątek.
  - `[low]` `[reject]` Edge: `driver.ts:295`, mysz i bfcache — wymaga obu naraz na bramce; poprawka to nowy stan.
  - `[maybe-false]` `[defer]` Edge: `driver.ts:229-233`, kafelek otwiera nakładkę PIN, a OK klika pod nią — sonda wybrała kafelek bez PIN; rozstrzygnie próba na profilu z blokadą. W frontmatterze `deferred`.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1:898-915`, wolne karty po wyborze — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Edge: `check-netflix-dpad.ps1:531`, `Wait-Browse` przed ringiem klika pierwszy kafelek — okno to najwyżej 100 ms od bramki, a skutkiem jest głośny FAIL kontroli, nie produktu.
  - `[low]` `[reject]` Edge: `check-netflix-dpad.ps1:268,1858`, log przez dobę UTC — ten sam powód co wiersz Blind.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1:841-844,1738`, podmiana dokumentu przy niechronionym odczycie — oczekiwania na ring w krokach błędów i `Confirm-Recorder` w `Wait-For` z `try`.
  - `[low]` `[patch]` Edge: `driver.ts:170-172`, `focus-gate.test.ts:442`, druga akcja — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Edge: `check-netflix-dpad.ps1:1061-1065`, start bez klucza — ta sama poprawka co wiersz Blind.
  - `[low]` `[patch]` Gap: `onScreen` przenoszący ring spoza celów nie ma testu — testy na bramce i na `.error-page` nad kartą z ringiem.
  - `[low]` `[patch]` Gap: faza capture nie jest przypięta — test ze `stopPropagation` na kafelku.
  - `[low]` `[patch]` Gap: `focus-header.test.ts:715`, test nie dochodzi do ścieżki nagłówka — test usuwa kafelki i sprawdza `handled`, brak ringu i kliku.
  - `[medium]` `[patch]` Gap, inne: ring z chwilowego `limit` zostaje na `watch` — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: wybudzenie nie sprowadza bramki w żadnym żywym przebiegu — prawda, `gate-woken` pokazuje ring na stojącej bramce, ale `verify` ticketu oddaje prawdziwe uśpienie odbiorowi.
  - `[low]` `[reject]` Intent: przejście na bramkę jest symulowane osobno od wybudzenia — ten sam powód; `drawGate` i `/profiles` po wybudzeniu pokrywają logikę przybycia.
  - `[low]` `[reject]` Intent: pierwsza bramka na prawdziwym profilu ma ring na pierwszym, a wybór z innego urządzenia jest niewidoczny — ticket mówi „bez niego na pierwszym”, a DOM nie ma tej informacji. Do odbioru.
  - `[low]` `[reject]` Intent: „używany” to klik, a nie skutek — ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Intent: kontrola dopuszcza 3 OK, a nie jedno — prawda, w przebiegu `191701` oba OK (`gate-ok`, `gate-back-ok`) wybrały za pierwszym razem, a pierwszy klik bardzo szybko po bramce bywa bez skutku. To zachowanie Netflixa; ring zostaje, więc kolejne OK działa. Ryzyko w Auto Run Result.
  - `[low]` `[reject]` Intent: `limit.html` jest odtworzony ręcznie — zgodne z `verify`, a porównanie należy do odbioru (Deferred w epice).
  - `[low]` `[patch]` Intent: `limit` z tekstu `body` bez testu — ta sama poprawka co wiersz Blind.
  - `[low]` `[reject]` Intent: logowanie ma ring, a `reported` z wcześniejszego ekranu nie ma testu — logowanie jest `error` według R1, a `reported` ma ten sam powód co wiersz Blind.
  - `[low]` `[reject]` Intent: wyłączne cele wychodzą z planu, a nie z ticketu — obrona: `add`, `manage` i pomoc otwierają ekrany bez celów pilota albo zewnętrzny adres, a mysz działa. Do oceny przy odbiorze.
  - `[false]` `[reject]` Intent: `onScreen` kasuje `clicked` poza tekstem ticketu — bez tego wiersz macierzy „Po wyborze” nie zachodzi, a test i mutacja to pilnują.
  - `[low]` `[reject]` Intent: krok 11a dopuszcza ring na ikonie i idzie w lewo — zachowanie AD-6 przy ostatniej kolumnie, reszta asercji bez zmian, a przebiegi `185056` i `191701` przeszły.
  - `[false]` `[reject]` Intent: kod 2 bez bramki mimo reszty PASS — wymaga tego kryterium akceptacji, a bez bramki główny dowód ticketu nie powstał.
  - `[false]` `[reject]` Intent: AD-6 zmienione poza ticketem — zadanie planu; ticket odsyła do AD-6, a spine ma zgadzać się z kodem.

## Design Notes

```ts
const TILE = 'button[data-uia^="profile-selector+tile-"]';
const ERROR_ACTION = '.error-page--content--buttons button';
const LOGIN_ACTION = 'button[data-uia="continue-button"]';
const BUTTON = 'button, [role="button"]';
const LAST_PROFILE_KEY = 'ms-netflix-last-profile';
```

**Zapamiętanie.** Listener `click` w fazie capture na `document`, dokładany raz na dokument przy pierwszym `onScreen` `profiles`: `event.target` przez `closest(TILE)` zapisuje `data-uia` kafelka. Obejmuje OK i mysz jedną ścieżką, a capture biegnie przed handlerem Netflixa. Odczyt i zapis przez `document.defaultView?.localStorage`, oba w `try/catch`. Sposób zapamiętania to sprawa drivera (AD-6), a klucz nie jest globalem.

**Cel.**
```ts
function soleTargets(document, focus): HTMLElement[] | null {
  const screen = recognize(document)?.name ?? reported; // `reported` z `onScreen`: nierozpoznany po terminie to `error`.
  if (screen === 'profiles') { tiles = all(TILE); return tiles.length ? tiles : null; }
  if (screen === 'limit' || screen === 'error') { const main = mainAction(document, focus); return main ? [main] : null; }
  return null;
}
```
`mainAction`: w elemencie `ERROR` pierwszy widoczny (`focus.isInView`) z `ERROR_ACTION`, potem z `BUTTON`. Bez `ERROR`: `null` na stronie członka (`MEMBER_PAGE`), inaczej pierwszy widoczny `LOGIN_ACTION`, potem `BUTTON`. Linki nie są główną akcją: logo jest pierwszym `a` w dokumencie. `preferred(targets)`: kafelek o zapisanym `data-uia` albo `targets[0]`.

**`onAction`**, pierwsza gałąź:
```ts
const targets = soleTargets(document, focus);
if (targets !== null) {
  const ringed = focus.current();
  if (ringed === null || !targets.includes(ringed)) { focus.set(preferred(targets)); return; }
  if (key === 'ok') { ringed.click(); return; }
  focus.move([{ key: targets[0]!.parentElement!, items: targets }], key);
  return;
}
```
`null` idzie dotychczasową ścieżką, także dla strony członka z `error`.

**`onScreen`**, po `firstScreen`, przed modalem: zapisać `reported = name`. Dla `profiles` dołożyć listener. Gdy `soleTargets` nie jest `null` i ring nie stoi na liście: `focus.set(preferred(targets))`; potem `return`. Bfcache wysyła `onScreen` jeszcze raz, więc ring użytkownika na liście zostaje. Przy `profiles`, `limit`, `error` bez celów zachowanie jak dotąd. Bez ponawiania: korzeń i kafelki powstają w jednym commicie (pomiar), a wyjątkowy brak naprawia pierwszy klawisz.

**Krok żywej kontroli, `tools/check-netflix-dpad.ps1`.** Sonda bez identyfikatorów: `$StateExpression` dostaje indeks kafelka z ringiem, liczbę kafelków, licznik kliknięć kafelków (capture na `document`, licznik na wrapperze `console.info`), indeks kafelka z klucza, `activeElement` jako `data-uia` bez sufiksu.
- **Krok bramki, przed klikami `Wait-Browse`.** Gdy start daje bramkę: sonda usuwa klucz i nawiguje na `/profiles` (nowy dokument). Po 3 s ring na indeksie 0, 0 kliknięć, 0 kart. Zrzut `ring-profile.png`. Strzałki po kafelkach, krawędź stoi, `down` i `up` stoją, `add` i `manage` bez ringu. Ring na indeksie 1. OK, najwyżej 3 razy co 8 s, bo pierwszy klik bywa bez skutku: `browse`, klucz wskazuje indeks 1 w dokumencie bramki (porównanie na stronie przed klikiem). `/profiles`, nowy dokument: ring na indeksie 1 bez klawisza, zrzut `ring-profile-remembered.png`. `inject-power.ps1 -KeepRunning`: kod 0, `cdpReconnected {trigger: renewSession}` po znaczniku, ring na indeksie 1, 0 kliknięć. OK na kafelku shella wraca na Netflixa: ring na indeksie 1; OK: `browse`. Bez bramki kroku nie dotyczy, z powodem w dowodach.
- **Dalej istniejące kroki**, od `Wait-Browse`, które zastanie już `browse`.
- **Krok ekranów błędu, przed Home.** `/profiles` po wcześniejszym wybudzeniu daje `pageScreen profiles` i ring na indeksie 1. Klucz niepasujący: `/profiles`, ring na indeksie 0. Powrót przez sondę na `/watch/1`: `error`, ring na `button.color-primary`, zrzut `ring-error.png`, strzałki stoją, bez OK. Nieznany adres: ring, OK: nowy dokument z `/`. Klik sondy na bramce, `/browse`.
- **Restart, po Home i po asercjach.** Zamknięcie aplikacji bez usuwania kopii, drugi `Start-Run`: bramka, ring na zapamiętanym. Na końcu `Network.clearBrowserCookies` na kopii, `/browse`: po terminie `error`, ring na `continue-button`, zrzut `ring-login.png`. Metoda dopisana do opisu narzędzia, nie do produktu. Sprzątanie jak dotąd.

Kod 0 = PASS, 1 = FAIL, 2 = nie dotyczy z powodem. `limit` nie da się wywołać bez nadzoru: `limit` w trakcie przebiegu daje kod 2, a porównanie z prawdziwym ekranem należy do odbioru epiki (Deferred w epice).

## Verification

Ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`), zidentyfikowane 2026-10-31. `MediaStation-PauseMeasure` w stanie `Ready`, `foreground.lock` brak przed sondą planowania. Sonda po sobie posprzątała: katalog kopii i jej procesy Edge usunięte.

**Commands:**
- `npm ci` w `web/` -- kod 0; przy świeżym worktree `npm run contracts:generate` przed typecheckiem.
- `dotnet build MediaStation.slnx -c Release` -- 0 ostrzeżeń, 0 błędów.
- `dotnet test MediaStation.slnx -c Release --no-build` -- wszystko przechodzi, 0 pominiętych.
- `npm test`, `npm run typecheck`, `npm run build:page` w `web/` -- kod 0.
- `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/inject-power.ps1 -SelfTest` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-dpad.ps1` -- kod 0 albo 2 z powodem w planie.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-netflix-screens.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-action.ps1` -- kod 0.
- `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-browserhost-e2e.ps1` -- kod 0.

**Mutacje (każda ma oblać właściwy test, kod przywrócony):** `onScreen` klika kafelek; OK bez ringu klika; ring poza kafelkami i OK klika stary element; bez odczytu klucza; bez zapisu klucza; `localStorage` bez `try/catch`; `add` jest celem; `manage` jest celem; `onScreen` resetuje ring użytkownika; główna akcja to pierwszy `a`; druga akcja jest celem; bez `isInView` w głównej akcji; `continue-button` nie ma pierwszeństwa; strona członka ma główną akcję; bez `reported`; gałąź błędu po modalu.

**Manual checks (if no CLI):**
- Obejrzeć `ring-profile.png`, `ring-profile-remembered.png`, `ring-error.png`, `ring-login.png`: biały obrys z ciemną obwódką, cały na elemencie. Zrzuty pokazują nazwy profili, więc zostają poza repo. Prawdziwe uśpienie, fizyczny pilot, TV i prawdziwy `limit` sprawdza odbiór epiki.

**Weryfikacja końcowa koordynatora, po poprawkach z przeglądu (ran on UM760: `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-31, świeża publikacja).** Ta tabela zastępuje liczby z Implementation Notes. `foreground.lock` nie istniał przed przebiegami, a `MediaStation-PauseMeasure` było w stanie `Ready`. Fizyczny pilot, TV, prawdziwe uśpienie i prawdziwy `limit`: niedostępne w tym przebiegu, sprawdza je odbiór epiki.

| Polecenie | Wynik |
|---|---|
| `npm ci`, `npm test`, `npm run typecheck`, `npm run build:page` w `web/` | kody 0; 26 plików, 964 testy przechodzą |
| `dotnet build MediaStation.slnx -c Release` | kod 0; 0 ostrzeżeń, 0 błędów |
| `dotnet test MediaStation.slnx -c Release --no-build` | kod 0; 1844 przechodzi, 0 pominiętych |
| `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` | kod 0 |
| `tools/inject-power.ps1 -SelfTest` | kod 0; 9 przypadków |
| `tools/check-netflix-dpad.ps1` | kod 0, PASS; `netflix-dpad-evidence-20261031-191701` |
| `tools/check-netflix-screens.ps1` | kod 0, PASS; `netflix-screens-evidence-20261031-192207` |
| `tools/check-browserhost-action.ps1` | kod 0, PASS; `browserhost-action-evidence-20261031-192323` |
| `tools/check-browserhost-e2e.ps1` | kod 0, 5 faz, 11 pass, 0 fail, 0 skipped; `browserhost-e2e-20261031-192342` |
| `git diff --stat <baseline_revision>` na `src`, `web/page/runtime/{focus,runtime,screen,driver}.ts`, `tools/inject-power.ps1` | pusto |

`measurements.jsonl` przebiegu `191701`: 0 trafień 26-znakowego identyfikatora, sufiksu `tile-` i `http`. Po przebiegach nie ma działającego MediaStation, kopii profilu ani `apps.json.restore-bak`.

Zrzuty obejrzane z przebiegu `191701`: `ring-profile.png` (ring cały na pierwszym kafelku, obok `add` i `manage` bez ringu), `ring-login.png` (ring cały na „Kontynuuj”, baner cookies nad formularzem bez ringu), `ring-error.png` (ring na głównej akcji, ale przycisk jest biały, więc biały obrys zlewa się z nim, a widać głównie większy kształt przycisku). `ring-profile-remembered.png` obejrzał wykonawca w pierwszym przebiegu, a w tym nie był otwierany. Zostają poza repo, bo pokazują nazwy profili.

Mutacje: 17 z pierwszej wersji kodu oblanych (Implementation Notes), a nowe zachowania z przeglądu (warunek ringu spoza celów, capture, zdjęcie ringu, `releaseField`, dwa warianty wyboru głównej akcji) oblane na kodzie końcowym. Listy z pierwszej wersji nie powtórzono na kodzie końcowym. Gałęzie kodu 2 kontroli (brak sesji, `limit`, brak bramki) nie wystąpiły, więc nie były wykonane na żywo.

## Auto Run Result

Status: built. Maszyna: UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`). Ticket nie jest oznaczony jako `done`: robi to orkiestrator. Pilota, TV, prawdziwego uśpienia i prawdziwego `limit` nie było, więc sprawdza je odbiór epiki.

**Podsumowanie.** Na bramce profili ring stoi bez klawisza na ostatnio wybranym profilu, a bez zapamiętania na pierwszym. Tylko OK użytkownika na kafelku z ringiem wybiera profil, także po wybudzeniu. DOM Netflixa nie oznacza ostatniego profilu, więc driver zapisuje `data-uia` klikniętego kafelka w `localStorage` strony. Na `limit` i `error` ring stoi bez klawisza na głównej akcji, na logowaniu na „Kontynuuj”, a strona członka zgłoszona jako `error` zostaje przy zwykłych rzędach. Wyjście z tych ekranów zdejmuje ring.

**Pliki.**
- `web/page/drivers/netflix/driver.ts` -- zapamiętanie, cele bramki, główna akcja, gałęzie `onAction` i `onScreen`.
- `web/page/drivers/netflix/focus-gate.test.ts` (nowy) -- macierz planu na fixture'ach, przez cały runtime.
- `web/page/drivers/netflix/focus-header.test.ts` -- test bramki bez kafelków, bo z kafelkami nie dochodzi już do nagłówka.
- `web/page/runtime/bundle.dom.test.ts` -- bramka na zbudowanym bundlu, identyfikator nie trafia do komunikatów.
- `tools/check-netflix-dpad.ps1` -- kroki bramki, wybudzenia, ekranów błędu, restartu i logowania; numeracja 1-14.
- `architecture-mediastation/architecture-mediastation.md`, `.memlog.md` -- AD-6, decyzje, pomiary.

**Wyniki przeglądu.** 44 zgłoszenia: 0 high, 3 medium, 37 low, 3 false, 1 maybe-false. Bez `intent_gap` i `bad_plan`. Każde zgłoszenie ma wiersz w Review Triage Log.
- Poprawione: 1 wpis `medium` (ring zostający po `limit` albo `error`, 3 wiersze) i 10 wpisów `low` (druga akcja jako cel; `limit` z tekstu bez testu; identyfikator w komunikatach bez testu; start bez asercji; wolny wybór w `Invoke-GateOk`; niechroniony odczyt przy podmianie dokumentu; `releaseField` pod bramką; `onScreen` z ringiem spoza celów bez testu; capture bez testu; nieaktualny test nagłówka).
- Odroczone: 1, nakładka PIN na zablokowanym profilu (`maybe-false`, `medium` jeśli prawda), w `deferred`.
- Odrzucone jako `low`, z powodem w Triage Log: lista otwarta pierwszego przycisku; `reported` po wyjściu z `error` (3 wiersze); brak ponawiania (2 wiersze); klik zamiast użycia (2 wiersze); skan identyfikatora przez dobę UTC (2 wiersze); konto z jednym kafelkiem; powielone sekwencje; ukryty albo wyłączony przycisk; kafelek poza ekranem; mysz i bfcache; `Wait-Browse` przed ringiem; wybudzenie i przejście symulowane osobno (2 wiersze); pierwsza bramka na prawdziwym profilu; 3 próby OK; ręczny `limit.html`; wyłączne cele z planu; krok 11a.
- Odrzucone jako `false`: `clicked` poza ticketem; kod 2 bez bramki; AD-6 poza ticketem.

**Follow-up review: nie.** Pierwszy przebieg poprawił 0 high, 1 wpis medium i 10 wpisów low, a próg to `high` albo dwa wpisy `medium`.

**Weryfikacja.** Tabela końcowa w Verification: 964 testy `web`, 1844 testy .NET, build, typecheck, publikacja, cztery żywe kontrole z kodem 0, w tym `inject-power.ps1` z `cdpReconnected {trigger: renewSession}`, mutacje i obejrzane zrzuty.

**Ryzyka, które zostają.**
- Prawdziwy `limit` nie był widziany: ring sprawdza fixture odtworzony ręcznie. EXPERIENCE nazywa główną akcję „Spróbuj ponownie”, a nikt nie porównał tego z ekranem.
- Żaden żywy przebieg nie ma wybudzenia, które samo sprowadza bramkę. `gate-woken` pokazuje ring na stojącej bramce, a `/profiles` po wybudzeniu to nawigacja sondy.
- Pierwszy klik zaraz po pojawieniu się bramki bywa bez skutku: w przebiegu `191701` po przejściu na `/` klik sondy po ok. 2 s nie zadziałał, a drugi po 8 s tak. Ring zostaje, więc kolejne OK działa, ale „jednym OK” z EXPERIENCE może wtedy nie zachodzić.
- Na białym przycisku głównej akcji błędu biały obrys ringu zlewa się z przyciskiem, zgodnie z tokenem. Czytelność z 3 m ocenia odbiór na TV.
- Pierwsza bramka na prawdziwym profilu ma ring na pierwszym kafelku, bo klucza jeszcze nie ma. Wybór profilu innym urządzeniem, menu profilu na `/browse` albo klik kafelka bez skutku nie odpowiadają ostatniemu użytemu profilowi.
- Brak ponawiania: gdyby cel powstał po `screen` albo strona przerysowała ring, ring wraca przy pierwszym klawiszu, bez kliku.
- Zdjęcie ringu biegnie też przy `resend` z bfcache na stronie `error` bez celów: ring na zwykłych rzędach znika do następnego klawisza.
- Baner cookies na logowaniu nie jest osiągalny pilotem.
- Kafelki na `/profiles/manage` też są celem, a tamtejszy klik myszą nadpisuje klucz. Pilot tam nie dojdzie, bo `manage` nie jest celem.
- Gałęzie kodu 2 kontroli nie były wykonane na żywo.
