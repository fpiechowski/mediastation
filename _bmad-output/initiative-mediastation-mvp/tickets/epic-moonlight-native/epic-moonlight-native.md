---
type: epic
title: "Moonlight & native apps"
parent: initiative-mediastation-mvp
covers: [CAP-10, CAP-5, CAP-9]
after: []
assignee: ""
risk: medium
---

# Moonlight & native apps

## Description

CAP-10: Moonlight i Plex (oraz inne aplikacje natywne) startują z kafelka i wracają do ekranu głównego, a sesja gry przeżywa Home. Epika dostarcza MoonlightHost (launch borderless z CLI, `quit` z limitem, adopcja przez `ProbeExisting`) i NativeAppHost (`Process.Start` z `apps.json`) oraz routing `app + moonlight/native` z polityką `back`. Z CAP-5 bierze produktowe powtórzenie checku audio przez kafelki, a z CAP-9 weryfikację OSK przez `TextSink` `foreground` nad Plexem i UI Moonlighta.

## Outcome

UM760 zostaje klientem Moonlight i uruchamia Plexa bez wychodzenia z MediaStation; sygnałem jest success CAP-10.

## Done when

1. Moonlight startuje borderless, bez przełączania trybu monitora; Back trafia do gry; Home chowa i wycisza Moonlighta, a sesja po powrocie żyje (AD-5, AD-8, AD-10).
2. „Zamknij” kończy `quit`, a po 30 s MediaStation zamyka klienta (AD-10).
3. Plex startuje z kafelka, a Back i Home wracają do ekranu głównego (AD-8, AD-11).
4. Na UM760 żywy Moonlight jest adoptowany po restarcie MediaStation, a po przełączeniu Netflix ↔ Moonlight kafelkami słychać tylko aplikację na pierwszym planie (CAP-5, AD-5, AD-10).
5. OSK działa nad Plexem i UI Moonlighta: na UM760 „Pamiętniki wampirów” w wyszukiwarce Plexa i adres hosta w UI Moonlighta wpisane samym pilotem, fokus systemowy zostaje w aplikacji, a log nie zawiera tekstu (CAP-9, AD-9).

## Boundaries

`Hosts/Moonlight`, `Hosts/Native`. Nie: D-pad w Plexie, kafelki per host i gra, HDR i przełączanie trybów obrazu, OSK w sesji streamu (Non-goals); okno OSK i `TextSink` (epic-osk).

## References

- parent — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, Capabilities CAP-10, CAP-5, CAP-9, Open Questions (OSK w aplikacjach natywnych)
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-5, AD-8, AD-9, AD-10, AD-11, AD-15
- research — _bmad-output/initiative-mediastation-mvp/research-browser-control-for-streaming-services/digests/spike-um760.md, claims S10, S11
- ux — _bmad-output/initiative-mediastation-mvp/ux-mediastation/EXPERIENCE.md, Interaction Primitives → OSK, Accessibility Floor

## Notes

- Open question: czy nakładka OSK działa nad pełnoekranowym Plexem i czy polskie znaki przez `SendInput` Unicode dochodzą do Plexa i UI Moonlighta. Rozstrzyga story „OSK w Plexie i UI Moonlighta”; bez nakładki rozwiązaniem jest tryb okna bez ramki z `apps.json` (AD-9).
- Decision: przy inception epika dostaje story „OSK w Plexie i UI Moonlighta” — przycisk Klawiatura otwiera OSK nad Plexem uruchomionym z kafelka i nad UI klienta Moonlight (lista hostów, dodanie hosta, PIN parowania), a znaki, w tym polskie warianty, trafiają do pola przez `TextSink` `foreground`; covers CAP-9, CAP-10; after: stories startu Plexa i Moonlighta; verify: na UM760 wpisanie „Pamiętniki wampirów” w wyszukiwarkę Plexa i adresu hosta w UI Moonlighta samym pilotem, fokus systemowy zostaje w aplikacji, log nie zawiera tekstu (2026-10-18).
- Decision: produktowe powtórzenie checku CAP-5 (przez kafelki, z prawdziwymi hostami) jest tutaj; epic-windows-audio sprawdza go na dev harness (2026-10-18).
- Waits on epic-osk because: wspólny kod polityki pointer w InputHub; okno OSK, `TextSink` `foreground` i obsługa Action `Keyboard`.
- Decision (2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): `epic-do-oceny` wyjęta z MVP (decyzja użytkownika 2026-11-15), więc epika nie czeka na nią; skreślone „Waits on epic-do-oceny”. Wspólne rozszerzenia Orchestratora, które miała dać, ta epika robi sama, jeśli ich potrzebuje.
- Waits on epic-netflix-dpad because: ścieżka pauzy Netflixa w checku audio.
- Deferred: `exe`, `host` i `app` w `apps.json` mogą być puste albo z samych spacji. Źródło: F18 w retro epic-foundation-contracts (`_bmad-output/initiative-mediastation-mvp/tickets/epic-foundation-contracts/epic-foundation-contracts-retrospective.md`). Warunek: story MoonlightHost albo NativeAppHost, która pierwsza startuje proces z tych pól (2026-10-20).
- Deferred (2026-11-24 (auto), Sofia, zamknięcie epic-osk, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), zamknięcie epic-osk): przy refinementie tej epiki rozstrzygnąć wpisy rejestru przeniesione z epic-osk: DW-301 (jeden właściciel, R5-A4: test Notatnika `ForegroundTextSinkNotepadTests.A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order` pada na UM760 także na `master`; diagnoza przed pracą nad `foreground` w Plexie, bo wada kolejności znaków w serii `SendInput` byłaby wadą produktu; kategoria `LiveDesktop` poza `merge_checks`), DW-247, DW-248, DW-250, DW-251 (`foreground` `TextSink`: seria `SendInput`, VK_PACKET w Plexie i UI Moonlighta, brak wiedzy o polu), DW-266 i DW-40 (host `moonlight`, kafelek bez hosta, kilka monitorów i TV), DW-282 (wiązanie typów z hostem w `CompositionRoot`). DW-249 (kolejka bez `showId`) ma właściciela Winstona i dotyczy tej epiki przy zmianie portu `IForegroundTextSink`. Klawiatura nad prawdziwym klientem Moonlight (DW-247, DW-248) jest tu, nie w epic-osk.
- Decision (2026-11-24 (auto), Sofia, inception, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): epika pocięta na 12 wpisów (`tickets/tickets.toml`), wszystkie `hitl = false`; kontrole wymagające prawdziwego sprzętu, hosta strumienia albo Plexa idą do `verify` jako best-effort na bieżącej maszynie (stand-in: `notepad.exe`, okno `SDL_app`) i do odbioru na UM760. Epika nie ma Requirements; `covers` wpisów używa CAP-ów epiki, a numery Done when są cytowane w `verify`. Refinement pominięty: Done when jest szczegółowe, a niewiadome idą do spike'a 8 i story 10.
- Decision (2026-11-24 (auto), Sofia): tracer bullet = wpis 1 (Plex startuje przez `NativeAppHost`, `HostSelection` i walidacja `apps.json`), najcieńsza ścieżka przez rejestr, host, wybór okna i zamknięcie. Najmniej pewna część to wpis 3 (`MoonlightHost`, okno `SDL_app`, DW-47) i idzie zaraz po lane natywnym; `ProbeExisting` Moonlighta (7) i audio przez kafelki (11) czekają na niego. Lane OSK (8 → 9 → 10) jest niezależny od hostów aż do 10, a spike 8 (DW-301) idzie przed pracą nad `foreground` w Plexie, jak zapisano wyżej.
- Decision (2026-11-24 (auto), Sofia): zamykającego zestawu e2e nie dokładam (spec nie ma planu testów epiki, a kontrole `tools/check-*` są częścią wpisów 5, 7 i 11); wpis 12 „Refactor sweep” czeka na wszystkie pozostałe. Backlog `story-moonlight-production-picks-sdl-window` (DW-47) i `bug-netflix-moonlight-start-without-host` są wchłonięte przez wpisy 3 i 4; po zbudowaniu 3 i 4 Sofia je zamyka jako zdublowane.
- Decision (2026-11-24 (auto), Sofia): DW-249 (`showId` w pozycjach kolejki `ForegroundTextSink`) zostaje u Winstona: zmiana kształtu portu `IForegroundTextSink` wymaga jego decyzji przed budową. Wpis 9 jej nie robi; jeśli spike 8 pokaże, że DW-250 bez niej się nie domknie, wpis 9 kończy się `Status: blocked` z pytaniem do Winstona. DW-282 (wiązanie typów z hostem) trafia do wpisu 3, DW-266 do 4 i 6, DW-40 (monitory i TV) do 5 jako best-effort na jednym monitorze, a TV zostaje w odbiorze.
- Decision (2026-11-24 (auto), Sofia): rozstrzygnięcie AD-10 o hoście, który jest, ale nie ma czego uruchomić (nie zainstalowany klient Moonlight, nieosiągalny host strumienia), należy do wpisu 4: `Failed` z jednym `warn` po `CommandFailed`, wyjście przez AppMenu, bez nowego stanu; wpis zapisze je tu jako `(auto)`, bez nowego AD.
- Decision (2026-11-24 (auto), Plan 10.4, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): rozstrzygnięcie AD-10 o hoście `moonlight`, który jest, ale nie ma czego uruchomić. Nie ma nowego stanu ani `Unavailable`. Brak klienta (`moonlightExe` z `settings.json` albo domyślna instalacja bez pliku) daje `CommandFailed` hosta z nowym kodem `ClientNotFound`, a nieosiągalny host strumienia daje `WindowNotFound`, gdy czekanie na okno `SDL_app` kończy się przed terminem `Starting` (`startingTimeout` − 2 s, najwyżej 20 s). Potem jest `Failed` z jednym `warn`. Tym `warn` jest `commandFailed` pętli, a wpis hosta `moonlightStartFailed` schodzi na `info` z diagnostyką. Wyjście jest przez AppMenu: Zamknij daje `NotRunning` po potwierdzeniu hosta, w kilka sekund, nie po `stoppingTimeout`. Po budowie DW-175 (epic-deploy-resilience) dojdzie drugi `warn` (`appStateChanged` do `failed`), zgodnie z AD-14.
- Decision (2026-11-24 (auto), Sofia, DW-309, ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series)): Done when 2 („Zamknij kończy `quit`”) nie jest spełnione na prawdziwym kliencie: `quit` i klient `stream` żyją do limitu 30 s, potem `WM_CLOSE` (DW-309), a M1 jest czerwone. Nie zostawiamy tego odbiorowi użytkownika; wpis 13 „Zamknij kończy prawdziwego klienta Moonlight przez quit bez czekania na limit 30 s (DW-309)” (`after` = [6, 7], przed wpisem 12, który czeka też na 13) robi diagnozę i poprawkę, a jego `verify` to M1 zielone na żywym hoście, gdy odpowiada. DW-307 wchodzi do 13 tylko w zakresie pierwszego planu po Zamknij. DW-308 (granica adopcji, low) zostaje otwarte bez wpisu: świadome zachowanie, wpisane w Deferred; wraca, gdy odbiór pokaże klienta z GUI.
