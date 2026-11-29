# Przegląd zgodności z rzeczywistością: wpis 14.1 (AD-8, AD-15, AD-17)

Data: 2026-11-29. Recenzent: niezależny (soczewka „reality check”). Zakres: `arch-14.1.diff` do `architecture-mediastation.md` (DW-333, DW-31, DW-356, DW-357, DW-328, DW-376). Sprawdzone w kodzie: `SuperviseMode.cs`, `SupervisorHandoffPlatform.cs`, `CompositionRoot.cs`, `InputHub.cs`, `tools/install.ps1`, wpisy DW w `deferred-work.md`, plany S10. Bez uruchamiania czegokolwiek. Około 8 zapytań do sieci.

Skala: **potwierdzone** (źródło mówi to wprost), **częściowo** (źródło mówi mniej niż AD), **niepotwierdzone** (brak źródła, wnioskowanie), **sprzeczne** (źródło lub kod mówi inaczej).

## Werdykt

Rdzeń zmian trzyma się dokumentacji i kodu: hook usuwany po cichu, `DisableProcessWindowsGhosting`, event w `Local\`, blokada `SendInput` przez UIPI, kolejność „event przed pierwszym dzieckiem”. Dwa twierdzenia nie mają jednak źródła i mogą okazać się nieprawdziwe na tym Windowsie: (1) że instancja zadania Task Scheduler zabija nowego supervisora, a flaga `CREATE_BREAKAWAY_FROM_JOB` go uratuje, (2) że po wyłączeniu ducha zawieszony shell zostaje na wierzchu i hook dostaje klawisze. Oba mają w AD zbyt pewne sformułowania. Poprawki to zmiana tekstu i kryteria pomiaru, nie zmiana decyzji.

## A. Potwierdzone przez autora (nie sprawdzałem ponownie)

| Twierdzenie | Źródło |
| --- | --- |
| `LowLevelKeyboardProc`: od Windows 7 hook po przekroczeniu limitu jest cicho usuwany, aplikacja tego nie wykryje; `LowLevelHooksTimeout` max 1000 ms od 1709 | https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc |
| `DisableProcessWindowsGhosting`: bez parametrów, wyłącza ducha dla wołającego procesu GUI do końca jego życia (potwierdziłem też w wyszukiwaniu: „disabled for the duration of the process”) | https://learn.microsoft.com/en-us/windows/desktop/api/winuser/nf-winuser-disableprocesswindowsghosting |
| `CREATE_BREAKAWAY_FROM_JOB`: poza jobem bez skutku; w jobie wymaga `JOB_OBJECT_LIMIT_BREAKAWAY_OK`, inaczej `ERROR_ACCESS_DENIED` | https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags |

## B. Twierdzenia sprawdzone przeze mnie

### B1. Named event w przestrzeni `Local\` otwiera inny proces tej samej sesji: **potwierdzone**

- Dokumentacja: „client processes can use the `Local\` prefix to explicitly create an object in their session namespace”; domyślnie procesy sesji klienta używają przestrzeni sesji. https://learn.microsoft.com/en-us/windows/win32/termserv/kernel-object-namespaces
- Stary i nowy supervisor działają w tej samej sesji interaktywnej (zadanie `LogonType Interactive`, `tools/install.ps1:158`; nowy startuje ze starego).
- Kod: `ReadinessSignal.OpenNamedEvent` już dziś otwiera ten event przez `EventWaitHandle.TryOpenExisting` z innego procesu (dziecko); to działa od 11.11, epika przyjęta 2026-11-29. To mocniejszy dowód niż dokumentacja.
- Uwaga drobna: nazwa jest rozróżniana wielkością liter („These keywords are case sensitive”). `SupervisedChild.ReadyEventName` pisze `Local\MediaStation.Ready.<pid>`, więc zgodne.

### B2. „Event istnieje” znaczy „nowy przeszedł `install.json` i log i wszedł w pętlę nadzoru”: **potwierdzone w kodzie**

- `CompositionRoot.Start` (linie 93-99): `InstallInvalid` (10) kończy proces przed utworzeniem logu, więc „kod 10 sprzed pierwszego wpisu logu” jest prawdziwe.
- `CompositionRoot.cs:131-135` woła `SuperviseMode.Start` po wpisie `start` i po `StartDecision.Decide`.
- `SuperviseMode.cs:33`: `new NamedReadinessEvent(supervisorPid)` jest tworzony w `Task.Run`, przed `SupervisorRun.RunAsync`, czyli przed pierwszym startem dziecka. `Reset()` przed każdym startem nie niszczy obiektu.
- Dokładność: event powstaje tuż przed pętlą, a nie w niej. To dowód „doszedł do `Start`”, nie „pętla działa”. Dla celu (odróżnić martwy start od żywego) wystarcza; tekst „wszedł w pętlę nadzoru” jest lekkim skrótem.
- Wyścig: nowy może utworzyć event i zginąć tuż po tym, zanim stary go otworzy. Wtedy event znika razem z procesem, stary widzi koniec procesu bez dowodu i cofa zadanie: poprawnie. Odwrotnie (stary zdążył otworzyć, nowy ginie ułamek sekundy później) daje „sukces”, po którym łapie go zwykły nadzór 11.12 (okres próbny). Tekst AD nie opisuje tej kolejności testowania (najpierw event, potem proces). Warto dopisać jedno zdanie.
- Luka: wersja przed 11.11 nie tworzy eventu. AD pisze „(wersje od 11.11)”, ale rollback wskazuje „poprzednią” wersję. Gdyby poprzednia była sprzed 11.11, `Switch` w rollbacku zawsze da `newSupervisorTimeout`. Handoff istnieje dopiero od 11.11, więc to w praktyce niemożliwe; jedno zdanie „cel handoffu i rollbacku ma zawsze event” zamknie lukę.

### B3. `SendInput` jako test żywotności: ocena „zeruje licznik bezczynności” jest **częściowo potwierdzona**; „UIPI blokuje” jest **potwierdzone**

- UIPI: „This function is subject to UIPI. Applications are permitted to inject input only into applications that are at an equal or lesser integrity level.” oraz „This function fails when it is blocked by UIPI. Note that neither GetLastError nor the return value will indicate the failure was caused by UIPI blocking.” Czyli fałszywy alarm ze zablokowanego wstrzyknięcia jest realny i nie do odróżnienia po kodzie zwrotnym. https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput
- Licznik bezczynności: dokumentacja `SystemParametersInfo` zna parametr `SPI_SETBLOCKSENDINPUTRESETS`: „Determines whether an application can reset the screensaver's timer by calling the SendInput function”; wartość domyślna nie jest podana, a mowa o wygaszaczu, nie o wyłączaniu ekranu i usypianiu. https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow Wpis Raymonda Chena z 2011 mówi, że okno-menedżer odróżnia wejście sprzętowe od `SendInput`. https://devblogs.microsoft.com/oldnewthing/20110728-00/?p=10033
- Wniosek: zdanie „wstrzyknięcie zeruje licznik bezczynności systemu, więc ekran i PC nie zasypiają” jest prawdopodobne, ale nie ogólne. Zależy od `SPI_SETBLOCKSENDINPUTRESETS` i dotyczy bezpośrednio wygaszacza. Nie ma źródła dla wyłączania ekranu ani uśpienia. To nie zmienia decyzji (są dwa inne, mocniejsze powody odrzucenia: hook przepuszcza własne wstrzyknięcia, UIPI). Poprawka tekstu: „może zerować licznik bezczynności (zależnie od `SPI_SETBLOCKSENDINPUTRESETS`)”.
- Kod: `InputHub.cs:414-417` czyta `LLKHF_INJECTED` i `dwExtraInfo`; `KeyInjector` znakuje własne zdarzenia `InjectionMarker.MediaStation`. „Hook przepuszcza własne wstrzyknięcia” zgodne z kodem.

### B4. Czy hook LL procesu o średniej integralności traci klawisze, gdy na wierzchu jest okno o wyższej integralności (UIPI): **niepotwierdzone w dokumentacji, potwierdzone obserwacją na UM760 tylko częściowo**

- Wyszukiwanie nie dało źródła Microsoftu mówiącego, że `WH_KEYBOARD_LL` średniej integralności nie dostaje zdarzeń okna o wyższej integralności. Dokumentacja UIPI mówi o wysyłaniu i księgowaniu komunikatów oraz o `SendInput`; o dostarczaniu zdarzeń do hooka LL nie mówi. Jedyny trop to wpis zespołu SDK, że aplikacja z `UIAccess` „can read input for all integrity levels using low-level hooks”, co pośrednio sugeruje, że bez `UIAccess` się nie da: https://learn.microsoft.com/cs-cz/archive/blogs/winsdk/setwindowhookex-api-with-wh_journalrecord-this-api-fails-with-access-denied-error-5
- AD nie twierdzi mechanizmu UIPI dla hooka (pisze „duch należy do procesu systemowego”), tylko obserwację. Obserwacja jest w repozytorium: `bug-check-home-s10-...-plan.md` linia 24-26, 57: z duchem na wierzchu nie było `keyEnter`; bez ducha było.
- **Słabość dowodu (sprzeczność z tonem AD):** ten sam plan (linia 26, 107) mówi, że sonda użyła wstrzykniętego Entera, który „mogła zablokować UIPI”, i że diagnoza opiera się na logach fizycznego pilota z przebiegów 1 i 2 oraz na wstrzykniętym wejściu. Plan sam nazywa to „residual risk”, a DW z planu wpisuje „medium unverified: duch nad shellem i hook LL”. AD pisze „Dowód”, bez tego zastrzeżenia. Sam fakt, że pilot nie dał `keyEnter`, wystarcza do decyzji; nazwa „dowód” przy sondzie wstrzykniętej jest za mocna.
- Poprawka: w AD zamienić „Dowód (plan S10 …)” na „Obserwacja (plan S10, UM760, 2026-10-25): dwa przebiegi z fizycznym pilotem; sonda wstrzyknięta jest niemiarodajna (UIPI)” i dopisać, że mechanizm (UIPI hooka LL) jest niepotwierdzony.

### B5. `DisableProcessWindowsGhosting` zostawia zawieszony shell na wierzchu i hook dostaje klawisze: **niepotwierdzone**

- Dokumentacja potwierdza wyłączenie ducha dla procesu, nie opisuje, co zostaje na ekranie ani czy działa tak samo w Windows 11. Wyszukiwanie nie znalazło żadnego źródła o zachowaniu na Windows 10/11 ani o klasie okna `Ghost` należącej do `dwm`. Strona dokumentacji podaje minimum Windows XP, bez wpisu dla Windows 11. https://learn.microsoft.com/en-us/windows/desktop/api/winuser/nf-winuser-disableprocesswindowsghosting
- Ta maszyna to Windows 11 build 26300 (nowszy niż 24H2), więc to nie jest wersja, na której działały wszystkie dotychczasowe obserwacje bez sprawdzenia.
- Klasa `Ghost` procesu `dwm`: potwierdzona tylko przez repozytorium (`check-home-s10.ps1`, plany S10), nie przez sieć.
- Dowód skuteczności poprawki jest pośredni: „zawieszony shell bez ducha dał `keyEnter`” (plan S10, `-Targets shell-hung` bez `desktop`). To pokazuje, że bez ducha hook działa, ale w tym przebiegu duch nie powstał z innej przyczyny (kolejność celów), a nie dlatego, że go wyłączono funkcją. Nikt nie sprawdził, czy po `DisableProcessWindowsGhosting` ścieżka „desktop, potem zawieszony shell” zostawia okno shella na wierzchu. Przy wyłączonych żywych kontrolach (decyzja 2026-11-29) 14.10 będzie sprawdzone tylko testem z fałszywym portem.
- Ryzyko: poprawka może być nieskuteczna na tym Windowsie, a regres byłby widoczny dopiero na UM760 podczas odbioru. Skutek uboczny jest łagodny (brak ducha oznacza, że użytkownik nie przesunie ani nie zamknie zawieszonego okna).
- Poprawka: w AD dopisać, że skuteczność na Windows 11 jest do potwierdzenia przy odbiorze epiki (jeden przebieg: shell zawieszony, `desktop`, Home), a w 14.10 dodać kryterium z nazwanym przebiegiem odbiorczym zamiast „ścieżka usuwa obie przyczyny”.

### B6. Zadanie Task Scheduler 2.0 działa w jobie, instancja kończy się z końcem starego supervisora i zabija nowego, a `CREATE_BREAKAWAY_FROM_JOB` to naprawia: **niepotwierdzone, częściowo sprzeczne**

To najważniejsze miejsce przeglądu.

- Brak dokumentacji Microsoftu o jobie zadania, o tym, czy job ma `BREAKAWAY_OK` i czy zabija procesy po końcu instancji. Dwa wyszukiwania nic takiego nie znalazły; wątki o tym, że `Stop-ScheduledTask` zostawia procesy potomne, są anegdotyczne i sprzeczne ze sobą.
- Jedyny trop o jobie zadania to dyskusja Mozilli (analiza społeczności, Pete Moore, komentarz 9; wynik testów w Process Explorer nie jest podany): Task Scheduler „appears to set” `JOB_OBJECT_LIMIT_BREAKAWAY_OK` w jobie zadania na Windows 7, a na Windows 10 „seems not to set” go, „presumably because nested jobs are supported”; bez tej flagi `CREATE_BREAKAWAY_FROM_JOB` kończy się „Access is denied”. https://bugzilla.mozilla.org/show_bug.cgi?id=1330718
  - Jeśli tak jest na Windows 10/11, główna ścieżka z DW-356 (start z flagą) kończy się `ERROR_ACCESS_DENIED`, a faktycznie działa tylko zapasowa: „jeden zwykły start bez flagi (dzisiejsza droga)”. Wtedy zmiana DW-356 jest martwym kodem na docelowym systemie, a ochronę daje wyłącznie obserwacja DW-357.
- DW-356 sam nazywa problem „niesprawdzone” (severity medium, „bieg H mierzy”). AD odrzuca porzucenie handoffu przy odmowie, powołując się na zbiorczy odbiór 2026-11-29, który „nie zgłosił śmierci nowego supervisora po zwykłym starcie”. To jest jedyny dowód z tego systemu i wskazuje, że problem nie wystąpił. Zdanie „koniec starego supervisora i instancji ich nie kończy” opisuje więc skutek hipotezy, a nie stan zmierzony.
- Skutek uboczny, którego AD nie opisuje: gdy breakaway się uda, nowy supervisor, jego dzieci (Edge, Moonlight) są poza jobem zadania. Ręczne „End” zadania, wyrejestrowanie zadania i każda procedura polegająca na końcu instancji przestają zatrzymywać drzewo. W repozytorium nie ma dziś `Stop-ScheduledTask` ani `Unregister-ScheduledTask` w skryptach instalacji (sprawdziłem `tools/*.ps1`), ale operator użyje „End” w Harmonogramie.
- Dodatkowe ryzyko wykonania: .NET nie ma flagi breakaway w `ProcessStartInfo`, więc „czysta funkcja daje dane startu” oznacza własne wywołanie `CreateProcessW` (blok środowiska Unicode, cytowanie wiersza poleceń, `bInheritHandles=false`, uchwyt procesu). To nowe miejsce na błędy; AD wymaga testu czystej funkcji, ale nie testu zgodności cytowania z `ProcessStartInfo.ArgumentList` na znakach specjalnych i spacjach (np. ścieżka z `Użytkownik`).
- `ERROR_ACCESS_DENIED` może też znaczyć inną odmowę (blokada pliku, ACL), nie tylko brak breakaway. Zapasowy start bez flagi wtedy też padnie i da `startFailed`, więc skutek jest bezpieczny, ale wpis `superviseBreakawayRefused` może zmylić diagnozę. Wpis powinien nosić kod błędu Win32.
- Poprawki:
  1. W AD zmienić „Nowy supervisor i jego dzieci nie należą wtedy do joba instancji zadania, więc koniec starego supervisora i instancji ich nie kończy” na wersję warunkową i oznaczyć mechanizm jako niepotwierdzony („hipoteza z DW-356; Microsoft nie dokumentuje joba zadania”).
  2. W kryteriach 14.2 dodać pomiar zamiast założenia: samotest (bez uruchamiania aplikacji) albo odbiór sprawdzający `IsProcessInJob` i `QueryInformationJobObject` dla nowego supervisora, żeby zapisać, czy na UM760 flaga działa czy daje `ACCESS_DENIED`.
  3. Dopisać skutek uboczny (drzewo poza jobem zadania) do „Ryzyko przyjęte” albo „Odrzucone”.
  4. Do `superviseBreakawayRefused` dodać `win32Error`.

### B7. Kolejność w `ReinstallHooks` (nowy hook przed zdjęciem starego, jeden handler): **potwierdzone w kodzie**

- `InputHub.cs:262-301`: `SetWindowsHookEx` nowego, potem `UnhookWindowsHookEx` starego, w jednym handlerze `WM_TIMER`. Zgodne z AD i z „nowy hook, który zawiedzie, zostawia stary”.
- Odświeżenie co 10 s dopiero się zbuduje (14.6), więc ta część AD (próg `HookRefreshMs`, brak wpisu przy sukcesie) jest decyzją bez kodu do sprawdzenia. Nic w niej nie opiera się na twierdzeniu zewnętrznym poza A (dokumentacja `LowLevelKeyboardProc`).
- Niepotwierdzone, ale nieszkodliwe: czy usunięcie hooka przez system następuje po pierwszym przekroczeniu, czy po serii. Dokumentacja mówi „silently removed” bez liczby; odświeżenie bez warunku pokrywa oba przypadki.

### B8. Wpisy DW-328 (plik próby) i DW-376 (`ConfigBlocked`): **bez twierdzeń zewnętrznych do sprawdzenia**

- Zapis atomowy pliku, nazwy eventów, kody wyjścia: decyzje wewnętrzne. `ConfigBlocked` korzysta z tego samego mechanizmu `Local\` co B1.
- „Restart Windows i wylogowanie nie kończą okresu próbnego”: zależy od tego, że zadanie na logowaniu uruchamia exe nowej wersji bez flag, co potwierdza kod instalacji (`tools/install.ps1`, akcja `--supervise` bez flag) i `check-install.ps1:210`. Zgodne.
- Wniosek o „wylogowaniu”: przy wylogowaniu system kończy procesy sesji, a `Local\` event znika; plik próby jest jedynym nośnikiem stanu. To spójne.

## C. Lista do poprawy (kolejność ważności)

1. B6: złagodzić i oznaczyć jako niepotwierdzone twierdzenie o jobie Task Scheduler; dodać pomiar w 14.2; opisać skutek uboczny (poza jobem zadania). Ryzyko: poprawka DW-356 martwa na Windows 10/11 (Mozilla bug 1330718).
2. B5: dopisać, że skuteczność `DisableProcessWindowsGhosting` na Windows 11 (build 26300) nie jest sprawdzona; wskazać przebieg odbiorczy.
3. B4: „Dowód” zamienić na „Obserwację” i zaznaczyć, że sonda wstrzyknięta jest niemiarodajna (UIPI), a mechanizm hooka LL a UIPI niepotwierdzony w dokumentacji.
4. B3: „zeruje licznik” zamienić na „może zerować (zależnie od `SPI_SETBLOCKSENDINPUTRESETS`)”.
5. B2: jedno zdanie o kolejności sprawdzania (event, potem proces) i o tym, że cel handoffu i rollbacku zawsze ma event.

## D. Źródła

- https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc
- https://learn.microsoft.com/en-us/windows/desktop/api/winuser/nf-winuser-disableprocesswindowsghosting
- https://learn.microsoft.com/en-us/windows/win32/procthread/process-creation-flags
- https://learn.microsoft.com/en-us/windows/win32/termserv/kernel-object-namespaces
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow
- https://devblogs.microsoft.com/oldnewthing/20110728-00/?p=10033
- https://bugzilla.mozilla.org/show_bug.cgi?id=1330718
- https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects (nested jobs: potomek nie robi breakaway, gdy bezpośredni job go nie zezwala)
- https://learn.microsoft.com/cs-cz/archive/blogs/winsdk/setwindowhookex-api-with-wh_journalrecord-this-api-fails-with-access-denied-error-5
