---
type: epic
title: "Deploy & resilience"
parent: initiative-mediastation-mvp
covers: [CAP-12]
after: []
assignee: ""
risk: medium
---

# Deploy & resilience

## Description

CAP-12: MediaStation instaluje się skryptem, startuje po zalogowaniu, sama wraca po awarii i aktualizuje się z GitHub Releases jednym OK z ekranu głównego, więc nocny restart przez Windows Update nie zostawia Elizy przed pulpitem, a nowa wersja nie wymaga autora przy UM760. Epika dostarcza `tools/install.ps1` z paczki release'u do katalogu wersji, zadanie Task Scheduler „at logon”, tryb `--supervise` z backoffem, handoffem i rollbackiem, release workflow w GitHub Actions (`.github/workflows/release.yml`), Updater z przyciskiem aktualizacji na Home, ścieżkę hotfixu drivera i exit codes `--smoke`. Logger JSON Lines dostarcza już epic-foundation-contracts.

## Outcome

Eliza po każdym restarcie PC zastaje ekran główny, autor poprawia driver bez reinstalacji, a nowa wersja trafia na UM760 przez tag w repo i jedno OK na Home; sygnałem jest success CAP-12.

## Done when

1. `tools/install.ps1` instaluje pierwszą wersję z paczki release'u do katalogu wersji i rejestruje zadanie „at logon” z `--supervise`; po restarcie Windows na UM760 MediaStation sama wraca na ekran główny (AD-2, AD-13, AD-17).
2. Zabicie procesu dziecka kończy się restartem z backoffem i powrotem na ekran główny, z adopcją żywych aplikacji (AD-2, AD-10).
3. Podmiana pliku drivera w `page/` bieżącej wersji i „Uruchom ponownie” z pilota wdrażają hotfix bez ponownej instalacji (AD-13).
4. `--smoke` zgłasza osobnymi kodami wyjścia `CdpUnavailable`, `PortInUse` i `ProfileInUse` i nie przechodzi przy różnicy `Browser.getVersion` (AD-1, AD-13).
5. Tag testowy `v<semver>` uruchamia `.github/workflows/release.yml` i daje GitHub Release z dwoma assetami (zip i `.sha256`), a `MediaStation.exe` z paczki raportuje wersję z tagu (AD-13, AD-17).
6. Na UM760 ręczne zastosowanie wersji N+1 nad N kończy się ekranem głównym z adopcją Netflixa, a celowo zepsuta N+2 po 3 nieudanych startach sama wraca do N+1 (AD-2, AD-17).
7. Przy nowszym release przycisk aktualizacji pojawia się na Home i jedno OK kończy się nową wersją na ekranie głównym; bez nowszego release przycisku nie ma; zła suma sha256 daje stan błędu i brak podmiany (AD-17).

## Boundaries

`tools/install.ps1`, `--supervise`, `Smoke/`, `.github/workflows/release.yml`, Updater i przycisk aktualizacji w nagłówku Home (Shell). Nie: autologowanie, ukrycie pulpitu, polityka Windows Update (autor, poza produktem), automatyczna obsługa awarii (Non-goals); layout nagłówka Home (epic-home-screen).

## References

- parent — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, Capabilities CAP-12
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-1 (trigger planu C), AD-2, AD-10, AD-13 (Build, Deploy, Hotfix drivera, Smoke, Aktualizacja przeglądarki), AD-17
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Component Patterns → Przycisk aktualizacji, State Patterns → Powierzchnie, Interaction Primitives (model fokusu), Voice and Tone; _bmad-output/initiative-mediastation-mvp/ux-mediastation/DESIGN.md (`update-button`)

## Notes

- Decision: release przez GitHub Actions, repo publiczne, Updater bez tokenu (2026-10-18).
- Decision: przy inception epika dostaje story „Release workflow w GitHub Actions” — `.github/workflows/release.yml` na tagu `v<semver>`: testy Core i web, `dotnet publish` self-contained win-x64 z `Version` z tagu, zip + `.sha256`, GitHub Release; verify: tag testowy daje release z dwoma assetami, a `MediaStation.exe` raportuje wersję z tagu (2026-10-18).
- Decision: przy inception epika dostaje story „Wersjonowana instalacja, handoff i rollback” — `install.ps1` z paczki release'u do `<wersja>\`, handoff supervisora z przepięciem zadania, sygnał gotowości, rollback po 3 nieudanych startach, sprzątanie starszych wersji; verify: na UM760 instalacja wersji N, ręczne zastosowanie N+1 kończy się Home z adopcją Netflixa; celowo zepsuta N+2 wraca do N+1 sama (2026-10-18).
- Decision: przy inception epika dostaje story „Updater i przycisk aktualizacji na Home” — Updater (`CheckForUpdate` przy starcie i raz na dobę, `DownloadUpdate` z weryfikacją sha256), pole `update` w snapshocie, przycisk w Shell wg DESIGN.md i EXPERIENCE.md (Component Patterns → Przycisk aktualizacji), `settings.json` → `update.repo`; verify: przy nowszym release przycisk się pojawia, jedno OK kończy się nową wersją na Home; bez nowszego release przycisku nie ma; zła suma daje stan błędu i brak podmiany (2026-10-18).
- Decision: kolejność nowych stories 1 → 2 → 3 („Release workflow” → „Wersjonowana instalacja” → „Updater”), po stories `install.ps1` i `--supervise`, które story „Wersjonowana instalacja, handoff i rollback” rozszerza (2026-10-18).
- Decision: logi JSON Lines z success CAP-12 dostarcza epic-foundation-contracts; ta epika ich nie powtarza (2026-10-18).
- Waits on epic-home-screen because: AppMenu „Uruchom ponownie” dla hotfixu drivera; nagłówek Home i model fokusu dla przycisku aktualizacji.
- Waits on epic-moonlight-native because: adopcja żywego Moonlighta po restarcie przez `--supervise`.
- Deferred: `update.repo` w `settings.json` przyjmuje `owner/..`. Źródło: F18 w retro epic-foundation-contracts (`_bmad-output/initiative-mediastation-mvp/tickets/epic-foundation-contracts/epic-foundation-contracts-retrospective.md`). Warunek: story „Updater i przycisk aktualizacji na Home”, zanim Updater zbuduje z `update.repo` URL (2026-10-20).
- Deferred: `SingleInstance` (`mutexUnavailable`) nie ma testu ani pełnego manualnego pokrycia. Źródło: R4/N3 w retro epic-foundation-contracts (`_bmad-output/initiative-mediastation-mvp/tickets/epic-foundation-contracts/epic-foundation-contracts-retrospective.md`). Warunek: pierwsza story dotykająca startu procesu, `--supervise` albo instalacji (2026-10-21).
- Deferred: modalny `MessageBox` przy awarii WebView2 blokuje start w trybie bezobsługowym. Źródło: R7/N8 w retro epic-foundation-contracts (`_bmad-output/initiative-mediastation-mvp/tickets/epic-foundation-contracts/epic-foundation-contracts-retrospective.md`). Warunek: story `--supervise` (2026-10-21).
- Waits on epic-netflix-dpad because: tryb `--smoke` i przebieg Netflixa powstają tam (wpisy 22 i 23); ta epika dokłada do `Smoke/` osobne kody wyjścia (inception epic-netflix-dpad, 2026-10-30).
- Deferred (2026-11-09 (auto), Sofia, zamknięcie epic-netflix-dpad): przy refinementie tej epiki rozstrzygnąć odporność shella z rejestru: DW-114 (zablokowana nawigacja zostawia `ShellOutbox` bez `ready`), DW-115 (padnięcie WebView2 shella tylko loguje, bez `Reload` i kodu awarii dla `--supervise`), DW-116 (luki w obsłudze błędów mostu shella) oraz DW-121 (bramka jakości `--smoke` patrzy tylko na `videoHeight`, razem z osobnymi kodami wyjścia smoke). Szybki restart po awarii (`--supervise`) to też jedna z opcji DW-160 (Home i Back z pilota w przerwie MediaStation trafiają do przeglądarki; decyduje architektura).
- Deferred (2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), zamknięcie epic-osk): przy refinementie tej epiki rozstrzygnąć wpisy rejestru przeniesione z epic-osk, o odporności i kontrolach: DW-6 (reset stanu `InputPolicy` przy ponownej rejestracji hooka i watchdog hooka; reszta zakresu zamknięta w 8.10), DW-235 (osłona utworzenia okna OSK), DW-236 (okno OSK przy kilku ekranach i innym DPI), DW-137, DW-244 i DW-256 (testy adapterów Win32 bez Win32), DW-246, DW-257 (budżet widoczności po zimnym starcie; właściciel Winston), DW-258 (kontrole kończące się `throw`), DW-225, DW-238, DW-270–DW-272, DW-275, DW-276, DW-280, DW-281, DW-291, DW-293, DW-294, DW-298, DW-300, DW-302 (kontrole `tools/check-osk-netflix.ps1` i `check-netflix-dpad.ps1`: asercje, powtórzenia, niestały `keydown`). Kontrole tej grupy mogą być jednym wpisem „przegląd kontroli” z sweepu epiki.
- Decision (2026-11-25 (auto), Sofia, inception, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): podział na 19 wpisów w `tickets/tickets.toml`, więcej niż typowe 8–12, bo epika niesie 7 punktów Done when i 44 otwarte wpisy rejestru z właścicielem tej epiki. Lane wdrożenia: 1 → 2 → 3, 4, 5 → 6; lane wydania: 10 → 11 → 12 → 13 → 14; wpisy 7, 8, 9 i 15–18 są niezależne od lane'ów i idą wcześniej albo równolegle (nic nie stoi na wspólnym kodzie poza `ExitCode`).
- Decision (2026-11-25 (auto), Sofia): tracer bullet to wpis 1: `install.ps1` + minimalny `--supervise` + zadanie „at logon”, dziecko pokazuje ekran główny. Najcieńsza ścieżka przez wszystkie warstwy epiki (paczka, katalog wersji, Task Scheduler, supervisor, dziecko); backoff, handoff i rollback dochodzą w 2, 11 i 12. Najmniej pewna część to 11 i 12 (handoff przepina zadanie Task Scheduler, rollback po 3 nieudanych startach), dlatego mają `risk = "high"`.
- Decision (2026-11-25 (auto), Sofia): story „Wersjonowana instalacja, handoff i rollback” z inception 2026-10-18 jest podzielone na 1 (instalacja do katalogu wersji, rozszerzana tracerem), 11 (handoff, gotowość, `ApplyUpdate`) i 12 (rollback, sprzątanie); „Updater i przycisk aktualizacji na Home” na 13 (Updater, sha256, `update.repo`) i 14 (przycisk, jedno OK, `ApplyUpdate`). Powód: jeden wpis to jedna sesja agenta (Split, never shrink). Kolejność „Release workflow” (10) → wersjonowana instalacja (11, 12) → Updater (13, 14) z inception zostaje.
- Decision (2026-11-25 (auto), Sofia, Winston w 4ba52ad): wpis 3 to DW-318 obok `--supervise` (Done when 2), z dziennikiem `audio-muted.json`, sprzątaniem po oknie adopcji, odciszeniem przy nieobsłużonym wyjątku z budżetem 500 ms i poprawką luki w `tools/check-audio-tiles.ps1`; wpis 7 to DW-250, część (2): port OSK sprawdza właściciela okna i `GA_ROOT` przed każdym znakiem, pierwsze odrzucenie zamyka OSK z `targetLost` (AD-9, 2026-11-25). Oba są małymi wpisami poza głównymi punktami Done when, ale w tej epice z decyzji Winstona.
- Decision (2026-11-25 (auto), Sofia): zależność od `epic-moonlight-native` („adopcja żywego Moonlighta po restarcie”, `after` epiki) jest przypięta tylko do wpisu 5 (adopcja po restarcie supervisora); wpisy 2 i 7 jej nie mają, bo kod tamtej epiki jest zmergowany i nic w nich nie czeka na jej zamknięcie, a zależność od zamknięcia zablokowałaby `tickets.py next` na wpisach, które mogą iść od razu.
- Decision (2026-11-25 (auto), Sofia): wszystkie wpisy `hitl = false`; sprawdzenie wymagające sprzętu (restart Windows, fizyczny pilot, prawdziwy Moonlight i Plex, telewizor jako drugi ekran, prawdziwy GitHub Release, żywy Netflix po handoffie) jest w `verify` jako best-effort na bieżącej maszynie, a pełne na UM760 wchodzi do zbiorczego odbioru po inicjatywie (decyzja użytkownika z 2026-11-24, bez odbioru per epik).
- Decision (2026-11-25 (auto), Sofia): „przegląd kontroli” z Notes epiki (DW-225, DW-238, DW-270–DW-272, DW-275, DW-276, DW-280, DW-291, DW-293, DW-298, DW-302) to wpisy 17 i 18, nie sweep: kontrole to osobna praca z własnym `-SelfTest`, a sweep ma zakres tylko sprzątania. Wpis 19 (Refactor sweep) czeka na wszystkie pozostałe; zamykającego pakietu e2e nie ma, bo każdy wpis niesie własną kontrolę na żywo (`check-supervise.ps1`, `check-install.ps1`, `check-hotfix-driver.ps1`, `check-update.ps1`, `check-smoke.ps1`).
- Coverage rejestru (2026-11-25 (auto), Sofia): wszystkie 44 otwarte wpisy `deferred-work.md` z `owner: epic-deploy-resilience` mają wpis: DW-318 → 3; DW-250 → 7; DW-114, DW-115, DW-116, DW-175 → 4; DW-137, DW-190, DW-191, DW-192, DW-216 → 5; DW-203–DW-206 → 6; DW-121, DW-162, DW-208, DW-209 → 8; DW-207 → 9; DW-6, DW-244, DW-256, DW-294, DW-300 → 15; DW-235, DW-236, DW-246, DW-281 → 16; DW-225, DW-238, DW-271, DW-272, DW-275, DW-276, DW-280, DW-291, DW-293, DW-298, DW-302 → 17; DW-258, DW-270, DW-310, DW-311 → 18. Wpisy Deferred z Notes epiki: F18 (`update.repo`) → 13, `SingleInstance` (`mutexUnavailable`) i modal `MessageBox` → 2.
- Poza epiką (2026-11-25 (auto), Sofia): DW-257 (budżet widoczności okna OSK po zimnym starcie) ma właściciela Winstona (`owner: architecture`), to decyzja o zachowaniu produktu, nie o wpisie; wpis 16 jej nie dotyka. DW-308 (adopcja Moonlighta bez linii `stream`, bez okna) zostaje w `epic-moonlight-native` jako granica świadoma; wpis 2 z adopcją żywych aplikacji jej nie rozszerza. DW-319 i DW-320 (kopia sesji hosta i `Hwnd` pod `_gate`) mają `owner: epic-moonlight-native` i nie są przeniesione: to osobna decyzja zamykającego tamtą epikę.
- Uwaga dla wpisu 4 (2026-11-25 (auto), Sofia): `epic-moonlight-native` zapisało, że po budowie DW-175 pojawi się drugi `warn` (`appStateChanged` do `failed`) obok `commandFailed` (Notes tamtej epiki, 2026-11-24); wpis 4 aktualizuje listę dozwolonych `warn` kontroli i planów odbioru (m.in. `check-moonlight-host.ps1`), bo inaczej kontrole Moonlighta z wpisów 10.4 i 10.11 liczyłyby dokładnie jeden `warn`.
