---
title: 'Start wielogodzinnego pomiaru pauzy Netflixa'
type: 'feature'
ticket: '1'
created: '2026-10-30'
status: done
baseline_revision: '075b8939fdccfe46177eccafc55e8fd3991c390e'
route: 'full'
route_source: 'auto'
risk: 'high'
review: 'thorough'
review_source: 'pinned'
lenses_ran: ['blind-hunter','edge-case-hunter','verification-gap','intent-alignment']
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: ['oversized']
deferred:
  - summary: >-
      The AGENTS.md foreground.lock rule is one-way, has no wait limit, and ignores pid reuse.
    evidence: |-
      Only the runner writes the lock and it is free during a hold. Get-ForegroundLockState also treats a pid
      started after startedAt as dead, while the rule names only a dead pid, so a simple reader could wait on a
      stale lock. The epic's rule that limit during the measurement means not applicable is not in the line.
    location: >-
      AGENTS.md:16
    severity: low
  - summary: >-
      The AGENTS.md line says the measurement occupies a screen for as long as the task exists.
    evidence: |-
      Invoke-Install registers a one-shot task and nothing unregisters it before entry 24, so the sentence stays
      true on paper after the end row. The lock is gone by then, so no check blocks; only the sentence misleads.
    location: >-
      AGENTS.md:16
    severity: low
---

<intent-contract>

## Intent

**Problem:** Spec ma otwarte pytanie o pauzę trwającą kilka godzin bez uśpienia PC (S8 zmierzył 30 min), a sesja pętli ma limit 90 min. Wynik musi powstawać w tle, poza worktree, i przeżyć koniec sesji; odczytuje go wpis 24.

**Approach:** Narzędzie `tools/pause-measure.ps1` instaluje swoją kopię poza repo i jednorazowe zadanie harmonogramu, które mierzy po kolei dwa warianty pauzy i chowania okna na własnej kopii profilu. Story kończy się krótkim przebiegiem dowodowym i czekającym zadaniem pełnego pomiaru.

## Boundaries & Constraints

**Always:** Wszystko, co przebieg wytwarza, leży w `%LOCALAPPDATA%\MediaStation\pause-measure\`. Warianty idą po kolei (plan Netflixa ma 2 ekrany), każdy trzyma pauzę co najmniej 3–4 h. Jeden wariant to ścieżka produktu: flagi `BrowserLaunch.BuildArguments` z `--kiosk`, `video.pause()`, `SW_SHOWMINNOACTIVE`. Runner trzyma `foreground.lock` tylko, gdy potrzebuje pierwszego planu, i przed zamknięciem wariantu przechodzi na `/browse`. Wiersze wyników nie niosą tekstu strony, adresu e-mail ani nazwy profilu. Blokada uśpienia trwa przez cały przebieg.

**Never:** Zmiany w `src/` ani w BrowserHost. `SW_HIDE` (D7361-1254) ani `Runtime.enable`. Praca na `profiles\netflix` zamiast kopii. Dwa warianty naraz. Snapshoty DOM w repo: publiczne fixture'y robi wpis 24. Oznaczenie ticketu jako `done`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Zdrowy wariant | Sesja Netflixa, wolny ekran | Wiersz `result`: wariant, czas, `videoPaused`, `currentTimeBefore`, `currentTimeAfter`, `screen`, `error=null`, `resumed=true` | Brak |
| Plik blokady | Otwarcie i powrót wariantu | Plik istnieje przy otwarciu i powrocie, nie istnieje w trzymaniu ani po wariancie | Martwy `pid` jest zastępowany, cudzy żywy nigdy nie jest usuwany |
| Blokada żywego procesu | Cudzy `pid` żyje | Kod wyjścia 4, bez kopii profilu | Wiersze `result` i `end` |
| Błąd po wznowieniu | D7361 po powrocie lub po `play` | `error` z kodem, `resumed=false`, snapshot lokalny | Następny wariant idzie dalej |
| Limit ekranów | `limit` trzy razy | Trzy zdarzenia `limit`, `error=limit` | Nie blokuje pętli; ponowienia co 10 min |
| Brak sesji | Logowanie | `error=no-session`, kod 3, koniec przebiegu | Wiersz `result` |
| Profil zajęty | Przeglądarka na `profiles\netflix` po czasie oczekiwania | Kod 5, bez kopii | Wiersz `end` |
| Port CDP zajęty | Port 9340 po sprzątnięciu kopii | Kod 6, bez kopii | Wiersz `end` |
| Drugi przebieg | Muteks zajęty | Zdarzenie `already-running`, kod 4 | Bez wiersza `result` i `end` |
| Reinstalacja w czasie pomiaru | Zadanie działa albo trwa przebieg | `-Action Install` odmawia kodem 7, kopia runnera bez zmian | Komunikat w konsoli |
| Uśpienie PC | Przerwa w trzymaniu > 120 s | Zdarzenie `suspected-sleep`, `suspectedSleepSeconds` w wyniku | Pomiar idzie dalej |

</intent-contract>

## Code Map

- `%LOCALAPPDATA%\MediaStation\pause-measure\runner\pause-measure.ps1` -- kopia runnera po dwóch przejściach review wycofanej próby, 1916 linii, SHA256 `4FCF98F095AF56B662A32C0682C3206BB299CFFF2ADDAA016B63CA92D48A38CA`. To jedyne źródło: `refs/attempt-preserve-dirty/...-1` nie ma tego pliku, tylko linię `AGENTS.md`.
- `src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs:176` -- `BuildArguments`, wzór flag wariantu `product`. Tylko do odczytu.
- `tests/MediaStation.Core.Tests/BrowserHostTests.cs:3502` -- strażnik literału CDP skanuje tylko `src/*.cs`, więc `tools/` go nie dotyka.
- `AGENTS.md`, sekcja „Acceptance and verification” -- miejsce reguły dla żywych kontroli kolejnych wpisów.

## Tasks & Acceptance

**Execution:**
- [x] `tools/pause-measure.ps1` -- skopiować bajt w bajt z kopii runnera z Code Map i sprawdzić SHA256 -- zachowuje narzędzie po przeglądzie; bez przepisywania, zmiany tylko po znalezisku review.
- [x] `AGENTS.md` -- dodać w „Acceptance and verification”, po linii o `fp-acceptance`, tę linię -- kolejne wpisy biegną bez nadzoru i muszą znać blokadę: ``- While the scheduled task `MediaStation-PauseMeasure` exists (`tools/pause-measure.ps1`, the multi-hour Netflix pause measurement), a live browser check waits until `%LOCALAPPDATA%\MediaStation\pause-measure\foreground.lock` is gone or names a dead `pid`: the runner holds that file while it needs the foreground. The measurement also occupies one of the 2 screens of the Netflix plan.``
- [x] Commit -- zatwierdzić oba pliki od razu po skopiowaniu, nigdy `git add -N` -- wycofana próba straciła plik, bo migawka worktree pomija pliki tylko z intent-to-add.

**Acceptance Criteria:**
- Given `MediaStation-PauseMeasure-Proof` nie działa, when krótki przebieg z tego pliku uruchamia się przez harmonogram, then `results-proof-dev4.jsonl` poza worktree ma dla obu wariantów wiersz `result` z wariantem, czasem, `videoPaused`, `currentTimeBefore`, `currentTimeAfter`, `screen`, `error=null`, `resumed=true`, a `scriptSha256` równa się SHA256 pliku z repo.
- Given ten sam przebieg, when `foreground.lock` jest obserwowany co sekundę, then plik pojawia się przy otwarciu i powrocie każdego wariantu, znika w trzymaniu, a po końcu go nie ma i nie ma też `profile\`.
- Given koniec sesji i usunięty worktree, when uruchamia się zadanie, then akcja wskazuje kopię w `runner\`, a nie plik z repo.
- Given koniec tej story, when `Get-ScheduledTask` czyta harmonogram, then jest `MediaStation-PauseMeasure` w stanie `Ready` z przyszłym startem po końcu sesji i tym samym SHA kopii, a nie ma już zadania `-Proof`.

## Implementation Notes

Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

Dowód z poprzedniej próby, do kontekstu, nie jako bramka: `results-proof-71.jsonl` wystartował o 21:17:49 i przeżył koniec sesji dev-2 oraz odtworzenie worktree o 21:23, a kopia profilu odtworzyła odcinek. To odpowiada na pytanie otwarte epiki: pełny pomiar nie musi przechodzić do odbioru.

Dowód tego przebiegu (ran on UM760, `MEDIASTATION`, `F7BSI`, `EliteMini Series`, 2026-10-30, commit `a658085`):

- SHA256 `tools/pause-measure.ps1`, kopii `runner\` i `scriptSha256` w `results-proof-dev4.jsonl`: `4FCF98F095AF56B662A32C0682C3206BB299CFFF2ADDAA016B63CA92D48A38CA`. Bez patchy.
- `-SelfTest`: exit 0, `VERDICT PASS`, 0 wierszy `FAIL`.
- Przebieg dowodowy przez harmonogram, 21:28:41-21:37:04: `end` z `exitCode=0`, `profileCopyRemoved=true`, wynik zadania 0, `suspectedSleepSeconds=0`.
  - `product`: `videoPaused=true`, `currentTimeBefore=currentTimeAfter=526.316233`, `screen=watch`, `error=null`, `resumed=true`, 2 min trzymania, `visibility=hidden`.
  - `s8a`: `videoPaused=true`, `currentTimeBefore=currentTimeAfter=630.737305`, `screen=watch`, `error=null`, `resumed=true`, 2 min trzymania, `visibility=hidden`.
- `foreground.lock` co sekundę (529 odczytów): `product/open` 21:28:43-21:29:04, brak w trzymaniu, `product/restore` od 21:31:01, `s8a/open` 21:32:54-21:33:14, brak w trzymaniu, `s8a/restore` 21:35:11-21:37:03, potem brak. `profile\` znika o 21:37:05. Między wariantami zwolnienie i ponowne wzięcie dzieli 15 ms, więc obserwacja co sekundę nie widzi przerwy; widać ją w zdarzeniach `lock-released` i `lock-acquired`.
- Warianty nie nakładają się: przeglądarka `product` kończy się przed `lock-released` (`WaitForExit` w `Stop-VariantBrowser`), `s8a` startuje po nim.
- Prywatność: wiersze nie mają adresów e-mail (0 trafień wzorca), jedyna wartość `path` to `/watch/81771640`. Bez nowych snapshotów.
- Akcja zadania wskazuje `...\pause-measure\runner\pause-measure.ps1`, nie plik z repo. `-Proof` wyrejestrowane, `results-proof*.jsonl` zostają.
- `git diff 075b893 HEAD`: tylko `AGENTS.md` i `tools/pause-measure.ps1`, bez `src/`.

Otwarte po tej sesji:

- Ostatni krok (`-Action Install -RunLabel full -StartDelayMinutes 90`) jest poza subagentem i nie został wykonany. Kryterium czwarte jest więc spełnione tylko przez zadanie z wycofanej próby: `MediaStation-PauseMeasure`, `Ready`, start 22:45:32, ten sam SHA.
- To stare zadanie wystartuje o 22:45:32, także w trakcie review. Od tej chwili `-Action Install` odmawia kodem 7, więc patch z review nie trafi do kopii.
- `browse-before-close` w `product` czyta ekran `profiles`, a nie `browse`, tak samo jak w `results-proof-71.jsonl`. Nawigacja na `/browse` jest wykonana i strona opuszcza `/watch`; Netflix pokazuje tu bramkę profili. Bez patcha, do oceny w review.

Po review (ran on UM760, commit `5fa25a9`) powyższe punkty „Otwarte” są zamknięte: pięć patchy zmieniło SHA na `8BD76D5B19CC1F5FA9A67426290755FF55ECF1921EA8848D1AADC90014A26F2E`, a dowód powtórzono pod etykietą `proof-dev4b`, bo `results-proof-dev4.jsonl` opisuje plik sprzed patchy. Stare zadanie z 22:45:32 zostało zastąpione. `browse-before-close` czytające `profiles` odrzucone w triage.

## Plan Change Log

## Review Triage Log

### 2026-10-30 — Review pass
- verdicts: 56 findings — high 0, medium 1, low 48, false 6, maybe-false 1
- findings:
  - `[low]` `[reject]` Blind: druga `/browse` w ścieżce zapasowej nie obsługuje `login`, `limit` ani bramki profili — prawdziwe, ale wymaga awarii odcinka S8 i utraty sesji naraz, przed jakimkolwiek trzymaniem; następny wariant i tak kończy się `no-session`.
  - `[medium]` `[patch]` Blind: `resumed` nie sprawdza, że odtwarzanie jeszcze idzie przy późnej próbce — zatrzymany player dawał `resumed=true`; dodany warunek `late.currentTime > played.currentTime` i przypadek self-testu, który bez warunku pada.
  - `[low]` `[reject]` Blind: `resumed` nie sprawdza utrzymania pauzy w trzymaniu — wiersz niesie `videoPaused`, `currentTimeBefore` i `currentTimeAfter`, więc wpis 24 to odczyta.
  - `[low]` `[reject]` Blind: `firstHoldError` pomija upadek bez ekranu błędu — próbki co 15 min niosą `screen`, `videoPaused` i `readyState`, więc czas awarii da się odczytać; więcej kodów to nowe gałęzie.
  - `[low]` `[reject]` Blind: nieudane wznowienie nie zbiera danych o odzyskaniu — S8 zmierzył już odzyskanie przez `/watch`, a nowy etap to więcej kodu bez wymogu ticketu.
  - `[low]` `[reject]` Blind: brak sprawdzenia minimalizacji i powrotu okna — próbki `minimized` i `after-restore` niosą `visibility`, a zdarzenie `restored` niesie `foreground`; dowody pokazują `hidden` i `visible`.
  - `[low]` `[reject]` Blind: chwilowo zajęty port może stracić drugi wariant — trzy przejścia między wariantami na żywo miały wolny port, a `WaitForExit` czeka na korzeń; stan niewykazany, a porażka jest głośna (wiersze `result` i `end`).
  - `[low]` `[patch]` Blind: nagłówek obiecuje wiersz `result` dla każdego wariantu, a zatrzymany przebieg go nie pisze — nagłówek przeformułowany na warianty, które wystartowały. Reszta znaleziska (druga stopka przy trwałym błędzie zapisu, brak `runId`) odrzucona: wymaga trwałej awarii zapisu, a przebiegi rozdziela wiersz `start`.
  - `[low]` `[reject]` Blind: brak akcji zatrzymania i sprzątania — zabity runner zostawia `profile\` w tym samym zaufaniu co źródło, a następny przebieg sprząta; zapisane w ryzykach.
  - `[low]` `[defer]` Blind: reguła blokady jest jednostronna i bez czasu oczekiwania — poprawka dotyczy `AGENTS.md`.
  - `[low]` `[defer]` Blind: reguła `AGENTS.md` nie ma jasnego końca — poprawka dotyczy `AGENTS.md`; warunek „while the task exists” sam ją wygasza po wpisie 24.
  - `[low]` `[reject]` Blind: snapshoty mogą nieść dane strony — leżą lokalnie obok kopii ciasteczek, a nagłówek mówi „local only”; czyszczenie należy do fixture'ów wpisu 24 (ograniczenie epiki).
  - `[low]` `[reject]` Blind: `-Action Install` bez sprawdzeń wstępnych — ta maszyna przeszła trzy przebiegi przez harmonogram, a porażka startu zostawia wiersz `end`.
  - `[low]` `[reject]` Blind: self-test nie obejmuje najbardziej ryzykownych gałęzi — te ścieżki przeszły na żywo; narzędzie jest jednorazowe, a kolejne testy to dodatkowy kod.
  - `[low]` `[patch]` Blind: kod tylko dla testów i przypisanie do siebie — usunięte `$variantList = $VariantList`. `Test-PathUnder` i `Find-CheckoutRoot` zostają, bo sprawdzają ścieżki zadania w self-teście.
  - `[low]` `[reject]` Edge: `:986` kod z catch nadpisuje zmierzony D7361 — wymaga błędu i padu przeglądarki w dwie minuty, a próbka zachowuje kod; poprawka dokłada gałąź.
  - `[low]` `[reject]` Edge: `:1112` wyjątek poza wariantem daje `end` z `exitCode=0` — wymaga trwałej awarii zapisu, przy której `end` też nie powstanie.
  - `[low]` `[patch]` Edge: `:333` czytelnik trzymający plik dłużej niż 0,8 s kończy wariant — limit prób zmieniony z 5 na 50, czyli ok. 10 s.
  - `[low]` `[reject]` Edge: `:652` port po zabiciu przeglądarki — ten sam stan co znalezisko Blind o porcie, niewykazany na żywo.
  - `[low]` `[reject]` Edge: `:603` `s8a` bez ponowień CDP — trzy przebiegi przeszły, a próbka `end-of-hold` powstaje przed wywołaniem; ponowienia to nowy kod dla stanu niewykazanego.
  - `[low]` `[reject]` Edge: `:881` brak sprawdzenia minimalizacji — jak znalezisko Blind, `visibility` jest w próbce.
  - `[low]` `[reject]` Edge: `:824` `login` i `limit` na drugiej `/browse` — jak znalezisko Blind o ścieżce zapasowej.
  - `[low]` `[reject]` Edge: `:797` bramka po kliknięciu, np. PIN — konto z pomiaru przechodzi; bez PIN-u kończy się głośnym `no-playback`.
  - `[low]` `[patch]` Edge: `:572` nieudany snapshot nie jest ponawiany — `$Seen[$key]` przeniesione za `WriteAllText`.
  - `[false]` `[reject]` Edge: `:297` limit zadania 14 h może zabić runner — zainstalowany przebieg ma najgorszy przypadek ok. 12 h: 2 × (240 min + oczekiwania 20 + 20 + limit 20 + ok. 7) + 120 + 20 min.
  - `[low]` `[reject]` Edge: `:355` chroniony proces z ponownie użytym `pid` wygląda na żywy — wymaga zabicia w krótkim oknie blokady i ponownego użycia `pid` przez proces chroniony; poprawka to nowa gałąź.
  - `[low]` `[reject]` Edge: `:764` powtarzany syntetyczny Alt, gdy strona jest ukryta — do 90 s przy trzymanej blokadzie na maszynie bez nadzoru; poprawka dokłada stan.
  - `[low]` `[reject]` Edge: `:1047` pliki wyników dopisywane bez `runId` — etykieta `full` instaluje się raz, a przebiegi rozdziela wiersz `start`.
  - `[low]` `[defer]` Edge: `AGENTS.md:16` reguła ignoruje `startedAt` przy ponownym użyciu `pid` — poprawka dotyczy `AGENTS.md`.
  - `[low]` `[defer]` Edge: `AGENTS.md:16` zdanie o zajętym ekranie obowiązuje też po końcu pomiaru — poprawka dotyczy `AGENTS.md`.
  - `[low]` `[reject]` Gap: kolejność pauza, chowanie, powrót, `play` bez asercji — dowód na żywo pokazuje tę kolejność; po tej story plik nie jest już zmieniany, a stan za test ma mały zwrot.
  - `[low]` `[reject]` Gap: `Restore-BrowserWindow` nieuruchamiane w self-teście — przeszło na żywo w obu wariantach (`restored foreground=true`).
  - `[low]` `[reject]` Gap: gałąź bramki profili bez testu — przeszła na żywo (`first-profile-clicked`).
  - `[low]` `[reject]` Gap: wyniki po tytule zapasowym bez testu — ścieżka rzadka i przed trzymaniem; zła nazwa kodu nie traci pomiaru.
  - `[low]` `[reject]` Gap: wyrażenie strony bez ścieżki błędu w teście — chybiony selektor i tak daje `not-resumed` i snapshot, więc wynik nie jest fałszywie zdrowy.
  - `[low]` `[reject]` Gap: `$FirstWatchLinkExpression` nieuruchamiane — działa tylko po awarii odcinka S8.
  - `[low]` `[reject]` Gap: prawdziwy `Save-Snapshot` nieuruchamiany — wyjście ma tylko znaczenie lokalne, a poprawka przeniosła jedną linię; ten brak jest wypisany w ryzykach.
  - `[low]` `[reject]` Gap: odstęp ponowień przy `limit` wyłączony w testach — pętla czytana wprost, a przeniesienie jej na zegar stubu to zmiana kodu dla testu.
  - `[low]` `[reject]` Gap: `Wait-MediaStationGone` zastąpione stubem — sześć linii czytanych wprost, z jawnym `return` po terminie.
  - `[low]` `[reject]` Gap: prawdziwe `Invoke-Page`, `Read-Screen`, `Update-PageTarget` nieuruchamiane — przeszły na żywo, a `screen=watch` w wierszach potwierdza `LastScreen`.
  - `[low]` `[reject]` Gap: `Update-BrowserRoot` bez testu — wzorzec z `--type=` przeszedł na żywo przez zamknięcie w `WaitForExit`.
  - `[low]` `[reject]` Gap: `cdp-port-busy` z wariantu bez testu kodu 6 — wpis w mapie czytany wprost; zła pisownia nie traci wyniku.
  - `[low]` `[reject]` Gap: warunek `Wait-BrowseSettled` bez testu — przeszedł na żywo przy bramce i przy rzędach.
  - `[low]` `[reject]` Gap: gałąź ponownego pierwszego planu w `Wait-Playing` bez testu — zdarzenie uboczne; porażka daje głośne `no-playback`.
  - `[low]` `[reject]` Gap, inne: `resumed=true` razem z `error` z trzymania — oba pola niosą prawdę: błąd minął, a odtwarzanie wróciło; wiersz nie gubi faktu.
  - `[false]` `[reject]` Intent: kryterium 4 spełnia zadanie z wycofanej próby — ostatni krok tej próby instaluje je od nowa z zatwierdzonego pliku.
  - `[false]` `[reject]` Intent: dowód żywy istnieje tylko w planie — plan jest zatwierdzany przy finalizacji, a pliki wyników leżą poza worktree zgodnie z ticketem.
  - `[low]` `[reject]` Intent: przeżycie usunięcia worktree bez usunięcia w tym przebiegu, a `Interactive` nie obejmuje wylogowania — akcja wskazuje `runner\`, proof-71 przeżył odtworzenie worktree, a wariant potrzebuje pierwszego planu, więc sesja interaktywna jest warunkiem.
  - `[false]` `[reject]` Intent: wiele godzin nieobserwowane — ticket kończy się krótkim przebiegiem, a wynik odczytuje wpis 24.
  - `[low]` `[reject]` Intent: blokada uśpienia sprawdzona tylko przez `keepAwakeResult` — `suspected-sleep` raportuje porażkę w pełnym przebiegu, a dłuższy test nie mieści się w sesji.
  - `[maybe-false]` `[reject]` Intent: `/browse` przed zamknięciem nie dowodzi zwolnienia ekranu — rozstrzygnęłoby to otwarcie trzech strumieni pod rząd na planie 2 ekranów; gdyby było prawdą, to tylko niska waga, bo S2 i S4 mierzą zwolnienie, a slot wraca po 1–2 min.
  - `[low]` `[reject]` Intent: ścieżka produktu bez wyciszenia drzewa i PageRuntime — pomiar dotyczy trwałości pauzy i okna, a ticket nazywa trójkę `video.pause`, `SW_SHOWMINNOACTIVE`, `--kiosk`; poprawka to edycja planu.
  - `[false]` `[reject]` Intent: oba warianty minimalizują — epika zakazuje `SW_HIDE`, a R12 mówi o dwóch wariantach pauzy i chowania, co `s8a` spełnia.
  - `[low]` `[defer]` Intent: konsumenci blokady to tylko reguła tekstowa — ten sam korzeń co znaleziska o regule, poprawka dotyczy `AGENTS.md`.
  - `[false]` `[reject]` Intent: jedna kopia profilu na przebieg — epika mówi „własna kopia profilu”, a dowody grają w obu wariantach.
  - `[low]` `[reject]` Intent: odpowiedź na pytanie otwarte tylko w planie — pliku ticketu nie wolno zmieniać, a handoff ją przekazuje.

## Design Notes

Drugi wariant `s8a` to przebieg A ze S8: API playera Netflixa i minimalizacja przez `Browser.setWindowBounds`, bez `--kiosk`. Ticket nazywa tylko ścieżkę produktu, spec każe powtórzyć S8, a przebieg B używał zakazanego `SW_HIDE`. `--mute-audio` to jedyne odstępstwo od flag AD-1: odcinek nie może grać w nocy, a pomiar nie dotyczy dźwięku. Lista metod AD-1 wiąże BrowserHost, nie to narzędzie.

Start pełnego zadania zawsze po ostatniej poprawce: działający przebieg odmawia reinstalacji, więc zainstalowanie go za wcześnie zamroziłoby starą kopię.

## Verification

**Commands:**
- `pwsh -NoProfile -File tools/pause-measure.ps1 -SelfTest` -- expected: exit 0 i `VERDICT PASS`, bez wiersza `FAIL`.
- `(Get-FileHash tools/pause-measure.ps1).Hash` -- expected: po kopii `4FCF98F0...8CA`; po patchach review równy `scriptSha256` przebiegu dowodowego i SHA kopii runnera.
- `pwsh -NoProfile -File tools/pause-measure.ps1 -Action Install -TaskName MediaStation-PauseMeasure-Proof -RunLabel proof-dev4 -Variants product,s8a -HoldMinutes 2 -PlaySeconds 15 -SampleMinutes 1 -StartDelayMinutes 0` -- wykonać, gdy `-Proof` nie działa; expected: exit 0, a po ok. 9 min kryteria przebiegu dowodowego.
- `Unregister-ScheduledTask MediaStation-PauseMeasure-Proof -Confirm:$false` -- po zakończeniu dowodu; `results-proof*.jsonl` zostają.
- `pwsh -NoProfile -File tools/pause-measure.ps1 -Action Install -RunLabel full -StartDelayMinutes 90` -- ostatni krok po review, poza subagentem; expected: exit 0, zadanie `Ready`.

## Auto Run Result

Status: built. Maszyna: ran on UM760 (`MEDIASTATION`, `F7BSI`, `EliteMini Series`).

**Zmiana:** runner wielogodzinnego pomiaru pauzy jest w repo, krótki przebieg przeszedł przez harmonogram, a zadanie pełnego pomiaru czeka na start o 23:28:15 (2 warianty po 240 min).

**Pliki:**
- `tools/pause-measure.ps1` -- runner: instalacja kopii i zadania, warianty `product` i `s8a`, blokada, wyniki, self-test.
- `AGENTS.md` -- reguła `foreground.lock` dla żywych kontroli kolejnych wpisów.
- `spike-start-wielogodzinnego-pomiaru-pauzy-netflixa-plan.md` -- ten plan.

**Review:** 56 znalezisk: 5 patchy (1 medium, 4 low), 2 wpisy `deferred` z 5 znalezisk o regule w `AGENTS.md`, 46 odrzuconych z powodami w Review Triage Log. Bez `bad_plan` i `intent_gap`.

**Follow-up review:** `false`; patche: high 0, medium 1, low 4.

**Weryfikacja:**
- `-SelfTest` na `5fa25a9`: exit 0, `VERDICT PASS`, bez `FAIL`. Macierz I/O jest pokryta przypadkami `variant:`, `lock:`, `limit:`, `run:`, `install:`.
- `results-proof-dev4b.jsonl` przez harmonogram, 21:49-21:57, `end` z `exitCode=0`, `profileCopyRemoved=true`, wynik zadania 0, `keepAwakeResult=2147483648`, `scriptSha256` = SHA pliku z repo:
  - `product`: `videoPaused=true`, pozycja 735.592831 przed i po, `screen=watch`, `error=null`, `resumed=true`; po `play` 749.9, później 839.9.
  - `s8a`: `videoPaused=true`, pozycja 840.236669 przed i po, `screen=watch`, `error=null`, `resumed=true`; po `play` 854.6, później 944.6.
- Blokada, zdarzenia i odczyt co sekundę: `product/open` 21:49:26-21:49:48, `product/restore` 21:51:45-21:53:37, `s8a/open` 21:53:37-21:53:57, `s8a/restore` 21:55:54-21:57:47; po końcu nie ma pliku ani `profile\`. Obserwator ruszył o 21:50:19, więc pierwsze okno pochodzi ze zdarzeń.
- Harmonogram: `MediaStation-PauseMeasure`, `Ready`, start 23:28:15, limit 14 h, akcja wskazuje `runner\`. Kopia ma SHA pliku z repo, zadania `-Proof` już nie ma.
- `dotnet test` i `npm test` nie uruchomione: bez zmian w `src/` i `web/`; strażnik `BrowserHostTests.cs:3502` skanuje tylko `src/*.cs`.
- Usunięcia worktree w tym przebiegu nie wykonano: akcja wskazuje `runner\`, a `proof-71` z poprzedniej próby przeżył odtworzenie worktree.

**Ryzyka:**
- Godziny trzymania i blokadę uśpienia potwierdzi dopiero pełny przebieg; wynik odczytuje wpis 24.
- Przeniesienie `$Seen` w `Save-Snapshot` nie zostało wykonane w self-teście ani w dowodzie, bo żaden nie wszedł w tę gałąź.
- Zabicie runnera, np. po limicie 14 h, zostawia `profile\` z ciasteczkami i nie pisze wiersza `end`, dopóki nie sprząta go następny przebieg; wpis 24 powinien to sprawdzić.
- Zwolnienie ekranu przez `/browse` opiera się na S2 i S4; plan ma 2 ekrany, więc start `s8a` tego nie dowodzi.
- Od 23:28:15 pomiar zajmuje jeden z 2 ekranów planu przez ok. 8 h, a żywe kontrole kolejnych wpisów czekają na zwolnienie `foreground.lock`.
</content>
