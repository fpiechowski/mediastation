---
title: 'Po awarii następny start odcisza proces, którego sesja zniknęła z miksera przy żywym procesie (DW-321)'
type: bugfix
ticket: '8'
created: '2026-11-29'
status: ready-for-dev
baseline_revision: '34eeec280fb1bb5e5788779e5d1f07d92f8a0f4a'
route: full
route_source: pinned
risk: medium
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
followup_review_recommended: false
context: []
warnings: [oversized]
deferred: []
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

## Plan Change Log

## Review Triage Log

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

## Auto Run Result

Status: ready-for-dev (halt after planning, Plan 14.8, 2026-11-29, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)). Blocking condition: none.
