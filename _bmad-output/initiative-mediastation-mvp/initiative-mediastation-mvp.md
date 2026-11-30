---
type: initiative
title: "MediaStation MVP"
parent: none
covers: [CAP-1, CAP-2, CAP-3, CAP-4, CAP-5, CAP-6, CAP-7, CAP-8, CAP-9, CAP-10, CAP-12]
after: []
assignee: ""
risk: high
status: done
tracker_id: "MED-6"
remote: "nimbalyst://MED-6"
---

# MediaStation MVP

## Description

UM760 pod TV przejmuje rolę TV boxa: pełnoekranowy shell obsługiwany pilotem, Netflix w Edge sterowany D-padem przez CDP, audio focus, OSK, Moonlight i aplikacje natywne. „Do oceny” z QR do Filmwebu (CAP-11) jest poza MVP od 2026-11-15. Kontrakt jest w specu `spec-mediastation` i jego companions (architecture spine, `EXPERIENCE.md`, `DESIGN.md`, digest spike'a UM760); ta inicjatywa dostarcza CAP-1–CAP-10 i CAP-12 w epikach z `tickets.toml`, w ich kolejności (2026-11-29 każda z tych epik jest zamknięta; `epic-do-oceny` jest `dropped`). Od 2026-11-29 epika 14 `epic-daily-use` usuwa blokady codziennego użycia pod TV. 2026-11-30 inicjatywa jest zamknięta (`status: done`) z decyzji użytkownika; punkt 1 „Done when” to ryzyko przyjęte przez użytkownika (Notes).

## Outcome

Eliza, nietechniczna codzienna użytkowniczka VIDAA, sama wybiera MediaStation do Netflixa; sygnałem jest success signal specu (7 kolejnych seansów, tydzień bez prośby o pomoc).

## Done when

1. Success signal specu: Eliza przez 7 kolejnych seansów z Netflixem sama wybiera MediaStation zamiast VIDAA i przez tydzień ani razu nie prosi autora o pomoc.
2. Na UM760 przy TV cały wieczór z Netflixem (profil, przeglądanie, wyszukiwanie, odtwarzanie, Back, wyjście) przechodzi D-padem, bez trybu myszy, w co najmniej 1080p.
3. Home zawsze przywraca ekran główny, także gdy fokus ukradło inne okno, przy zawieszonym UI i przy zerwanym CDP.
4. Każda capability CAP-1–CAP-10 i CAP-12 (CAP-11 jest poza MVP) działa w buildzie zainstalowanym przez `tools/install.ps1` i startującym „at logon” z `--supervise`.

## Boundaries

Granica: capabilities specu, jedna na epikę, poza CAP-4 + CAP-5 (jeden właściciel i moduł `Platform/Window+Audio`). Jeden właściciel (autor) z lane'ami agentów, jedna maszyna produkcyjna (UM760). Poza zakresem: Non-goals specu; autologowanie, ukrycie pulpitu i polityka Windows Update konfiguruje autor poza produktem (AD-13). Tracer path: E1 → E4 daje ekran główny z pilota na TV; E7 daje pierwszy wieczór z Netflixem.

- Touch point: Netflix (serwis, tylko konsumowany przez stronę) — owner: epic-netflix-dpad
- Touch point: Microsoft Edge / Chrome (przeglądarka evergreen, uruchamiana i sterowana) — owner: epic-browserhost
- Touch point: Moonlight-qt 6.2.0 i host Sunshine/Apollo w LAN (klient uruchamiany z CLI, host konfigurowany) — owner: epic-moonlight-native
- Touch point: Plex HTPC (uruchamiany przez `Process.Start`) — owner: epic-moonlight-native
- Touch point: Windows Task Scheduler (zadanie „at logon”) — owner: epic-deploy-resilience
- Touch point: `spike/` (zamrożona referencja zachowania, nie budowana) — owner: epic-foundation-contracts
- Touch point: GitHub Releases i Actions repo `fpiechowski/mediastation` (publiczne; źródło aktualizacji) — owner: epic-deploy-resilience

## References

- spec — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, sekcje Capabilities, Constraints, Non-goals, Open Questions
- constraint — ten sam spec, sekcja Constraints (prywatność OSK i Filmwebu, jedna powierzchnia 1920×1080, zakazy sterowania przeglądarką)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-1–AD-16, Stack, Structural Seed)
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md
- research — _bmad-output/initiative-mediastation-mvp/research-browser-control-for-streaming-services/digests/spike-um760.md

## Notes

- Decision: podział na 11 epik wzdłuż CAP-N, CAP-4 i CAP-5 w jednej epice; kolejność wg łańcucha zależności specu (zaakceptowane przez użytkownika, 2026-10-18).
- Decision: story 1 epiki BrowserHost (tryb okna przeglądarki i źródło wersji poza CDP) wyprzedza stories epik Windows & audio focus i OSK, zgodnie ze specem. `tickets.py` zgłosi `order_conflict` epic-windows-audio → epic-browserhost; jest zamierzony, kolejność epik zostaje ze specu (2026-10-18).
- Decision: weryfikacja J4 na UM760 z CAP-2 przechodzi do epiki BrowserHost, bo wymaga AppMenu (CAP-6) i prawdziwego hosta (CAP-7); Core testy CAP-2 zostają w epic-orchestrator-lifecycle (2026-10-18).
- Decision: logger JSON Lines (UTC, rotacja dzienna) z CAP-12 dostarcza epic-foundation-contracts, bo checki CAP-3 i CAP-9 czytają logi; epic-deploy-resilience go nie powtarza (2026-10-18).
- Decision: jedyny CI to `release.yml` w GitHub Actions na tagu `v<semver>` (change-osk-everywhere-github-update, 2026-10-18); do jego powstania w epice Deploy & resilience build trafia na UM760 przez ręczne `dotnet publish` i kopię. Repo publiczne od 2026-10-18.
- Decision: CAP-2 i CAP-3 idą równolegle po E1 — rekord `SetInputRouting` żyje w kontraktach Core z E1 (2026-10-18).
- Open question: osiem Open Questions specu ma przypisane epiki i wczesne stories spike/pomiarowe — szczegóły w Notes każdej epiki.
- Decision: każdy ticket z `risk = "medium"` dostaje pełne lenses review zamiast `quick`; `quick` zostaje dla `low` (retro epiki 1, N4/A12, R5, 2026-10-21).
- Decision: kanoniczne miejsce wyniku HITL to sekcja `Verification` w planie ticketu, z datą i środowiskiem; commit body tylko streszcza, nie jest źródłem (retro epiki 1, N5/A10, R5, 2026-10-21).
- Decision (2026-11-11 (auto), Sofia, replan epic-osk po epice 12): nowa epika 13 `epic-netflix-player` (CAP-8, pasek kontrolek odtwarzacza Netflixa, DW-198 i DW-219) jako szkielet po `epic-deploy-resilience`, bez cięcia na wpisy; rekomendacja UX z `8992f66`: po epikach MVP, które jeszcze czekają, z pomiarem, architekturą i refinementem UX w inception. DW-219 wcześniej jako hotfix drivera (AD-13), jeśli DW-134 pokaże nakładkę i przycisk naraz.
- Decision (2026-11-24, decyzja użytkownika z 2026-11-15; wykonanie `(auto)`, Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): `epic-do-oceny` (CAP-11) wyjęta z MVP jako nice-to-have po zamknięciu epic-osk. Epika, jej Notes i wpisy rejestru zostają jako materiał na przyszłą inicjatywę (`status: dropped` w pliku epiki, wpis w `tickets.toml` zostaje); „Done when” i `covers` poprawione, `after` na nią w epic-moonlight-native usunięte, touch point filmweb.pl skreślony. Spec `spec-mediastation` nadal opisuje CAP-11, bo spec jest źródłem także dla przyszłej inicjatywy.
- Decision (2026-11-24, decyzja użytkownika; wykonanie Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): epic-osk zamknięta (`status: done`), odbiór rundy 3 przerwany przez użytkownika i przyjęty (`epic-osk-um760-acceptance-3.md`).
- Decision (2026-11-29, decyzja użytkownika; wykonanie Sofia, zamknięcie epik 10, 11 i 13, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): `epic-moonlight-native`, `epic-deploy-resilience` i `epic-netflix-player` zamknięte (`status: done`) po zbiorczym odbiorze na UM760 (`tickets/batch-acceptance-epics-10-11-13-um760-acceptance.md`, `verdict: accepted`, tryb szybki, HEAD `cc7685e9`). Słowa użytkownika: „Wiesz co, przeklikałem aplikację na szybko i ja akceptuję to, co jest dostarczone.” Punkty bez osobnego raportu to ryzyko przyjęte przez użytkownika, nie wynik `pass`. Każda epika z `tickets.toml` jest teraz `done` albo `dropped`.
- Decision (2026-11-29 (auto), Sofia, zamknięcie epik 10, 11 i 13): otwarte wpisy `deferred-work.md` zamkniętych epik nie mają późniejszej epiki w MVP, więc dostają właściciela poza inicjatywą: `initiative-headless-tests` (kontrole, sondy, testy, obserwacje do pierwszego żywego przebiegu), `initiative-shell-moonlight-settings` (hosty Moonlight i aplikacji natywnych) albo `backlog po MVP` (zachowanie produktu bez inicjatywy; przydziela Program Lead). Szczegóły i listy w Notes każdej epiki. Inicjatywa nie jest zamknięta: „Done when” 1 (success signal Elizy) nie ma jeszcze dowodu, a otwarte wpisy z właścicielem `architecture`, `ux` i narzędziowym czekają na sesje follow-up (krok 6 `fp-initiative-lead`).
- Decision (2026-11-29, decyzja użytkownika z planu „co dalej”; wykonanie (auto), Sofia, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): nowa epika 14 `epic-daily-use` („Codzienne użycie pod telewizorem”) po `epic-netflix-player`. Usuwa to, co blokuje codzienne użycie na UM760 pod TV przy produkcie zainstalowanym i aktualizowanym z kanału wydań: DW-31, DW-40, DW-321, DW-328, DW-333, DW-356, DW-357, DW-376, DW-380 oraz bilety backlogu 10, 18, 19 i 24 (przeniesione do epiki). 13 wpisów, wszystkie `hitl = false`, `verify` bez kontroli na żywo; szczegóły i cięcie w Notes epiki. Poza zakresem: DW-383 (UX i architektura), DW-87, DW-88, testy headless, ustawienia Moonlighta, HBO i Disney+, MCP. `covers` epiki dodaje CAP-2 (wybudzenie, wpis 13), więc inicjatywa nie zmienia `covers`.
- Decision (2026-11-29 (auto), Sofia, sprzątanie po MVP): bilety backlogu 5, 6, 8, 9, 11, 12, 14 i 16 są `dropped` (ich wpisy rejestru są `done`), DW-20 i DW-21 są odrzucone (`status: closed`, bmad-loop usunięty), DW-62, DW-63 i 10 wpisów `epic-do-oceny` mają właściciela `backlog po MVP` (commit `cd8a1d07`).
- Decision (2026-11-29 (auto), aktywacja magazynu `nimbalyst`, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): inicjatywa ma element trackera MED-6 (Initiative, status `active`), bo jest rodzicem otwartej epiki `epic-daily-use` (MED-7). Zamknięte epiki i ich wpisy `done` nie są publikowane. Pozostałe inicjatywy (`initiative-headless-tests`, `initiative-shell-moonlight-settings`, `initiative-streaming-hbo-disney`, `initiative-ai-assistant-mcp`) nie mają jeszcze epik, więc dostaną element trackera przy swojej incepcji (`publication = "at_inception"`).
- Decision (2026-11-29, decyzja użytkownika, sesja „Planowanie po bieżącej inicjatywie”): `architecture-mediastation/` i `ux-mediastation/` w tym folderze to żywe dokumenty całego produktu, a nie tylko MVP. Kolejne inicjatywy dołączają je jako companions po ścieżce i aktualizują na miejscu (`bmad-architecture`, `bmad-ux` w trybie aktualizacji), bez kopii w swoim folderze. Odrzucone: inicjatywa-rodzic z przeniesionymi dokumentami (ok. 240 plików odnośników w biletach i planach MVP, zmiana modułu `fp`). `spec-mediastation` zostaje dokumentem MVP; nowe inicjatywy biorą go tylko jako źródło.
- Decision (2026-11-30, decyzja użytkownika, przekazana przez Initiative Lead; wykonanie Sofia, zamknięcie inicjatywy, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): inicjatywa zamknięta, `status: done`. Każda epika z `tickets.toml` jest `done` (epiki 10, 11, 13 i 14 po słowie „accepted” użytkownika) albo `dropped` (`epic-do-oceny`). „Done when” 1 (success signal: 7 kolejnych seansów Elizy i tydzień bez prośby o pomoc) nie ma dowodu. Użytkownik przyjmuje go jako ryzyko. Punkt 1 zamyka prawdziwe użycie pod TV, po zamknięciu inicjatywy.
- Decision (2026-11-30 (auto), Sofia, kontrola zamknięcia według „Done when”, ran on UM760): stan dowodu każdego punktu. To jest dowód, nie wynik `pass` dla całego punktu.
  - 1: brak dowodu; ryzyko przyjęte przez użytkownika (punkt wyżej).
  - 2 (wieczór z Netflixem przy TV, D-pad, co najmniej 1080p): otwarty. Odbiory epik Netflixa (`epic-netflix-dpad`, `epic-netflix-stabilization`, `epic-netflix-player`) i `epic-osk` przeszły na UM760 z D-padem, ale na monitorze, nie przy TV. Żaden plan nie ma pełnego wieczoru przy TV. Q8 odbioru `epic-daily-use` (TV off/on, rozdzielczość) użytkownik przyjął słowem, bez testu i raportu.
  - 3 (Home zawsze przywraca ekran główny): częściowo. Kod i testy: fokus ukradziony, zawieszony shell (DW-31 i bilet 10 w `epic-daily-use`), zerwane CDP (DW-55, odbiór `epic-browserhost`), cicha utrata hooka (DW-333). Odbiory `epic-home-screen`, `epic-input`, `epic-browserhost` i Q6 `epic-daily-use` (Home z pilota, `inputHookReregistered: 0`) na UM760, na monitorze. Q6 nie objął 15 min bez klawisza (najdłuższa przerwa 343 s).
  - 4 (każda CAP w buildzie z `tools/install.ps1`, start „at logon” z `--supervise`): częściowo. Na UM760 były zainstalowane 0.1.0 (`v0.1.0`, `143bef1c`), potem `0.1.1-acc.1` i `0.1.1-acc.2` skryptem `tools/install.ps1` (odbiór `epic-daily-use`, droga B). 2026-11-30 zadanie `MediaStation` ma jeden wyzwalacz „at logon” i akcję `...\0.1.1-acc.2\MediaStation.exe --supervise`. Wydanie `v0.1.1` (`b80436ed`, ma kod epiki 14) jest opublikowane 2026-11-30 z zipem i `.sha256`, ale w chwili kontroli nie jest jeszcze zainstalowane na UM760. CAP-y w buildzie zainstalowanym sprawdził zbiorczy odbiór epik 10, 11 i 13 (szybki, słowem) i odbiór `epic-daily-use` (Q1–Q6 `pass`, Q7–Q12 słowem). Nie każda CAP ma osobny raport z buildu zainstalowanego.
  - Punkty 2–4 zostają jako otwarte punkty MVP. Użytkownik zna ten stan i zamyka inicjatywę. Gdy użytkownik nie przyjmuje punktów 2–4 jako ryzyka tak jak punktu 1, inicjatywa wraca do `in-progress`.
- Decision (2026-11-30 (auto), Sofia, zamknięcie inicjatywy): otwarte wpisy `deferred-work.md` zostają bez zmiany właściciela. Wpisy z właścicielem `architecture` i `ux` należą do żywych dokumentów produktu (decyzja użytkownika z 2026-11-29 wyżej), więc stoją ponad tą inicjatywą, tak jak wpisy narzędziowe (`bmad-project-context`, Smithy, Sofia przy planie odbioru). Wpisy `initiative-headless-tests`, `initiative-shell-moonlight-settings` i `backlog po MVP` przydziela Program Lead. Liczby w handoffie zamknięcia.
- Decision (2026-11-30 (auto), Sofia, retro `epic-daily-use` D6): reguła „pada przed poprawką” w `verify` jest w `_bmad/custom/bmad-agent-po.toml` (`persistent_facts`): czerwona asercja na starej logice, nie błąd kompilacji.
- Decision (2026-11-30 (auto), Sofia, retro `epic-daily-use` D8): podział `SupervisorRun.cs` (1166 linii) to DW-403, właściciel `backlog po MVP`, warunek: przed następną zmianą AD-17. Nikt go teraz nie buduje.
- Decision (2026-11-30, decyzja użytkownika („1. potwierdzam”), przekazana przez Initiative Lead; wykonanie Sofia): użytkownik potwierdza, że „Done when” 2, 3 i 4 (wieczór z Netflixem przy TV w co najmniej 1080p; Home zawsze przywraca ekran główny; instalacja ze startem „at logon”) przyjmuje jako ryzyko, tak jak punkt 1 wcześniej. Zamyka je prawdziwe użycie pod TV. Inicjatywa zostaje `status: done`; zastrzeżenie z wpisu „stan dowodu” (powrót do `in-progress`) nie zachodzi.
