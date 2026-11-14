---
title: 'Utracony key-up nie zamraża połkniętej strzałki ani long OK'
type: 'bugfix'
ticket: '10'
created: '2026-11-14'
status: 'built'
baseline_revision: 'a890b095080b4c09f17e4867722b098d6a7c390f'
route: 'full'
route_source: 'auto'
risk: 'low'
review: 'thorough'
review_source: 'pinned'
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context:
  - '{project-root}/_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md'
warnings: [oversized]
deferred: []
---

<intent-contract>

## Intent

**Problem:** Po utraconym key-up (blokada sesji w trakcie trzymania) połknięta strzałka z siatką `repeat` zostaje w `InputHolds.Held` jako autorepeat i każdy następny key-down jest połykany bez Action; wpis rejestru DW-223 mówi też, że reguła „jeden termin `long`” i domykanie czekającego `long` są zapisane dwa razy (`InputPolicy.OnKey`, `GamepadPolicy`), a `InputHolds` wystawia mutowalne `Held` i `Pending`. AD-8 (kierunek DW-6, 2026-11-14 (auto)) dodaje, że zmiana `mode` kończy bez emisji `repeat` i oczekujący `long` klawiszy wciśniętych w poprzednim trybie.

**Approach:** Siatka `MaxRepeatHoldMs` obejmuje każdy wpis `Held` (także połkniętą strzałkę i wpis z oczekującym `long`): key-down starszy niż próg zaczyna nowe naciśnięcie i zwalnia czekający `long` tego klawisza. Cała reguła `long` i zwalniania wpisów mieszka w `InputHolds` jako operacje (`TryArmLong`, `Release(id)` i pokrewne), bez wystawiania kolekcji; `InputHolds` zna ostatni `mode` i przy jego zmianie kończy siatki i `long` bez emisji, a decyzja połknięcia key-up zostaje w wpisie.

## Boundaries & Constraints

**Always:** Decyzja połknięcia zapada na key-down i rządzi key-upem i autorepeatem także po zmianie trybu (AD-8). Czas tylko przez `TimeProvider` i czas zdarzenia (AD-14). Jedno odczytanie kopii routingu na zdarzenie. Zachowanie Home, Back, OK, Keyboard (siatka `MaxRepeatHoldMs` jak dziś) i `HidHeld` bez zmian. Nowe komentarze w kodzie po angielsku.

**Never:** Reset przy ponownej rejestracji hooka i watchdog (InputHub nie rejestruje hooka ponownie; zostaje otwarte w DW-6). Bez zmian w `InputHub`, App, kontraktach, `web/` i `tools/`. Bez kontroli na żywo Netflixa i bez blokady sesji, zasilania i ekranu: utracony key-up tylko w testach. Bez zmiany `NextDeadline`, `PassDecision` i publicznych sygnatur `InputPolicy`.

## I/O & Edge-Case Matrix

| Scenariusz | Stan / wejście | Oczekiwane zachowanie | Błąd |
|---|---|---|---|
| Strzałka bez key-up, `shell`, `app`+`web`, `osk` | key-down, repeat, brak key-up, key-down po > `MaxRepeatHoldMs` | repeat ustaje po progu; ten key-down daje `press` i nową siatkę | bez błędu |
| Autorepeat w oknie progu | key-down w progu lub przed (≤ `MaxRepeatHoldMs`) | nadal autorepeat: połknięty, bez Actions | bez błędu |
| Long OK bez key-up, `shell` i `osk` | key-down OK, `long` po progu, brak key-up, key-down po > `MaxRepeatHoldMs` | nowe naciśnięcie: czeka na nowy `long` albo key-up | bez błędu |
| Nieświeży wpis ma czekający `long` | wpis z `Pending` starszy niż próg, nowy key-down | `Pending` zwolniony (`Release`), nowy key-down uzbraja własny `long` | bez błędu |
| Pad: strzałka i OK, ta sama siatka | przycisk wciśnięty > próg, zwolnienie, nowe naciśnięcie | repeat ustaje po progu; po zwolnieniu nowe naciśnięcie daje `press` i nową siatkę | bez błędu |
| Zmiana `mode` w trakcie trzymania (klawiatura i pad) | strzałka z siatką albo OK z oczekującym `long`, potem `mode` inny | `repeat` i `long` ustają bez emisji; key-down w nowym trybie zostaje połknięty jak decyzja, key-up bez `press` | bez błędu |

</intent-contract>

## Code Map

- `src/MediaStation.Core/Input/InputHolds.cs` -- siatka wspólna dla klawiatury i pada; `Held` i `Pending` (mutowalne) znikają z powierzchni, wchodzą operacje: `TryGet`/`Contains`, `Begin` (wpis z `NewHeldKey`), `TryArmLong`, `Release(id)` (zwraca wpis i zwolniony `PendingLong`), `IsStale(held, timeMs)`, `TakeDueLong(now)`, `ReleaseGamepadIf(isPressed)` i `DropGamepad()`, `SyncMode(mode)`. `NextDeadline`, `CollectRepeats`, `IsRepeatable`, `NewHeldKey` zostają.
- `src/MediaStation.Core/Input/InputPolicy.cs` -- `OnKey` (l. 192-282): nieświeży wpis (> `MaxRepeatHoldMs`) zwalnia też czekający `long`; rozgałęzienie `!autorepeat.Swallow || !IsRepeatable` znika; wołania `Pending`/`Held` idą przez operacje. `OnTimer` (l. 423): `SyncMode`, `TakeDueLong`. Komentarze o strzałce „połkniętej do key-up” poprawić.
- `src/MediaStation.Core/Input/GamepadPolicy.cs` -- `DropGamepadState`, `ReleaseGamepadButtons`, `PressGamepadButtons` na operacjach `InputHolds`; `Decide` czyta kopię routingu raz i woła `SyncMode`, `PressGamepadButtons` dostaje ją parametrem.
- `tests/MediaStation.Core.Tests/InputPolicyTests.LongPressRepeat.cs`, `InputPolicyTests.cs`, `GamepadPolicyTests.cs` -- istniejące testy siatki i `long`; trzy asercje zmieniają znaczenie, bo ticket odwraca ich założenie: `Missing_key_up_stops_repeats_after_max_hold_and_keeps_the_key_swallowed` (key-down po progu zaczyna naciśnięcie), `Course_change_during_hold_keeps_key_up_and_autorepeat_swallowed_and_the_repeat_grid_alive` i `Mode_change_during_hold_keeps_press_decision_and_repeat_grid` (siatka kończy się przy zmianie trybu); żadnego innego testu nie ruszać.
- Nie zmieniać: `InputPolicy.PassDecision`, `HidHeld`, `InputHub` (App), kontrakty `Action`/`SetInputRouting`.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.Core/Input/InputHolds.cs` -- operacje zamiast `Held`/`Pending`, `IsStale`, `SyncMode` -- DW-223 i DW-6
- [ ] `src/MediaStation.Core/Input/InputPolicy.cs` -- `OnKey` i `OnTimer` na operacjach; zwolnienie `Pending` przy nieświeżym wpisie; `SyncMode` -- DW-6, AD-8
- [ ] `src/MediaStation.Core/Input/GamepadPolicy.cs` -- te same operacje, jedno odczytanie kopii na migawkę -- DW-223
- [ ] `tests/MediaStation.Core.Tests/*` -- nowe testy z macierzy (klawiatura: `shell`, `app`+`web`, `osk`; long OK `shell` i `osk`; pad: strzałka i OK; zmiana `mode`; brak mutowalnych kolekcji w `InputHolds` przez refleksję), trzy testy z Code Map przepisane
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-6: nota zakresu zamkniętego (siatka strzałki i `long`, zmiana `mode`) i otwartego (reset przy ponownej rejestracji hooka); DW-223: `Update` z wynikiem i `status: done`
- [ ] `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` oraz `.memlog.md` -- AD-8: „Kierunek DW-6” oznaczony jako zbudowany `[ticket 8.10]`, wpis `event` (reguła „Zmiana AD w budowie”)

**Acceptance Criteria:**
- Given strzałka w `shell`, `app`+`web` albo `osk` trzymana bez key-up, when mija `MaxRepeatHoldMs` i przychodzi key-down, then repeat wcześniej ustał, a key-down daje `press` i nową siatkę; w progu i przed nim zostaje autorepeat połknięty bez Actions.
- Given OK w `shell` albo `osk` z oczekującym `long` i bez key-up, when po progu przychodzi nowy key-down, then daje nowe naciśnięcie (`long` po progu albo `press` na key-up), a stary `Pending` nie blokuje terminu.
- Given ten sam przebieg z pada (strzałka, OK), when przycisk jest zwolniony i wciśnięty ponownie po progu, then repeat ustał po progu, a nowe naciśnięcie daje `press` i nową siatkę.
- Given `mode` zmienia się w trakcie trzymania strzałki albo OK, when mija termin siatki albo `long`, then nie ma `repeat` ani `long`, a key-up nie daje `press` i idzie za decyzją key-down.
- Given `InputHolds`, then nie ma w nim składowej innej niż prywatna typu kolekcji ani publicznego settera stanu trzymań (test refleksji).
- Given `dotnet test`, then przechodzą wszystkie dotychczasowe testy poza trzema przepisanymi z Code Map.

## Implementation Notes

Trasa `full`: zmiana ok. 150–250 linii w trzech plikach i testach; refaktor DW-223 z `InputHolds` jako jedynym właścicielem reguły `long`.

## Plan Change Log

## Review Triage Log

### 2026-11-14 — Review pass
- verdicts: 15 findings (wiersze łączą ten sam problem zgłoszony przez kilka soczewek; intent-alignment dał odczyty opisowe, jego rozbieżności są w dwóch wierszach) — high 0, medium 1, low 10, false 4, maybe-false 0
- findings:
  - `[low]` `[patch]` (blind) komentarze i XML docs dodane w tym diffie po polsku — przetłumaczone na angielski (tylko dodane i przepisane linie); poprawka: komentarze, dokumentacja i nagłówek sekcji w `InputHolds`, `InputPolicy` i testach.
  - `[low]` `[reject]` (blind, edge) `SyncMode` nie widzi zmiany `AppType` w obrębie tego samego `mode` — AD-8 mówi „zmiana `mode`”, Design Notes planu przyjmują samo `InputMode`; decyzja pozostaje i jest w handoffie.
  - `[low]` `[reject]` (blind, edge) zmiana `mode` A→B→A między dwoma zdarzeniami nie jest widoczna — wpis powstał w A i w A zostaje, więc jego siatka jest zgodna z bieżącym trybem; poprawka wymagałaby śledzenia `epoch` (nowa gałąź), a przypadek jest rzadki.
  - `[false]` `[reject]` (blind) „fałszywe Actions co 60 s przy naprawdę trzymanym klawiszu” — to granica z AD-8 i Design Notes, taka sama jak dla Home, Back i OK przed zmianą; nie jest regresją.
  - `[low]` `[reject]` (blind, verification-gap) testy pada „po progu” nie ćwiczą reguły nieświeżości — pad nie ma zgubionego key-up (zwolnienie to brak przycisku w migawce), udokumentowane w planie i AD-8; nazwy dwóch testów pada poprawione (bez zmiany logiki).
  - `[low]` `[reject]` (blind) test refleksji sprawdza kształt, nie zachowanie — to dokładnie warunek `verify` („InputHolds nie wystawia mutowalnych kolekcji”).
  - `[low]` `[reject]` (blind) brak logu przy zwolnieniu nieświeżego wpisu — pre-existing (stara gałąź też nie logowała), InputPolicy jest czystą polityką bez loggera.
  - `[medium]` `[patch]` (blind, verification-gap) brak testu gałęzi `TryArmLong == false` (drugi OK równolegle) i zwolnienia nieświeżego wpisu przy cudzym `Pending` — dodane dwa testy w `InputPolicyTests.StaleHold.cs` (drugi OK z pada przy trzymanym Enterze; zwolnienie nieświeżego wpisu Back przy `long` pada), poprawka zastosowana, `dotnet test` zielone.
  - `[low]` `[reject]` (blind) alokacja delegatu i list w migawce pada — pad odpytywany rzadko, brak mierzalnego skutku.
  - `[low]` `[reject]` (blind, edge) `NextDeadline` zostaje nieaktualny między zmianą `mode` a następnym zdarzeniem — skutek to jedno puste wybudzenie timera, `OnTimer` synchronizuje i nic nie emituje; poprawka wymagałaby mutacji w getterze.
  - `[false]` `[reject]` (edge) `IsStale` przy ujemnej różnicy czasu (zawinięcie DWORD) — `RawInputReader`/hook normalizują czas przez `_clock.Normalize` (monotoniczny `long`), więc różnica nie jest ujemna.
  - `[false]` `[reject]` (edge) `SyncMode` nie woła się przed wczesnymi powrotami (wstrzyknięte, niezmapowane klawisze) — te zdarzenia nie dotykają siatki, a następny zmapowany klawisz i timer synchronizują.
  - `[low]` `[reject]` (edge, claim) claim „każdy wpis powstał w bieżącym trybie” nie obejmuje A→B→A i zmiany `AppType` — to te same dwa przypadki co wyżej, z tym samym uzasadnieniem.
  - `[low]` `[reject]` (intent-alignment, opis) zmiana `mode` nie jest w opisie ani `verify` wpisu, a „testy bez zmian” nie jest dosłownie prawdą — AD-8 wprost zleca ten kierunek budowie 8.10, cztery przepisane testy odwracają założenia, które ticket i AD odwracają (zapisane w planie).
  - `[false]` `[reject]` (intent-alignment, opis) „diff nie zawiera zmiany ledgera” — diff przeglądu objął tylko `src` i `tests`; DW-6 `Update` i DW-223 `Update` są w `deferred-work.md` (zweryfikowane osobno).

## Design Notes

- Zakres zmiany `mode`: samo `InputMode` (nie `AppType` ani `epoch`); `InputHolds` pamięta ostatni widziany `mode` i jest z nim zsynchronizowane przed każdym uzbrojeniem (key-down, migawka pada, timer), więc każdy wpis w `Held` powstał w bieżącym `mode`, a zmiana kończy ich siatki i `Pending` bez emisji. Wpis zostaje, żeby key-up i autorepeat szły za decyzją key-down.
- Pad nie ma „utraconego key-up”: stan XInput jest odpytywany, a zwolnienie to brak przycisku w migawce, więc reguła nieświeżości dotyczy klawiatury; wspólne są siatka, `Release(id)` i `SyncMode`.
- Granica pozostaje jak przy Home: naprawdę trzymany klawisz z autorepeatem systemu daje nowe naciśnięcie co `MaxRepeatHoldMs` (60 s).

## Verification

**Commands:**
- `Get-Process notepad -ErrorAction SilentlyContinue` -- expected: brak procesów przed `dotnet test`
- `dotnet test tests/MediaStation.Core.Tests` -- expected: zielone, nowe testy macierzy widoczne w wyniku
- `dotnet test` -- expected: zielone w całym rozwiązaniu

**Manual checks (if no CLI):**
- Przejrzeć diff: `InputHolds` bez publicznych kolekcji, `Pending` i `Held` nie występują poza `InputHolds`.

## Auto Run Result

**Status:** built, maszyna UM760 (MEDIASTATION / F7BSI / EliteMini Series), 2026-11-14.

**Zmiana:** `InputHolds` jest jedynym właścicielem reguły „jeden termin `long`” i zwalniania wpisów (`Begin`, `TryArmLong`, `Release(id)`, `IsStale`, `TakeDueLong`, `ReleaseGamepadIf`, `DropGamepad`, `SyncMode`); `Held` i `Pending` są prywatne (DW-223). Key-down starszy niż `MaxRepeatHoldMs` zaczyna nowe naciśnięcie także dla połkniętej strzałki i OK z oczekującym `long`, a zwalnia czekający `long` starego wpisu (DW-6). Zmiana `InputMode` kończy bez emisji `repeat` i `long` klawiatury i pada (AD-8, kierunek DW-6).

**Pliki:**
- `src/MediaStation.Core/Input/InputHolds.cs` — operacje zamiast mutowalnych kolekcji, `IsStale`, `SyncMode`.
- `src/MediaStation.Core/Input/InputPolicy.cs` — `OnKey`/`OnTimer` na operacjach, nieświeży wpis zwalnia `long`, `SyncMode`.
- `src/MediaStation.Core/Input/GamepadPolicy.cs` — te same operacje, jedno odczytanie kopii routingu na migawkę.
- `tests/MediaStation.Core.Tests/InputPolicyTests.StaleHold.cs` (nowy), `InputPolicyTests.cs`, `InputPolicyTests.LongPressRepeat.cs`, `GamepadPolicyTests.cs` — testy macierzy, trzy przepisane testy (odwrócone założenia ticketu i AD-8) i jeden przemianowany.
- `architecture-mediastation.md`, `.memlog.md` — AD-8 „zbudowane [ticket 8.10]”, wpis `event`.
- `deferred-work.md` — DW-6 nota zakresu zamkniętego i otwartego (status `open`), DW-223 `Update` i `status: done`.

**Przegląd (thorough, 4 soczewki):** 15 wierszy: 2 patche zastosowane (komentarze po angielsku, dwa testy gałęzi `TryArmLong`/cudzego `Pending`, nazwy testów pada), 0 odroczonych, reszta odrzucona z powodami w logu (m.in. `AppType` i obieg A→B→A poza zakresem `mode` z AD-8, pad bez zgubionego key-up, `NextDeadline` do następnego zdarzenia).

**Zalecany przegląd następczy:** `false` (jeden patch `medium`, żaden `high`).

**Weryfikacja:** `Get-Process notepad` → 0 przed testami; `dotnet test tests/MediaStation.Core.Tests` 3468 zielonych przed patchami; po patchach `dotnet test` całe rozwiązanie 3511 zielonych, 0 niepowodzeń. Bez kontroli na żywo (brak zmian poza `InputPolicy`, `GamepadPolicy`, `InputHolds`; `verify` wymaga tylko `dotnet test`); utracony key-up symulowany tylko w testach.

**Ryzyka rezydualne:** reset stanu przy ponownej rejestracji hooka i watchdog zostają otwarte (DW-6); zmiana samego `AppType` w obrębie `mode` nie kończy siatki; trzymany klawisz z autorepeatem systemu daje nowe naciśnięcie co 60 s (granica jak dla Home); cztery istniejące testy zmieniły asercje, bo ticket i AD-8 odwracają ich założenia, mimo „bez zmian” w `verify`.
