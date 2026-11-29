---
title: 'Po awarii następny start odcisza proces, którego sesja zniknęła z miksera przy żywym procesie (DW-321)'
type: bugfix
ticket: '8'
created: '2026-11-29'
status: built
baseline_revision: '34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a'
route: full
route_source: pinned
risk: medium
review: thorough
review_source: pinned
lenses_ran: [blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred:
  - summary: >-
      Gdy reguła się kończy, a sesja trzymanego pidu jest nieobecna, nic nie odcisza procesu, jeśli Windows zapamiętał wyciszenie per exe; wpis dziennika znika, więc sprzątanie po awarii też go nie zna.
    evidence: |-
      Edge-case-hunter i blind-hunter (Dev 14.8). To samo było w bazie (wpis znikał jeszcze przy końcu sesji), więc to nie skutek tej zmiany. Nie wiadomo, czy Windows zapamiętuje wyciszenie per exe przy znikaniu sesji: to pytanie (2) DW-321, które ticket zostawia na żywo. Rozstrzygnie to pomiar na UM760: wyciszyć Edge albo Moonlighta, poczekać aż sesja zniknie, odciszyć regułę, sprawdzić czy proces wraca do wyciszenia po powrocie sesji.
    location: >-
      src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs (MutedPids, UnmuteAll)
    severity: medium (unverified)
---

<intent-contract>

## Intent

**Problem:** `AudioRouterEngine.MutedPids` liczy pidy dziennika `audio-muted.json` tylko z `_assigned`, a `Apply` usuwa z `_assigned` każdą sesję, której nie ma w wyliczeniu. Gdy sesja wyciszonego procesu zniknie z miksera, pid wypada z dziennika, więc awaria w tym stanie nie zostawia wpisu, a `ClearStaleMutes` następnego startu nie odcisza procesu (DW-321; AD-5 mówi, że wpis znika przy odciszeniu).

**Approach:** Silnik trzyma osobno pidy wyciszone regułą, których sesja zniknęła (pid → korzeń reguły). `MutedPids` to pidy wyciszonych sesji z `_assigned` plus te trzymane pidy, dopóki reguła ich korzenia nadal wycisza. Pid trzymany odpada, gdy reguła korzenia odcisza albo się kończy (unmute, forget, śmierć korzenia, `UnmuteAll`/`Dispose`), albo gdy pid ma znów obecną sesję w `_assigned` (wtedy jej stan rządzi).

## Boundaries & Constraints

**Always:** Zapis dziennika idzie tylko przy zmianie zbioru pidów (`AudioMuteJournal.Update`), nie przy każdym skanie co 1 s. Dziennik niesie tylko `pid`, czas startu i ścieżkę exe (AD-5, AD-13). Pid procesu, który skończył się wyciszony, zostaje w dzienniku do końca reguły; po awarii `ClearStaleMutes` daje dla niego `audioStaleMuteUnrecoverable {exe}`, jak dziś. Tożsamość pidu czyta się raz, przy pierwszym wejściu do dziennika (bez nowego odczytu dla pidu trzymanego).

**Never:** Zmiana `AudioMuteJournal`, formatu pliku, `ClearStaleMutes` ani architektury (AD-5 już mówi właściwie). Sprzątanie nie odcisza procesu, którym rządzi reguła. Zmiany poza `src/MediaStation.App/Platform/Audio/`, jego testami i liniami DW-321 w rejestrze. Uruchamianie aplikacji, Edge, `tools/check-*` na żywo, testów `Category=Desktop`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Sesja znika, proces żyje | reguła mute na 100, sesja pidu 300 wyciszona, potem usunięta z backendu; skan | pid 300 zostaje w `store.Last`; brak nowego zapisu | — |
| Odciszenie po zniknięciu | stan wyżej, potem `UnmuteProcessTree(100)` albo `ForgetProcessTree(100)` albo śmierć korzenia | następny zapis bez pidu 300 | — |
| Proces skończył się wyciszony | sesja i proces 300 znikają (migawka, `identities.Gone(300)`), korzeń żyje | pid 300 zostaje w dzienniku; po awarii sprzątanie loguje `audioStaleMuteUnrecoverable` z exe 300 | bez próby naprawy |
| Awaria po zniknięciu sesji | silnik 1 bez `Dispose`; silnik 2 z `Initial` = ostatni zapis silnika 1, sesja 300 znów obecna i wyciszona, brak reguły | `ClearStaleAudioMutes` odcisza sesję 300, log `audioStaleMuteCleared` | — |
| Sesja wraca | trzymany pid 300 dostaje nową sesję pod tą samą regułą | wyciszona, pid raz w dzienniku, brak dodatkowego zapisu | — |

</intent-contract>

## Code Map

- `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` -- `MutedPids()` (:175) źródło zbioru dziennika; `Apply` (:349-420), pętla `stale` (:412-415) usuwa nieobecne sesje z `_assigned` — tu zapamiętać pid wpisu z `Value == true` i `Pid > 0` z jego `Root`; po pętli usunąć z trzymanych pidy z obecną sesją w `_assigned`. `Sweep` (:161) woła `_journal?.Update(MutedPids())` tylko przy dostępnej usłudze. `UnmuteAll` (:235) zwraca `_assigned.Count == 0` — nie wliczać trzymanych pidów (nie mają sesji do odciszenia). `AudioRule.IsMuted(root)` (`AudioRule.cs:29`) daje `null` po końcu reguły i `false` przy odciszeniu.
- `src/MediaStation.App/Platform/Audio/AudioMuteJournal.cs` -- tylko do odczytu: `Update` dodaje/usuwa pidy i pisze tylko przy zmianie; `_own` trzyma tożsamość z pierwszego wejścia.
- `tests/MediaStation.Core.Tests/AudioRouterEngineTests.Journal.cs` -- `CreateJournaled` (procesy 100→200→300, 22; żywe tożsamości), test `A_session_that_ends_while_muted_leaves_the_journal_at_the_next_scan` (:128-139) do zastąpienia; `The_entry_goes_when_the_mute_ends_in_any_way` (:94-126) wzorzec dla kryterium 2.
- `tests/MediaStation.Core.Tests/AudioMuteJournalTests.cs` -- `FakeJournalStore` (`Initial`, `Writes`, `Last`), `FakeIdentities` (`Live`, `Gone`, `IdentityOf`); wystarczają, bez zmian.
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-321 (ok. :3549-3558), plik CRLF; zmienić tylko `status: open` na `status: done 2026-11-29 (ticket 14.8)` i dodać linię `Update` z datą.

## Tasks & Acceptance

**Execution:**
- [ ] `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` -- dodać pole trzymanych pidów (pid → korzeń); w `Apply` przy usuwaniu nieobecnej wyciszonej sesji zapisać jej pid i korzeń, po pętli zdjąć pidy z obecną sesją w `_assigned`; w `MutedPids` (lub przed nim w `Sweep`) zdjąć trzymane pidy, których `_rule.IsMuted(root)` nie jest `true`, i zwrócić sumę. Komentarz XML o AD-5 -- naprawa DW-321.
- [ ] `tests/MediaStation.Core.Tests/AudioRouterEngineTests.Journal.cs` -- zastąpić test z :128 testem kryterium 1; dodać teorię kryterium 2 (unmute, forget, śmierć korzenia, dispose po zniknięciu sesji); test procesu zakończonego wyciszonym (pid zostaje, sprzątanie po awarii daje `audioStaleMuteUnrecoverable`); test awarii (drugi silnik z `Initial` = `store.Last` pierwszego odcisza żywy proces); test powrotu sesji (bez dodatkowego zapisu). Dowód „pada przed poprawką”: z nowymi testami w drzewie wstawić na chwilę silnik z bazy (`git show 34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a:src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs > src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs`, z zachowaniem CRLF), uruchomić filtr `AudioRouterEngineTests` z Verification, potem przywrócić poprawkę (`git checkout -- src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` po commicie poprawki); wynik (nazwy padających testów) zapisać w Implementation Notes.
- [ ] `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-321: `status: done 2026-11-29 (ticket 14.8)` i linia `Update 2026-11-29 (auto), Dev 14.8, ran on` + maszyna ustalona komendą z AGENTS.md („Current machine”), np. `UM760 (MEDIASTATION, F7BSI, EliteMini Series)` + `: dziennik trzyma pid wyciszonego procesu po zniknięciu sesji do odciszenia albo końca reguły.`; zachować CRLF (`git diff --stat` pokazuje kilka linii).

**Acceptance Criteria:**
- Given silnik z dziennikiem wyciszył sesję procesu 300, when sesja znika z backendu, a proces żyje, i działa kolejny skan, then ostatni zapis dziennika nadal zawiera pid 300 i skan nie pisze dziennika.
- Given trzymany pid 300 z kryterium 1, when przychodzi `UnmuteProcessTree`, `ForgetProcessTree`, śmierć korzenia 100 albo `Dispose`, then następny zapis dziennika nie zawiera pidu 300.
- Given ostatni zapis dziennika silnika, który nie przeszedł `Dispose` (awaria), z pidem 300 przy zniknionej sesji, when nowy silnik z tym dziennikiem wykonuje `ClearStaleAudioMutes` przy obecnej, wyciszonej sesji pidu 300 spoza reguł, then sesja jest odciszona i log ma `audioStaleMuteCleared` z `pid` 300; a dla procesu, który nie żyje, log ma `audioStaleMuteUnrecoverable` z jego exe i sesja nie jest zmieniana.
- Given kod z `baseline_revision`, when działają nowe testy kryteriów 1 i 3, then padają; na kodzie z poprawką przechodzą wraz z całym `dotnet test --filter "Category!=Desktop"`.
- Given rejestr po zmianie, when czytamy DW-321, then ma `status: done 2026-11-29 (ticket 14.8)`, a `git diff --stat` rejestru pokazuje tylko kilka linii.

## Implementation Notes

- Maszyna: UM760 (MEDIASTATION, F7BSI, EliteMini Series), sprawdzona komendą z AGENTS.md (2026-11-29).
- `AudioRouterEngine.cs`: pole `_absentMuted` (pid -> korzeń reguły). `Apply` zapisuje tam pid wyciszonej sesji (`Value == true`, `Pid > 0`), zanim usunie ją z `_assigned`; po pętli zdejmuje pidy, które mają obecny wpis w `_assigned`. `MutedPids` zdejmuje pidy, których reguła korzenia nie wycisza (`_rule.IsMuted(root) != true`), i zwraca sumę z pidami z `_assigned`. `UnmuteAll` przy pustym `_assigned` czyści trzymane pidy i woła `_journal.Update`, bo wcześniejszy `return true` pomijał skan, więc `Dispose` zostawiłby pid w dzienniku. `AudioMuteJournal`, `ClearStaleMutes` i format pliku bez zmian.
- Testy (`AudioRouterEngineTests.Journal.cs`): test z :128 zastąpiony przez `A_session_that_leaves_the_mixer_while_its_process_lives_keeps_the_pid_in_the_journal` (kryterium 1, bez nowego zapisu i bez nowego odczytu tożsamości); teoria `The_pid_kept_after_its_session_left_goes_when_the_mute_ends_in_any_way` (unmute, forget, rootDies, dispose); `The_pid_kept_after_its_session_left_goes_with_the_mute_while_another_session_stays` (unmute, dispose z żywą sesją obok); `A_process_that_ends_muted_stays_in_the_journal_and_the_cleanup_after_a_crash_reports_it` (`audioStaleMuteUnrecoverable` z exe, sesja bez zmian); `The_cleanup_after_a_crash_unmutes_a_live_process_whose_session_had_left_the_mixer` (kryterium 3, `audioStaleMuteCleared` z pid 300); `A_pid_kept_after_its_session_left_is_not_written_again_when_a_session_comes_back`.
- Dowód „pada przed poprawką” (commit poprawki `c93e84d7`, silnik z `34eeec28` wstawiony na chwilę, filtr `AudioRouterEngineTests&Category!=Desktop`): padło 8 testów: `A_session_that_leaves_the_mixer_while_its_process_lives_keeps_the_pid_in_the_journal`, `The_cleanup_after_a_crash_unmutes_a_live_process_whose_session_had_left_the_mixer`, `A_process_that_ends_muted_stays_in_the_journal_and_the_cleanup_after_a_crash_reports_it`, `A_pid_kept_after_its_session_left_is_not_written_again_when_a_session_comes_back` i cztery przypadki teorii `The_pid_kept_after_its_session_left_goes_when_the_mute_ends_in_any_way`. Przy cofnięciu `git checkout -- AudioRouterEngine.cs` poprawka wróciła (8 trafień `_absentMuted`). Dwa testy z review (`..._while_another_session_stays`) dodane później, nie biegły na bazie.
- Decision (2026-11-29 (auto), Dev 14.8): wpis procesu, który zakończył się wyciszony, zostaje do końca reguły; silnik nie sprawdza żywości procesu (plan i description).

## Plan Change Log

## Review Triage Log

### 2026-11-29 — Review pass
- verdicts: 13 findings — high 0, medium 0, low 8, false 2, maybe-false 3
- findings:
  - `[low]` `[reject]` Martwy proces zostaje w dzienniku, a mapa rośnie (blind-hunter) — zgodne z description i planem („wpis procesu, który nie żyje, zostaje do sprzątania”); mapa jest ograniczona liczbą pidów drzewa w czasie reguły; poprawka to nowa logika żywości wbrew planowi.
  - `[maybe-false]` `[defer]` Koniec reguły przy nieobecnej sesji nie odcisza procesu, który Windows zapamiętał per exe (blind-hunter) — to pytanie (2) DW-321, które ticket zostawia na żywo; to samo było w bazie. Rozstrzygnie pomiar na UM760 (patrz `deferred`).
  - `[low]` `[patch]` Droga „reguła się kończy” przy żywej sesji obok trzymanego pidu nie jest przetestowana (blind-hunter) — dodano teorię `..._while_another_session_stays` (unmute, dispose).
  - `[low]` `[reject]` `MutedPids` ma efekt uboczny (czyszczenie) (blind-hunter) — nazwa myląca, ale wołają ją tylko `Sweep` i `UnmuteAll`, bez szkody; refaktor to kosmetyka. Przypadek unmute-potem-mute między dwoma wywołaniami nie istnieje: każdy `Execute` kończy się `Sweep`.
  - `[low]` `[reject]` Brakujące przypadki brzegowe testów (dwie sesje jednego pidu, zmiana korzenia, błąd zapisu) (blind-hunter) — kod stoi na prostych regułach z kryteriów; żaden z przypadków nie pokazuje złego wyniku.
  - `[false]` `[reject]` Status DW-321 `done` jest zbyt mocny (blind-hunter) — ticket wprost żąda `status: done` dla DW-321; żywy punkt opisuje linia `Update` (`not-applicable`, `live checks off`, odbiór epiki na UM760).
  - `[low]` `[reject]` Komentarz niejasny, teoria z napisami zamiast enum (blind-hunter) — kosmetyka, istniejący wzorzec w tym pliku (teoria `how`).
  - `[low]` `[reject]` Pid trzymany po śmierci procesu może zostać użyty ponownie w drzewie; dziennik zostaje ze starym czasem startu, po awarii nowy proces jest „unrecoverable” (edge-case-hunter) — wymaga ponownego użycia pidu w drzewie w czasie reguły i awarii w tym oknie; w bazie wpis ginął razem z sesją, więc to wąskie pogorszenie. Poprawka wymaga zmiany `AudioMuteJournal` (zakaz w planie) albo sprawdzania żywości (wbrew planowi). Zapisane jako ryzyko szczątkowe.
  - `[maybe-false]` `[defer]` Koniec reguły przy nieobecnej sesji zostawia proces bez odciszenia i bez wpisu (edge-case-hunter) — ta sama przyczyna co wiersz 2; wspólny wpis `deferred`.
  - `[maybe-false]` `[defer]` `Dispose` przy pustym `_assigned` i sesji, która wróciła od ostatniego skanu, czyści wpis, choć sesja jest wyciszona (edge-case-hunter) — okno do 1 s; w bazie sesja i tak nie byłaby odciszona; ta sama przyczyna co wiersz 2 (wspólny `deferred`). Skan przed czyszczeniem nie pomógłby: bez wpisu w `_assigned` `Apply` niczego nie odcisza.
  - `[low]` `[patch]` Test martwego procesu nie sprawdza, że sesja zostaje bez zmian (edge-case-hunter) — test trzyma teraz sesję i sprawdza `Muted == true` i `SetCalls == 0`.
  - `[low]` `[reject]` Diff i testy nie dotykają powierzchni żywej (prawdziwy miks, plik, Windows) (intent-alignment) — intencja wprost wyłącza ją: ticket i decyzja użytkownika 2026-11-29 (`live checks off`); idzie do odbioru epiki na UM760.
  - `[false]` `[reject]` Pole `status` rejestru ma tekst `done 2026-11-29 (ticket 14.8)`, a nie samo `done` (intent-alignment) — ten format żąda plan i ticket, tak samo jak inne wpisy rejestru (np. DW-319 `done 2026-11-27 (ticket 11.20)`).

## Design Notes

Osobna mapa zamiast zostawiania nieobecnych sesji w `_assigned`: `_assigned` jest kluczem sesji, a `HasAssignedSessions`, `NeedsSweeping`, `UnmuteAll` i odciszanie po końcu reguły zakładają, że wpis ma żywą sesję. Mapa pid → korzeń zostawia tamte ścieżki bez zmian i dotyka tylko zbioru dziennika. Decision (2026-11-29 (auto), Plan 14.8): pid trzymany odpada przy końcu reguły także bez odciszenia sesji (nie ma jej), zgodnie z ticketem („wpis trwa do odciszenia albo końca reguły”).

Szkic:

```csharp
private HashSet<int> MutedPids()
{
    foreach (var (pid, root) in _absentMuted.ToArray())
        if (_rule.IsMuted(root) != true) _absentMuted.Remove(pid);
    return _assigned.Values.Where(e => e.Value && e.Pid > 0).Select(e => e.Pid)
        .Concat(_absentMuted.Keys).ToHashSet();
}
```

## Verification

Maszyna planu: UM760 (MEDIASTATION, F7BSI, EliteMini Series).

**Commands:**
- `dotnet build MediaStation.slnx` -- expected: exit 0, bez nowych ostrzeżeń.
- `dotnet test --filter "Category!=Desktop"` (raz, po ostatniej zmianie kodu) -- expected: exit 0; zapis komendy, kodu wyjścia i commitu.
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~AudioRouterEngineTests&Category!=Desktop"` na `baseline_revision` z nowymi testami -- expected: testy kryteriów 1 i 3 padają (dowód „pada przed poprawką”).
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` -- expected: kilka linii, nie cały plik.

**Live (not-applicable: live checks off):**
- Prawdziwa awaria MediaStation przy wyciszonym Edge albo Moonlighcie, którego sesja zniknęła z miksera, i następny start z odciszeniem -- `not-applicable`, powód `live checks off`; idzie do odbioru epiki na UM760.

**Zapis przebiegu (Dev 14.8, UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29):**
- `dotnet build MediaStation.slnx` -- exit 0, 0 błędów; żadne ostrzeżenie nie dotyczy `Platform/Audio/` ani nowych testów (ostrzeżenia CS8602 w `OrchestratorLoopTests.cs` są sprzed zmiany).
- `dotnet test tests/MediaStation.Core.Tests --filter "FullyQualifiedName~AudioRouterEngineTests&Category!=Desktop"` na `baseline_revision` (silnik z `34eeec28` + nowe testy z `c93e84d7`) -- exit 2, 8 testów pada (nazwy w Implementation Notes). Z poprawką: exit 0, 85 zielonych.
- `dotnet test --filter "Category!=Desktop"` na `c93e84d7` (poprawka i pierwsze testy) -- exit 0, 5367 zielonych, 0 pominiętych.
- `dotnet test --filter "Category!=Desktop"` na `36e03259` (po patchach z review, kod produktu bez zmian) -- exit 0, 5369 zielonych, 0 pominiętych. Zmieniły się tylko testy, więc przebieg powtórzony raz.
- `git diff --stat -- _bmad-output/initiative-mediastation-mvp/deferred-work.md` (commit `31c560ed`) -- 3 linie (2 wstawienia, 1 usunięcie), CRLF zachowany.
- Live (not-applicable: live checks off): prawdziwa awaria przy wyciszonym Edge albo Moonlighcie -- `not-applicable`, powód `live checks off`.

## Auto Run Result

Status: built. Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-29. Blocking condition: none.

**Zmiana:** `AudioRouterEngine` trzyma pid wyciszonego procesu po zniknięciu jego sesji z miksera (mapa pid -> korzeń reguły) do odciszenia, końca reguły, powrotu sesji albo `UnmuteAll`/`Dispose`; dziennik nie zmienił formatu ani momentu zapisu. DW-321 ma `status: done 2026-11-29 (ticket 14.8)`.

**Pliki:**
- `src/MediaStation.App/Platform/Audio/AudioRouterEngine.cs` -- pole `_absentMuted`, zapis w `Apply`, zdjęcie w `MutedPids`, czyszczenie w `UnmuteAll`.
- `tests/MediaStation.Core.Tests/AudioRouterEngineTests.Journal.cs` -- test zastąpiony (kryterium 1) i 9 dalszych przypadków w 5 metodach (w tym 2 teorie).
- `_bmad-output/initiative-mediastation-mvp/deferred-work.md` -- DW-321 `done` i linia `Update`.

**Commity:** `c93e84d77cde79f038953bb97e859ceb789acdea` (poprawka i testy), `36e03259` (testy z review), `31c560ed` (rejestr).

**Review (thorough, 4 soczewki):** 13 wpisów: high 0, medium 0, low 8, false 2, maybe-false 3. Patche: 2 (low, tylko testy). Odroczone: 1 wpis `deferred` (3 wiersze, medium niezweryfikowane: odciszenie procesu bez sesji po końcu reguły, pytanie (2) DW-321). Odrzucone: 8 wierszy `low` i `false` z powodami w Review Triage Log.

**Follow-up review recommended:** `false` (patche: 0 high, 0 medium).

**Ryzyka szczątkowe:** (1) ponowne użycie pidu w drzewie w czasie reguły zostawia w dzienniku stary czas startu, więc po awarii nowy proces dałby `audioStaleMuteUnrecoverable`; poprawka wymaga zmiany `AudioMuteJournal` albo sprawdzania żywości, wbrew planowi. (2) Żywe pytania DW-321 (czy sesja znika przy żywym procesie, czy Windows zapamiętuje wyciszenie per exe) zostają do odbioru epiki na UM760.
