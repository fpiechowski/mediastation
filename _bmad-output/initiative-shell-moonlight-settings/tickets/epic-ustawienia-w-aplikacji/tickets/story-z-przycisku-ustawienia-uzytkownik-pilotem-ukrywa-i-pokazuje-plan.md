---
title: 'Z przycisku „Ustawienia” użytkownik pilotem ukrywa i pokazuje kafelek'
type: feature
ticket: '5'
created: '2026-12-24'
status: draft
baseline_revision: ''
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
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/DESIGN.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/mockups/key-settings-tiles.html
warnings: []
deferred: []
---

<intent-contract>

## Intent

**Traces:** E01-REQ-04, E01-REQ-05, E01-REQ-06, E01-REQ-09, E01-REQ-10, E01-REQ-13, E01-REQ-14, E01-REQ-17, E01-REQ-18, OKR-1, INV-1, INV-2, INV-5, INV-7, INV-8

**Problem:** Użytkownik nie może ukryć kafelka z pilota, bo MediaStation nie ma ekranu ustawień. Zapis wyborów ma też trzy luki: przerwana podmiana gubi plik (DW-591), nieudany zapis migracji gubi imię i język (DW-590), a nieudany sygnał gotowości zamyka zapis także poza okresem próbnym.

**Approach:** Shell dostaje przycisk „Ustawienia”, ramę ustawień, sekcję Kafelki i stronę kafelka. Core trzyma ukrycie w swoim stanie, zmienia je dopiero po udanym zapisie i wysyła Shellowi komunikaty `settings` i `settingResult`. Store, bramka gotowości i pierwsza zmiana działają według AD-24. Teksty nowych ekranów pochodzą ze słowników `pl` i `en`, a lewy klik działa jak OK.

## Boundaries & Constraints

**Always:**
- INV-1: MediaStation stosuje zmianę ustawienia od razu. Ten ticket robi to bez restartu ekranu (AD-25).
- INV-2: kreator użyje tych samych ekranów. Panel i wiersze nie wiedzą, co stoi w lewej kolumnie.
- INV-5: aktualizacja zachowuje kafelki i logowanie do Netflixa. Przy pustych wyborach snapshot ekranu głównego jest taki jak przed ticketem.
- INV-7: `apps.json`, `input.json` i `settings.json` zostają bajt w bajt takie same. MediaStation dalej je czyta.
- INV-8: ticket spełnia linie Constraints specu MVP, których inicjatywa nie zmienia.
- Orchestrator zmienia wartość dopiero po `PreferencesChanged`. Nieudany zapis zostawia starą wartość.
- `preferences.json` pisze tylko `PreferencesStore`. Nieznane pola zostają w pliku.
- Core wysyła kod błędu i parametry, a nie zdanie. Zdanie składa Shell ze słownika.
- Shell zmienia fokus tylko w czystym reducerze. Fokus ma klucz po id, nigdy po indeksie. Na ekranie jest najwyżej jeden fokus.
- Czas w Store, w Core i w testach pochodzi ze wstrzykniętego `TimeProvider`.
- Testy biegną z filtrem `Category!=Desktop`.

**Never:**
- Kolejność kafelków (ticket 1.6), nazwa kafelka, pole tekstowe i imię (1.7), sekcja Ogólne (1.7 i 1.8).
- „Dodaj kafelek”, usuwanie, wybór zakładki, `elevated` (epic-wlasne-kafelki). `configRecovery` i kod 19 (epic-pilot-wersja-i-naprawa). `moonlight-session`, `link` i domyślnie ukryty `moonlight-app` (epic-hosty-moonlight).
- `SetAppRegistry` i `AppNotRegistered`: ukrycie i pokazanie ich nie używa (AD-25, tabela skutków).
- Tłumaczenie starych ekranów (epic-wersja-angielska). DW-592, DW-593 i DW-594.
- `File.Replace` w `PreferencesStore`; odczyt `.bak`, `.tmp` albo `last-good\` przy starcie.
- Nowy klucz w plikach technicznych. Lista ustawień w snapshocie.
- Nowa komenda w `tools/cdp.mjs` i osłabienie zakazu `Input.*` w trybie `fixture` (AD-19).
- Live check, aplikacja, Edge z oknem i konto Netflix.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| E01-REQ-09 | Przycisk | Ekran główny z ofertą aktualizacji i bez niej | „Ustawienia” stoi między przyciskiem aktualizacji i zegarem; oferta go nie przesuwa | brak |
| E01-REQ-09 | Fokus w nagłówku | Góra z zakładek; Lewo; Prawo; Dół | „Ustawienia”; „Zaktualizuj”, gdy jest oferta, a bez niej bez zmian; „Ustawienia”; aktywna zakładka | brak |
| E01-REQ-09 | Oferta znika | Fokus na „Zaktualizuj”, snapshot bez oferty | Fokus na „Ustawienia” | brak |
| E01-REQ-09 | Wejście i lista | OK na „Ustawienia” | Sekcja Kafelki z treścią, fokus na liście sekcji; Góra i Dół stają na krańcu listy | brak |
| E01-REQ-09 | Panel | Prawo albo OK na sekcji; potem Lewo albo Wstecz | Fokus na zapamiętanym wierszu, za pierwszym razem na pierwszym; potem lista sekcji | Panel bez wierszy: fokus zostaje na liście |
| E01-REQ-09 | Wyjście | Wstecz z listy albo OK na „Ekran główny” | Ekran główny, fokus na „Ustawienia” | brak |
| E01-REQ-09 | Podstrona | Strona kafelka: Lewo; Wstecz | Nic; sekcja Kafelki z fokusem na tym samym wierszu | brak |
| E01-REQ-09 | Home | Home z listy, panelu, strony kafelka i dialogu | Ekran główny, fokus na „Ustawienia”; dialog nic nie zmienia | brak |
| E01-REQ-10, OKR-1 | Ukrycie, aplikacja nie działa | `changeSetting` z `setTileHidden{netflix, true}`, stan `NotRunning` | `ApplyPreferenceChange`; po `PreferencesChanged` snapshot bez kafelka, `settings` z `hidden: true`, `settingResult ok`; w pliku `tiles.netflix.hidden = true` | Wiersz „Nieudany zapis” |
| E01-REQ-10, OKR-1 | Pokazanie | Ukryty kafelek, `hidden: false` | Kafelek w snapshocie na starym miejscu, w pliku `false` | Wiersz „Nieudany zapis” |
| E01-REQ-10 | Dialog | Aplikacja w `background`, OK na przełączniku | Dialog „Ukryć kafelek?” z fokusem na „Anuluj”, bez Intentu; „Anuluj” i Wstecz: nic się nie zmienia | brak |
| E01-REQ-10 | Zgoda | `background`, zgoda, potem `ProcessExited` | Kolejno: `prepareClose` (tylko `web`), `StopApp`, koniec procesu, `ApplyPreferenceChange`, zniknięcie kafelka | Następny wiersz |
| E01-REQ-10 | Nieudane zamknięcie | Timeout `Stopping`; inna aktywna aplikacja; stan `Starting` albo `Foreground` | Kafelek zostaje, bez `ApplyPreferenceChange`; `settingResult{ok: false, appCloseFailed, name}`; przełącznik wraca i stoi tekst z EXPERIENCE | Tekst stoi do następnej zmiany albo do zamknięcia ustawień |
| E01-REQ-10 | Stop w toku | `Stopping` po `CloseApp`, przychodzi ukrycie | Ukrycie czeka na koniec tego samego stopu; drugi `StopApp` nie powstaje | Stop w ramach restartu: `appCloseFailed` |
| E01-REQ-10 | Ukryty nie startuje | `LaunchApp` ukrytego kafelka; start App z ukrytym kafelkiem | Intent odrzucony z wpisem `intentIgnored`; brak `ProbeExisting` dla tego wpisu | brak |
| E01-REQ-10 | Zła prośba | Nieznany `appId`; pusty `changeId`; nieznany `kind` | Nieznany `appId`: `settingResult{ok: false, unknownTile}`; dwa ostatnie most odrzuca z wpisem w logu | Brak zmiany stanu |
| E01-REQ-10 | Pusta zakładka | Jedna zakładka bez kafelka; żadnego kafelka | Zdanie pustej zakładki z EXPERIENCE; przy braku kafelków `focusRequest.default` stawia fokus na „Ustawienia” | brak |
| E01-REQ-10 | Kafelek z fokusem znika | Fokus na kafelku, snapshot już go nie ma | Pierwszy kafelek zakładki, a bez kafelków rząd zakładek | brak |
| E01-REQ-18 | Zapis udany | `settingResult ok` przy otwartych ustawieniach | „Zapisano” przez 3 s w miejscu `update-status`; nowy zapis liczy 3 s od nowa | brak |
| E01-REQ-18 | Nieudany zapis | `CommandFailed{PreferencesWriteFailed}` | Przełącznik wraca, stoi „Nie udało się zapisać. Spróbuj jeszcze raz.” | brak |
| E01-REQ-14 | Klik | Lewy klik na zakładce, kafelku, pozycji menu, przycisku, sekcji, wierszu i przycisku dialogu | Fokus na tym elemencie i ten sam Intent co po OK | Prawy i środkowy przycisk: nic |
| E01-REQ-14 | Klik bez skutku | Ruch wskaźnika; klik pod dialogiem albo menu; klik przy `shellOsk` | Fokus i Intenty bez zmian | brak |
| E01-REQ-06 | Przerwany zapis (DW-591) | Dom z `preferences.json`; kopia `config\` przed każdym krokiem i po ostatnim | `ConfigLoader.Load` na kopii daje całą starą albo całą nową treść, `InitialPreferences` = `null` | brak |
| E01-REQ-06 | Sam `.bak` i `.tmp` | Folder bez `preferences.json` i bez plików technicznych | Start jak nowa instalacja | brak |
| E01-REQ-06 | Udany zapis | Plik istnieje | Nowa treść; `.bak` ma bajty przeczytane z dysku; brak `.tmp` | brak |
| E01-REQ-06 | Zajęty plik | Plik otwarty w pierwszej próbie; plik otwarty w trzech próbach | Zapis udany; `PreferencesWriteFailed`. Odstęp prób 200 ms z zegara | Stara treść zostaje, brak `.tmp` |
| E01-REQ-06 | Krok `.bak` pada | Folder pod nazwą `preferences.json.bak` | `PreferencesWriteFailed`, stary plik bez zmian | Brak `.tmp` |
| E01-REQ-06 | Pierwsza zmiana (DW-590) | Zapis migracji nieudany, potem ukrycie | Jeden zapis z „Eliza”, `pl`, `done` i `tiles` | Gdy i on padnie, następna zmiana znów niesie wartości startu |
| E01-REQ-06 | Zły `tiles` w pliku | `tiles` nie jest obiektem; wpis nie jest obiektem; `hidden` nie jest `bool` | Kafelek widoczny i `warn preferenceIgnored {path}`; zapis zamienia tylko złą wartość na swojej ścieżce | brak |
| E01-REQ-04 | Sygnał nieudany poza próbą | Brak `install.json`; brak pliku próby; plik próby innej wersji | `OpenWrites`, `last-good\`, `ReadinessReported`; `warn preferencesWritesOpenedWithoutSignal`; bez `install.json` plik próby nie jest czytany | brak |
| E01-REQ-04 | Sygnał nieudany w próbie | Plik próby tej wersji; plik nieczytelny albo niepoprawny | `config\` bajt w bajt taki sam do końca procesu; `warn preferencesWritesHeld` z `probation` albo `probationUnreadable` | Każda zmiana daje `PreferencesWriteFailed` |
| E01-REQ-04 | `SupervisorRun` | Sztuczne dziecko i czas, sygnał nieudany | W próbie: trzy starty, rollback, `config\` bez zmian; poza próbą: dziecko żyje ponad 120 s i zapis się udaje | brak |
| E01-REQ-13 | Zły słownik | Klucz tylko w `pl`; różne parametry; kod używa klucza, którego nie ma | Build kończy się błędem, który podaje klucz | brak |
| E01-REQ-13 | Język | `pl`, `en`, `auto` przy polskim i innym Windows | `pl`, `en`, `pl`, `en` | brak |

</intent-contract>
