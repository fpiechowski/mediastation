---
epic: epic-osk
date: 2026-11-15
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-osk

Dokument ma pięć rund. **Runda 5** (2026-11-15, remediacja po drugim odbiorze UM760 „not accepted”, wpisy 8.21–8.25, `master` `322cec2`) jest na górze i jest obowiązującym stanem: jej werdykt jest werdyktem z frontmattera, a jej lista odbioru zastępuje listy rund 1–4. **Runda 4** (2026-11-15, remediacja R3-R1 = wpis 8.20, `master` `745eb05`, commit `f52eba1`, werdykt `accepted-with-open-items`) zostaje niżej bez zmian treści jako zapis. **Runda 3** (2026-11-15, remediacja po odbiorze UM760 „not accepted”, wpisy 8.14–8.19, `master` `b77f978`, commit `04f967f`, werdykt `rejected` z powodu R3-F17) zostaje niżej bez zmian treści jako zapis; **runda 2** (2026-11-14, remediacja 8.13, `a2c4bf0`, commit `0327e14`, werdykt `accepted-with-open-items`) i **runda 1** (2026-11-14, wpisy 8.1–8.12, `efc2264`, commit `9b27145`, werdykt `rejected` z powodu F25) zostają niżej bez zmian treści jako zapis.

Skróty jak w rundzie 1; dodatkowo **P8.13** = `tickets/bug-z-logu-aplikacji-da-sie-odtworzyc-tekst-wpisany-d-padem-w-os-plan.md`, **ODB** = `epic-osk-um760-acceptance.md` (odbiór 2026-11-14, `c9f89b5`), **BM** = `build-metrics.jsonl`, a plany rundy 3: **P8.19** = `tickets/bug-kontrole-odbioru-padaja-check-osk-netflix-ps1-krok-4-4-px-i-plan.md`, **P8.18** = `tickets/bug-klik-albo-ok-pilota-w-zaokraglonym-rogu-okna-osk-zamyka-klaw-plan.md`, **P8.15** = `tickets/story-po-zamknieciu-osk-kursor-nie-uruchamia-podgladu-pod-soba-plan.md`, **P8.16** = `tickets/story-dugi-klik-myszy-otwiera-warianty-a-przytrzymane-usun-kasuje-plan.md`, **P8.14** = `tickets/story-klawisze-osk-maja-ksztat-poziomej-kapsuy-nie-elipsy-plan.md`, **P8.17** = `tickets/bug-kafelek-bez-hosta-moonlight-pc-konczy-sie-warn-i-unexpected-plan.md`; runda 4: **P8.20** = `tickets/bug-pierwszy-klik-po-ponownym-otwarciu-osk-przechodzi-do-strony-plan.md`, **W8.20** = plik wpisu bez `-plan`; runda 5: **ODB2** = `epic-osk-um760-acceptance-2.md` (drugi odbiór, `7c4f632`), **P8.21** = `tickets/bug-back-pilota-przy-otwartej-klawiaturze-w-netflixie-zamyka-klawiat-plan.md`, **P8.22** = `tickets/bug-kursor-w-dolnych-rogach-okna-klawiatury-poza-zaokraglonym-region-plan.md`, **P8.23** = `tickets/story-otwarcie-klawiatury-nie-przesuwa-kursora-a-zamkniecie-nie-odsuwa-plan.md`, **P8.24** = `tickets/bug-home-przy-otwartej-klawiaturze-zostawia-kursor-w-oknie-klawiatur-plan.md`, **P8.25** = `tickets/story-przycisk-klawiatura-otwiera-i-zamyka-klawiature-zawsze-takze-bez-plan.md`, **DWR** = `../../deferred-work.md`, **ARCH** = `architecture-mediastation/architecture-mediastation.md`, **EXP** = `ux-mediastation/EXPERIENCE.md`, **SPEC** = `initiative-mediastation-mvp.md`.

# Runda 5: remediacja po drugim odbiorze UM760, wpisy 8.21–8.25 (2026-11-15)

Retro bez nadzoru (`bmad-retrospective -H`), krótka aktualizacja, ran on UM760 (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; komenda z AGENTS.md, 2026-11-15). Uruchomione tu: `tickets.py status`, git (`log`, `diff`, `show`), `git_evidence.py` na zakresie `7c4f632..322cec2`, `build_metrics.py summary`; odczyt ODB2, pięciu planów i wpisów, DWR (DW-263, DW-265, DW-276, DW-277, DW-284–DW-301), ARCH (AD-6, AD-8, AD-9), EXP, SPEC (R9 inicjatywy), `_bmad/custom/fp-orchestrator.toml` i `c77dc01`. Trzech subagentów tej sesji czytało plany 8.21–8.22, 8.23–8.25 (z transkryptami sesji E2E w `~/.claude/projects`) i spójność dokumentów; to, na czym stoją ustalenia niżej, sprawdziłem u źródła. Żywych przebiegów, kontroli, Netflixa, aplikacji ani `dotnet test` nie uruchamiałem (brief, „Limity”).

## R5 Podsumowanie epiki

25 wpisów, wszystkie `status done`, `state done` (`tickets.py status`, `counts` 25/25); `pending_tickets` puste, żaden wpis na `built`. Nowe są wpisy 8.21–8.25 z `742907b` (Sofia, po werdykcie użytkownika „not accepted” w ODB2: B11 DW-285, B14 DW-286, B23 DW-288, B32 DW-289, zastrzeżenie DW-287), zbudowane jednym torem 21 → 22 → 23 → 24 → 25.

| Ref | Zakres (od bazy) | Kod +/− | Scalenie / done | E2E (HEAD, wynik) | Niezależny przegląd |
|---|---|---|---|---|---|
| 8.21 | `742907b..048c09e` | src +94/−24 (4), tests +585/−4, tools +146/−10 | `7e22d35` / `048c09e` | #1 `311e317` could-not-run (osierocony Edge), #2 `f1a6267` pass (na skanie z wadą), #3 `6ab9bb7` fail (krok 14 D-pada 10,04 s), #4 `21bdb22` (kod = `6ab9bb7`) pass | tak, flaga z Finalize (2 × `medium`), 16 łatek w `6ab9bb7` |
| 8.22 | `048c09e..b81603b` | src +137/−10 (3), tests +570/−3, tools +171/−31 | `38c2b8e` / `b81603b` | #1 `2f32878` fail (krok 6c: wada kontroli), #2 `1f29364` pass | nie (`false`) |
| 8.23 | `b81603b..3c62752` | src +77/−359 (5), tests +366/−804, tools +268/−62, web/page +373/−30 | `74f9458` / `3c62752` | #1 `b2a2c3f` fail (krok 7: wady kontroli) i „stopped”, #2 `3e87882` pass, w tym jedyny `check-netflix-pause.ps1` | tak, ale flagę ustawił plan z Notes Sofii (R5-F11); łatki tylko testów `76ddbba` |
| 8.24 | `3c62752..6d0f7c3` | brak kodu | — / `6d0f7c3` | dowód z E2E 8.23 #2 | — |
| 8.25 | `6d0f7c3..322cec2` (koniec: HEAD, wywnioskowany; w zakresie też `c77dc01`, zmiana procesu) | src +295/−78 (20), tests +1127/−69, tools +193/−11, web/shell +110/−25 | `79bcbc4` / `9419fd5` | #1 `083f678` pass | nie (`false`, 1 × `medium`) |

Cała runda `7c4f632..322cec2` (`git_evidence.py`): 46 commitów, 4 scalenia, wszystkie zmierzone; src +598/−466 (27 plików), tests +2626/−858, tools +764/−100, web +483/−55. Największy ruch: `ClipCursorGate.cs` +108/−243 (8.23 usunęło odsunięcie, przywrócenie i odroczenie z 8.15 i 8.20), `Orchestrator.Osk.cs` +103/−46 (8.21, 8.25), `PointerInput.cs` +63/−81. Kod produktu, na którym biegło ostatnie E2E (8.25, `083f678`), równa się `master` (`git diff 083f678 322cec2 -- src tests tools web` pusty). Zmiany procesu w rundzie: `12a72b8` (Orchestrator: kierowanie DW do dowolnego skilla) i `c77dc01` (wyzwalacz przeglądu, R5-F11).

Inwentarz: ODB2 (wyniki B1–B43, werdykt użytkownika dosłownie, notatka o błędzie agenta w B32), Notes epiki (`742907b`, Correction `c77dc01`), pięć planów i wpisów, BM (wiersze 8.21, 8.22, 8.23, 8.25; 8.24 bez budowy), DWR, ARCH, EXP, SPEC, transkrypty sesji E2E 8.23 (`6d63f537…`) i 8.25 (`a16beecd…`) w `~/.claude/projects`. Brak: wyjścia kontroli scalenia z nazwą testu poza DW-301; zapisu decyzji Build leada o próbie 1 E2E 8.23 w repo (jest tylko w transkrypcie).

## R5 Ustalenia

Dyspozycje jak w rundzie 1: **teraz**, **odbiór**, **odroczyć** (z właścicielem), **przyjąć**.

### Czy 8.21–8.25 zamykają DW-285–DW-289

- **R5-F1. 8.21 (DW-285) nie zmienia zachowania, tylko daje dowód do następnego odbioru; DW-285 zostaje `open`.** Plan odrzucił hipotezy (b) dwie Action z jednego naciśnięcia i (c) wyścig `source=remote`, bo wiersz 20867 logu z B11 to jedna Action `{"kind":"home","phase":"press","source":"remote"}` o 10:55:08.450Z (P8.21 :34, :237; DWR DW-285 Update 8.21). Zostaje (a): pilot wysłał AC Home, a produkt zrobił to, co R6 każe przy Home. Nie wiadomo, czy użytkownik nacisnął Home, czy przycisk Back pilota wysłał Home. Brief mówi „tylko pole `action` w `oskClosed` + test”. Co do zachowania to prawda, ale zakres jest szerszy:
  - w `src/` są też szwy `InputHub`/`RawInputReader` do testu i wczesny `return` w `ArmTimer` przy `_window.IsNull` (P8.21 :157, odchylenie od Code Map);
  - w `tools/` jest nowy skan „bez shella po Back” (`Get-ShellAfterOskClose`) w obu kontrolach.

  Ten sam Update prostuje błąd odczytu z ODB2 B11: zdanie „w trybie `osk` wpis `action` nie powstaje, więc log nie nazywa klawisza” jest fałszywe dla Home i `Keyboard` (AD-13 zostawia je w logu). *Odbiór* (pozycja 4 listy). Przegląd dał DW-291–DW-293 (kontrole, Winston) i DW-290 (podwójny Back, Winston).
- **R5-F2. 8.22 (DW-288): clip zwężony o wcięcie narożnika `d` (13 px przy 200% na UM760), `ClickGate` i reguła „Narożniki” bez zmian.** Test okna `OskWindowCornerHoverTests` padał na stanie bez zmiany (336 pikseli), a mutacja `CornerInset = 0` go zwraca (DWR DW-288 Update 8.22). E2E #1 złapało wadę kontroli (krok 6c porównywał clip z pełnym prostokątem okna). Przegląd dev (27 ustaleń) jej nie widział; poprawił ją Dev #2 w `1f29364`, a #2 przeszło na końcowym kodzie. DW-288 zostaje `open` do odbioru. Od 8.23 rogi sprawdza się na clipie zaczepionym. E2E 8.23 #2 ma wcięcie 13, cztery rogi `on the keyboard`, `page moves 0` i `previewBranchLive` true (P8.23 :428–452). *Odbiór* (pozycja 7).
- **R5-F3. 8.23 (DW-287): produkt nie rusza kursora, a 8.15 i 8.20 w części kursora są usunięte, nie wyłączone.** Mechanizm (AD-8 „Kursor stoi tam, gdzie go zostawiono”, `ARCH:360–365`, Winston `7c04ee0`):
  - brak `SetCursorPos`;
  - clip zaczepia dopiero, gdy punkt kursora leży w zwężonym prostokącie (`pt` w hooku, `GetCursorPos` poza nim);
  - bramka kliku to prostokąt okna także przed zaczepem, więc klik poza oknem jest połykany (R5, R6);
  - podgląd blokuje strona drugim arkuszem `:not(:root) { pointer-events: none !important; }` przy ukrytym kursorze i przez całe `osk{active:true}`.

  Z `src/` zniknęły `_parkedAt`, `_cameFrom`, `_deferredGate`, `RestoreStillDue`, `PointerPark`, `CursorSyncTimerId` i `SetCursorPos` (P8.23 :259–260; `ARCH:362`). Test-strażnik `PointerInputTests.cs:466` pilnuje braku `SetCursorPos`. Skutki dla starszych pozycji:
  - R4-F2, R4-F3 i R4-A3 (żywy dowód gałęzi odroczenia) są bezprzedmiotowe;
  - DW-263 jest `closed` z Update 8.23;
  - DW-277 dostał Update „nieaktualne”, ale ma dalej `status: open` (DWR :2808–2810);
  - DW-284 ma dalej sens (`ARCH:364`: bez ważnego prostokąta nic nie jest połykane), choć jego `reason` odwołuje się do „poprawki 8.20 w odroczeniu”, której już nie ma (DWR :2871);
  - DW-276 nie dostał Update i nadal mierzy przywrócenie kursora, którego nie ma.

  Kontrola pauzy biegła raz, w E2E #2, z decyzją użytkownika, i przeszła (`netflix-pause-evidence-20261115-174456`). To zgodne z L2, bo 8.23 zmienia `web/page`. *Odbiór* (pozycja 6); porządki rejestru: R5-A1.
- **R5-F4. 8.24 (DW-289) zamknięte bez zmiany kodu, na dowodzie z E2E 8.23 #2: to wystarcza.** Rekordy `cursor-still-home-1/2/3` mają drift 0 po każdym Home (P8.24 :11; P8.23 :441). Home zachowuje się więc jak „Gotowe” i Back, bo żadne zamknięcie nie rusza kursora. Luki:
  - kryterium 3 wpisu wymienia też zamknięcie przez `Keyboard`, którego nie było na żywo (P8.23 :450, pokrywa `dotnet test`);
  - Home ze źródłem `remote` też nie było na żywo (P8.24 :12).

  DW-289 ma Update „rozstrzygnięte”, ale `status: open` (DWR :2923–2924). *Odbiór* (pozycja 8); status: R5-A1.
- **R5-F5. 8.25 (DW-286, R8): `Keyboard` otwiera i zamyka OSK zawsze, a zakres jest jawnie wycięty o DW-299.** Bez pola OSK dostaje cel `none` i wskazówkę `osk-hint`, a znaki nie idą do żadnego `TextSink`. Późne pole daje `SetOskTarget` i `oskFieldGained` bez zamknięcia. DW-227 zamyka tylko OSK z polem. Nad ekranem głównym snapshot niesie `shellOsk` (P8.25 Auto Run Result; DWR DW-286 Update Amelii). `web/page` bez zmian, sprawdziłem: `git diff --stat 6d0f7c3 322cec2 -- web/page` jest pusty, zmienił się tylko `web/shell`. Dwie rzeczy z EXPERIENCE Sally przeszły do DW-299 (Sofia, po zgodzie użytkownika na przebieg kontroli pauzy):
  - oddanie fokusu polu `search`;
  - fokus po zamknięciu bez pola nad Netflixem (ring na pierwszym wyniku, pamięć klikniętej karty modalu ginie).

  Odstępstwo jest zapisane jako stan przejściowy w AD-8 (`ARCH:405`, „Kierunek strony, poza 8.25” `:407`), w `tickets.toml:314` i w ogólnej regule cięcia EXP:263. Trzy zdania EXPERIENCE opisują jednak zachowanie docelowe jako obecne i nie odsyłają do DW-299 (EXP:250, :259, :261; R5-F6). E2E #1 przeszło (AC 5–9) na `083f678`, a kod tego przebiegu równa się `master`. *Odbiór* (pozycja 5); uzgodnienie: R5-A2.

### Zmiany wymagań i spójność dokumentów

- **R5-F6. R8 i R14 przepisała Sofia na prośbę użytkownika, a Winston i Sally zapisali, jak je spełnić. Tekst epiki i specu nie nadążył.**

  Co jest spójne:
  - AD-8 „Kursor stoi tam, gdzie go zostawiono”, AD-6 („ukryty kursor nie najeżdża strony”, `ARCH:196`) i AD-9 („Clip nie przesuwa kursora”, `ARCH:446`) zgadzają się z EXP → Pointer (DW-297 `done`, Sally);
  - AD-8 „Klawiatura bez pola” zgadza się z EXP „Klawiatura bez pola” w sześciu punktach: tekst nigdzie, wskazówka, późne pole, ekran główny, DW-227 tylko z polem, `moonlight`/`native`.

  Co jest niespójne albo nieaktualne:
  - **R5 i Done when 3** („kursor jest ograniczony do okna OSK”, „kursor nie wychodzi poza okno OSK”, `epic-osk.md:30`, `:64`) przeczą AD-8. Kursor stojący przy otwarciu poza oknem „zostaje, gdzie jest, aż użytkownik wprowadzi go do okna” (`ARCH:363`). Winston rozstrzygnął, że „R5 zostaje jako zaczep” (`ARCH:367`, `.memlog.md:303`), ale wymaganie nie dostało nowego brzmienia. Gotowe brzmienie jest w EXP:240: „Od wejścia kursor nie wychodzi z okna aż do zamknięcia OSK (R5)”.
  - **R14** kończy się zdaniem „Jak to osiągnąć (R5: …, odsunięcie z 8.15) rozstrzyga Winston (wpis 23)”, a **R8** zdaniem „do tego zapisu obowiązuje dotychczasowa tabela AD-8” (`epic-osk.md:39`, `:33`). Oba są już rozstrzygnięte. To samo dotyczy `Open` z Notes `:144`.
  - **`ARCH:349`**: „niepuste `clipHwnd` ogranicza kursor do prostokąta tego okna” bez warunku zaczepu. To drobne, ale zapisane jako obecna reguła.
  - **SPEC R9 inicjatywy**:
    - `:105` „Kursor nie wychodzi poza okno OSK.”;
    - `:108` przycisk Klawiatura tylko nad Plexem i UI Moonlighta, bez Netflixa bez pola, ekranu głównego i zamykania;
    - `:101` „w Netflixie OSK otwiera się sama …, a wszędzie indziej przyciskiem” sugeruje, że w Netflixie przycisk nie działa;
    - `:109` „W MVP takich pól nie ma” można uzupełnić o OSK bez pola nad shellem.

    Korektę zgłosiła już Sofia (Notes `:142`); spec nie był edytowany od `58d7a65`.
  - **EXP:250, :259, :261**: stan przejściowy 8.25 bez odnośnika do DW-299 (R5-F5). EXP nie opisuje też przypadku nieznanego `hwnd` (`none` ze wskazówką, `ARCH:401`) ani zamknięcia OSK nad ekranem głównym przy `Starting` → `Foreground` (`ARCH:388`).

  **Co z reguł 8.15 i 8.20 jest nieaktualne:** odsunięcie kursora w lewy górny róg (+2 px) po zamknięciu, przywrócenie przy ponownym otwarciu, `_parkedAt` bez wygasania, odroczenie do 100 ms z prostokątem bramki (8.20), DW-263 (zamknięty), DW-277 (do zamknięcia jako nieaktualny), DW-276 (do Update albo zamknięcia) i decyzje `(auto)` planów 8.15 i 8.20 z listy D1 w ODB2 (ODB2 :25, :27). W AD-8, EXP i DESIGN te reguły nie stoją już jako obecne (`ARCH:360` wprost: „odsunięcie w róg (8.15), przywrócenie i odroczenie clipu (8.20) zastąpiła ta zasada”).

  Dalej obowiązują z 8.18 i 8.20: połykanie kliku poza oknem i w rogu poza regionem („Narożniki”, `ARCH:356`), bramka kliku pierwszego kliku po ponownym otwarciu (teraz bramka bez zaczepu) i DW-284. Jedyny świadomy ruch kursora w `osk` to zaczepiony clip, który maleje z oknem (`ARCH:363`, DW-300). To łagodne napięcie z dosłownym R14 „kursor nie zmienia położenia”, przyjęte w AD-9.

  *Uzgodnienie przez Sofię* (R5-A1), Sally (R5-A2), Winston (R5-A3). Nie blokuje werdyktu, bo zachowanie produktu odpowiada AD-8 i EXP.

### Proces

- **R5-F7. (a) Odrzucenie narzędzia wzięte za „stop użytkownika” w sesjach E2E.** Źródła:
  - **8.23 #1** (transkrypt `6d63f537…`, 17:13:31): `Read` pliku wyjścia dostał „The user doesn't want to take this action right now”. Handoff dał `Status: stopped by the user`, a hook `/goal` zablokował zakończenie 9 razy, zanim sesja zakończyła turę. Ticket lead rozstrzygnął o 17:15:10: „odrzucony został odczyt narzędzia”. W repo zostały tylko `0376a62` „(E2E stopped)” i opis próby w Dev #2 (P8.23 :282); plan nie ma sekcji „Attempt 1” w `## E2E checks`.
  - **8.25 #1** (transkrypt `a16beecd…`): dwie odmowy PowerShell (19:27:44, 19:33:55), a między nimi sesja i tak uruchomiła `check-netflix-dpad`. Handoff dał `stopped by the user` ze zdaniem, że „nie widzi własnego polecenia, które uruchomiło ten check”. Ticket lead wznowił ją w tej samej sesji.
  - **8.21**: wystąpienie zna tylko brief Orchestratora. W P8.21 i BM nie ma śladu, a transkrypt tej próby nie był czytany.

  Przegląd 8.23 dostał jedną odmowę i pracował dalej, więc problem dotyczy reguły stopu w briefie E2E, nie modelu. Koszt był mały, bo za każdym razem rozstrzygał Ticket lead, ale za każdym razem był ryzykiem fałszywego `stopped by the user` w Orchestratorze. *Odroczyć* (Smithy: R5-A5).
- **R5-F8. (b) Osierocony Edge z profilem `netflix` po odbiorze zablokował E2E 8.21 #1** („`msedge.exe` PID 54464 … `profiles\netflix --remote-debugging-port=9224` … proces rodzica (PID 30652) już nie istnieje”, P8.21 :289; przegląd: PID 30652 to proces aplikacji z B11, P8.21 :392). Kosztowało to jedną próbę, 1,2 min i 0,43 USD (BM). Od 8.23 przygotowanie E2E zapisuje sprawdzenie sieroty (P8.23 :428, P8.25 Verification, „Edge z profilem `netflix` bez `MediaStation.exe` to sierota: sprawdzić, zamknąć, zapisać”). Sesja odbioru takiego kroku na końcu nie ma. *Odroczyć* (Smithy: `fp-acceptance`, R5-A6 (2)).
- **R5-F9. (c) Dwa błędy odbioru po stronie agenta.**
  1. **B32**: agent pominął `OPEN`, a jego zapasowe „OK na polu” trafiło w kartę wyników. Otworzyło okno tytułu „Jaat” i odtwarzanie (`pagePlayback` `playing` → `paused`, 33,08 s, 11:29:51Z). Konto dostało wpis oglądania, co jest odstępstwem od zgody P0.6 (a), powiedzianym użytkownikowi (ODB2, notatka pod tabelą). Usunięcie pozycji z „Viewing activity” to decyzja użytkownika, nie agenta.
  2. **Formularze odbioru**: przenosiły Nimbalyst na wierzch i zamykały klawiaturę. Użytkownik nie miał drugiego ekranu ani telefonu (ODB2 P0.5, wynik P0), choć plan zakładał rozmowę poza oknem UM760 (ODB2 „Pokaz”). Skutek w wierszach nie jest policzony. ODB2 nie notuje, które zamknięcia OSK spowodował formularz; brief Orchestratora to podaje, a w ODB2 jest tylko brak kanału.

  *Odroczyć* (Smithy: `fp-acceptance`, R5-A6 (1), (3)); konto: Open.
- **R5-F10. (d) Test z prawdziwym Notatnikiem (DW-301) przestał być „rzadki”: pada powtarzalnie na UM760.**

  | Kiedy | Wynik | Źródło |
  |---|---|---|
  | Scalenie 8.25, cały `dotnet test` | 3926 z 3930, 1 porażka | DWR :3031 |
  | Trzy pełne powtórzenia | 1 zielone, 2 z tą samą porażką; razem 3 czerwone na 4 przebiegi | DWR :3031 |
  | Grupa `ForegroundTextSinkNotepadTests`, gałąź i `master`, po 3 przebiegi | każdy z 1 porażką i 4 sukcesami; w grupie 6 na 6 | DWR :3031 |
  | Dev 8.25 | 3930/3930 | P8.25 |
  | 8.23 | 3876 i 3877 zielone | P8.23 |

  Wcześniej był jeden czerwony test na 3841 przy 8.20, bez nazwy (R4-F4). Wcześniejsze wystąpienia: R2-F6 i R3-F13. Nazwa testu (`A_burst_of_keys_queued_without_waiting_reaches_a_real_notepad_in_order`) jest dziś w DWR, bo plan 8.25 kazał ją zapisać („Gdy test pada przy scalaniu: nazwa testu i 3 powtórzenia”, P8.25 Verification). To częściowe wykonanie R4-A2, bez zmiany `merge_checks` (dalej gołe `dotnet test`, `_bmad/custom/fp-orchestrator.toml:8`).

  Dlaczego to ważne:
  - Done when 7 („sprawdzone na Notatniku, którego uruchamia sam test”) stoi na tym teście. Kryterium było wykazane (zielone pełne przebiegi do dev 8.25), ale na dziś test na UM760 jest częściej czerwony niż zielony, z przyczyną nieznaną („fokus okna, wersja Notatnika”, DWR :3031);
  - właściciel w DWR to „bmad-build (stabilizacja testu) albo odbiór UM760”, czyli dwóch kandydatów i żadnej propozycji;
  - propozycja z rundy 1 (A3: test Notatnika jako kategoria opt-in, wykluczona z domyślnego `dotnet test` i z `merge_checks`) nie wylądowała.

  Testu nie uruchamiałem (brief). *Odroczyć*: R5-A4 (właściciel i propozycja). Nie blokuje werdyktu: ODB2 B43 zostawia Notatnik poza pokazem, zmiana 8.25 nie dotyka `ForegroundTextSink`, a test pada także na `master`. Gdyby diagnoza wskazała produkt (kolejność znaków w serii `SendInput`), to jest defekt dla epic-moonlight-native (Plex, UI Moonlighta).
- **R5-F11. (e) Niezależny przegląd tylko przy `followup_review_recommended: true` (decyzja użytkownika 2026-11-15): reguła zadziałała. Jedyny przegląd wbrew niej dał mało, a wady kontroli łapało głównie E2E.**

  | Wpis | Flaga i skąd | Przegląd | Co znalazł | Koszt |
  |---|---|---|---|---|
  | 8.21 | `true` z Finalize dev (2 × `medium` załatane, P8.21 :272) | tak | Realną wadę kontroli: skan „bez shella po Back” nie widział `appStateChanged`, bo pętla pisze go przed `oskClosed`, więc wada typu B11 przeszłaby kontrolę (P8.21 :356). 16 łatek w `6ab9bb7`, E2E #3 i #4 na tym kodzie. | 7,86 USD |
  | 8.22 | `false` | nie | Wadę kontroli 6c złapało E2E #1, nie przegląd dev | — |
  | 8.23 | `true`, ale ustawił ją plan „zgodnie z decyzją Sofii z Notes ticketu (A14)” (P8.23 :356, :405, :416), wbrew decyzji użytkownika | tak | 2 łatki samych testów (`76ddbba`), 5 DW odroczonych (DW-294–DW-298, w tym DW-298 o asercjach kontroli i DW-295 o kółku myszy). Obie realne wady kontroli 8.23 (rogi bez zaczepu, `preview-control` po 1 px) znalazło E2E #1. | 6,99 USD |
  | 8.25 | `false` (1 × `medium`) | nie | — | — |

  Zdanie briefu „przeglądy 8.21 i 8.23 znalazły realne błędy kontroli” jest prawdziwe dla 8.21. Dla 8.23 dotyczy tylko odroczonego DW-298.

  Lukę zamyka `c77dc01` (19:28, po przeglądzie 8.23):
  - flagę ustawia tylko Finalize;
  - flaga z planu bez załatanych ustaleń liczy się jak `false`;
  - Build lead nie podaje wymagania przeglądu jako decyzji użytkownika;
  - Correction w Notes epiki (`epic-osk.md:111`).

  *Przyjąć*; R3-F10 (pytanie o regułę) jest rozstrzygnięte decyzją użytkownika.
- **R5-F12. L1 wraca szósty raz.** Frontmatter `deferred` P8.21 wymienia tylko DW-290, bez DW-291–DW-293 z przeglądu. P8.22, P8.23 i P8.25 mają `deferred: []`, a obok powstały DW-294–DW-298 (przegląd 8.23) oraz DW-299, DW-300 i DW-301. *L1 i A16 bez zmian, z tym dowodem.*
- **R5-F13. DW-156 (krok 14 D-pada) wrócił w E2E 8.21 #3** (`watch-keys-held: 10.04 s … expected within 10`, P8.21 :327). #4 przeszło z 9,35 s. Plan nie nazwał DW, a DW-156 nie dostał Update. To drugi raz po R4-F6. *Odroczyć* (Sofia, R5-A1).
- **R5-F14. Drobne:**
  - P8.21 #1 „13:25–13:35 (czas lokalny)” nie pokrywa się z BM (12:24:40–12:25:52Z);
  - P8.22 #1 i #2 podają czas UTC bez strefy albo jako „zegar maszyny” (trzeci raz po R3-F16 i R4-F7);
  - P8.23 i P8.25 opisują strefy poprawnie.

  *Przyjąć.*

### Metryki (BM, `build_metrics.py summary`)

| Wpis | USD (równoważnik API) | Ściana | Aktywnie | Limit 5 h | Etapy |
|---|---|---|---|---|---|
| 8.21 | 22,91 | 88,0 min | 84,9 min | 17 pp | plan 7,47 (Opus), dev 4,99, review 7,86 (Opus), E2E 4 × ok. 0,45 |
| 8.22 | 12,51 | 58,1 min | 58,1 min | 19 pp | plan 3,80, dev 5,42 + 1,93, E2E 2 × 0,40 |
| 8.23 | 28,78 | 103,4 min | 98,3 min | brak odczytu | plan 8,70, dev 9,70 + 1,33, review 6,99, E2E 0,60 + 0,54 |
| 8.25 | 22,81 | 62,9 min | 47,1 min | 31 pp | plan 9,64, dev 11,77, E2E 0,86 |

8.24 nie ma wiersza (zamknięcie bez budowy). Runda razem: 87,01 USD (plan 29,61, dev 35,14, review 14,85, E2E 4,58 w 9 przebiegach, Ticket lead 2,83). Dla porównania runda 3 kosztowała 99,53, a runda 4 9,40.

Cała epika w BM (12 wpisów od 8.13): 217,31 USD, w tym review 67,08 (8 sesji), dev 69,47 (15), plan 63,08 (12), E2E 9,69 (21), Ticket lead 7,99. Modele według tras (`fp-orchestrator.toml`): plan i review na Opus 5.5, reszta na Sonnet 5.5. Udział w limicie 5 h etapu `ticket` obejmuje etapy zagnieżdżone (R3-F15). *Przyjąć* (zapis).

### Przegląd granic wpisów (inline, zawężony)

`bmad-review` nie biegł na całym diffie rundy. Każdy wpis miał przegląd dev (thorough), a 8.21 i 8.23 także niezależny. Zakres zawężony do granic między wpisami, sprawdzanych z dowodów E2E i planów, bez soczewek na kodzie:

| Granica | Wynik | Źródło |
|---|---|---|
| wcięcie 8.22 × zaczep 8.23 | czyste | E2E 8.23 #2: clip [237,1401,3603,2039] przy oknie [224,1388,3616,2052], cztery rogi bez ruchu strony |
| `action` w `oskClosed` (8.21) × nowe zamknięcia 8.25 | czyste | E2E 8.25: `oskClosed reason=keyboard action=keyboard`, `reason=exit action=home` |
| usunięcie gałęzi 8.20 × reguła rogów 8.18 | czyste | „Narożniki” zostaje (`ARCH:356`), rogi w E2E 8.23 |
| wskazówka 8.25 × zaczepiony clip 8.23 | otwarte, bez pomiaru | okno maleje o 86 px sceny, kursor w pasie wskazówki jest ściągany (DW-300, kontrole albo odbiór) |

Nowych ustaleń produktu poza DW z budów brak. **Nie sprawdzone:** arkusz `pointer-events` strony (8.23) wobec `web/shell` (8.25), `tools/` poza tym, co pokrył przegląd i E2E, oraz cały kod lensami.

## R5 Weryfikacja zachowania

Żywych przebiegów w rundzie retro nie było (brief). Werdykt opiera się na E2E wpisów: ostatnie (8.25, `083f678`) biegło na kodzie produktu równym `master`.

| Kontrola | Kod / wynik | Dowody | Wersja |
|---|---|---|---|
| `tools/check-osk-netflix.ps1` | 0, PASS: F2 bez pola na `browse` (wskazówka, `field=false`), późne pole `oskFieldGained` bez zamknięcia, OSK nad ekranem głównym z `shellOsk`, 18 pokazów, `oskWindowActivated` 0, prywatność bez zgłoszeń | P8.25 E2E #1 | `083f678` (kod = `master`) |
| `tools/check-netflix-dpad.ps1` | 0, kroki 1–17, krok 14 bez ponowienia | `netflix-dpad-evidence-20261115-192747` | `083f678` |
| `tools/check-osk-netflix.ps1` (kursor) | 0, PASS: drift 0 w każdym `cursor-still-*` (także po trzech Home), zaczep z wcięciem 13, rogi bez ruchu strony, `cursor-after-*` bez najechania i podglądu, `preview-control` dodatni | `osk-netflix-evidence-20261115-173341` | `3e87882` |
| `tools/check-netflix-pause.ps1` | 0, PASS (9b też zielony), jedyny przebieg za zgodą użytkownika | `netflix-pause-evidence-20261115-174456` | `3e87882` |
| `dotnet test` | dev 8.25: 3930/3930; kontrola scalenia 8.25: 3926/3930 z 1 porażką (DW-301), a w 3 powtórzeniach 1 zielone | P8.25, DWR :3031 | `083f678` / gałąź |
| `web/` (`npm test`) | 2015 testów (dev 8.25) | P8.25 | `083f678` |

Nie wystąpiło na żywo w żadnym E2E rundy (zbiorczo z P8.21, P8.22, P8.23 :450, P8.24 :12, P8.25 :255):
- `source=remote` dla Back, Home, F2 i ruchu żyroskopu (kontrole wstrzykują `keyboard` i ruch myszy);
- wcięcie 0 (brak regionu, inna skala, region spóźniony);
- `moonlight` i `native` z `Keyboard`, z `hwnd` i bez;
- zamknięcie przez `Keyboard` w rundach kursora 8.23;
- siatka wyjść nad shell-OSK;
- DW-227 po `SetOskTarget`;
- porażka `ClipCursor` i odczytu kursora;
- nieważny prostokąt (DW-284);
- kółko myszy w `osk` (DW-295);
- drżenie żyroskopu po zamknięciu (DW-296);
- podwójny Back (DW-290).

Odroczone przywrócenie kursora nie dotyczy, bo kod usunięto (R5-F3). Na odbiór zostają `source=remote` (pozycje 4–8), DW-295, DW-296 i DW-300 (obserwacje); reszta zostaje w testach i u właścicieli DW.

## R5 Realizacja poprzedniej rundy

| Pozycja (właściciel) | Wylądowało? | Źródło |
|---|---|---|
| R4-A1 (Sofia przy zamknięciu) | nie, bo zamknięcia nie było; część jest już bezprzedmiotowa: zdanie DW-265 o gałęzi odroczenia i pozycja `atPark` (R5-F3) | DWR DW-265 bez Update od 8.20 |
| R4-A2 (Smithy: nazwa czerwonego testu w kontroli scalenia) | częściowo: nazwa i 3 powtórzenia są w DW-301, bo kazał to plan 8.25; `merge_checks` bez zmian | P8.25 Verification; `fp-orchestrator.toml:8`; DWR :3026–3033 |
| R4-A3 (Winston, opcjonalnie: wpis logu gałęzi odroczenia) | bezprzedmiotowe, gałąź usunięta w 8.23 | P8.23 :259; `ARCH:362` |
| R3-F10 (pytanie o regułę przeglądu) | rozstrzygnięte decyzją użytkownika i `c77dc01` | `epic-osk.md:111`, R5-F11 |
| A3 rundy 1 (test Notatnika opt-in) | nie | `git log -- tests/MediaStation.App.Tests` bez takiej zmiany; DW-301 |
| A9 (pilot odłożony przy kontrolach) | tak, w każdym E2E rundy | P8.21–P8.25 E2E |
| A14 część 2 (test reguł innych wpisów przy wspólnym stanie) | tak w budowach (8.23: testy rogów, bramki, `cursor-still-*`; 8.25: wyjścia nad shell-OSK) | P8.23, P8.25 |
| L1, A16 | nie (R5-F12) | frontmatter P8.21–P8.25 |
| L2 (bramka pauzy z diffu `web/page`) | tak: 8.23 zmieniło `web/page` i uruchomiło pauzę, a 8.25 jej nie zmieniło i pauzy nie uruchomiło | P8.23 :437, P8.25 Verification |

## R5 Action items

**Remediacja przed odbiorem: brak.** Nie ma realnego defektu produktu bez właściciela. DW-285, DW-286, DW-287 i DW-288 czekają na odbiór. Nowe DW-290–DW-300 mają właścicieli i są `low`. DW-301 ma niepewnego właściciela i nieznaną przyczynę; nie wiadomo, czy dotyczy produktu (R5-A4).

- **R5-A1 (Sofia przy zamknięciu; dopiski do A1, R3 i R4-A1):**
  - nowe brzmienie R5 i Done when 3 według AD-8 (wzór EXP:240) i skreślenie zdań „rozstrzyga Winston” w R14 i „obowiązuje dotychczasowa tabela” w R8; zamknięcie `Open` z Notes `:144` (R5-F6);
  - korekta SPEC R9 inicjatywy `:101`, `:105`, `:108` (i `:109`) przez `spec.md`, jak zgłoszono w Notes `:142`;
  - w rejestrze:
    - DW-277 zamknąć jako nieaktualny;
    - DW-289 zamknąć po odbiorze;
    - DW-276 dostaje Update albo zamknięcie (przywrócenia już nie ma; zostaje część o próbce);
    - DW-284 dostaje Update, bo jego `reason` odwołuje się do odroczenia 8.20;
    - DW-265 dostaje Update, że mechanizm 8.20 usunięto;
    - DW-156 dostaje Update z E2E 8.21 #3 (R5-F13);
    - DW-285, DW-286, DW-287 i DW-288 zamknąć według odbioru;
  - z R4-A1 skreślić pozycje o gałęzi odroczenia (R5-F3).
- **R5-A2 (Sally):** EXP:250, :259, :261 mają nazwać stan przejściowy 8.25 z odnośnikiem do DW-299. Dopisać przypadek nieznanego `hwnd` (`none` ze wskazówką) i zamknięcie OSK nad ekranem głównym przy `Starting` → `Foreground` (R5-F6).
- **R5-A3 (Winston):**
  - `ARCH:349` uzupełnić o warunek zaczepu;
  - rozstrzygnąć DW-290 (okno zlewania dla Back), DW-292 (`action` przy samozamknięciu portu, AD-16) i DW-295 (kółko poza oknem w `osk`);
  - DW-284 jak dotąd.
- **R5-A4 (DW-301; Sofia nadaje jednego właściciela, Orchestrator decyduje o regule, Smithy przy skillu; numer bez kolizji z A1–A16 i R4-A1–R4-A3):** retro proponuje, nie wykonuje.
  - **(1) Wpis `bug`** „Test Notatnika z serią klawiszy pada powtarzalnie na UM760”: diagnoza na UM760 w sesji, która prowadzi żywą maszynę, przy zamkniętym Notatniku użytkownika. Hipotezy z DW-301: fokus okna, wersja Notatnika Windows 11 z kartami i przywracaniem sesji. Do tego rozstrzygnięcie, czy kolejność znaków w serii `SendInput` jest wadą produktu. Miejsce: przed epic-moonlight-native albo jako jej pierwszy wpis, bo tam `foreground` wpisuje do Plexa i UI Moonlighta.
  - **(2) A3 rundy 1 na nowo:** klasy z prawdziwym Notatnikiem dostają kategorię (np. `LiveDesktop`) wykluczoną z `merge_checks` (`dotnet test --filter "Category!=LiveDesktop"` w `_bmad/custom/fp-orchestrator.toml`) i uruchamianą jawnie w etapie E2E wpisów, które zmieniają `ForegroundTextSink` albo `InputHub`. Do tego czasu każde scalenie na UM760 będzie miało czerwony `dotnet test` do ręcznej oceny Build leada.
- **R5-A5 (Smithy: `fp-e2e` i brief etapu w `fp-orchestrator` `references/ticket.md`):** odmowa narzędzia („The user doesn't want to take this action right now”) i komunikat hooka Stop albo `/goal` nie są stopem użytkownika. Sesja E2E zapisuje odrzucone polecenie w `## E2E checks` jako próbę z wynikiem i kończy się `blocked` z tym poleceniem pod `Open`, nie `stopped by the user`. Próba przerwana też dostaje sekcję „Attempt N” (R5-F7).
- **R5-A6 (Smithy: `fp-acceptance`; sesja następnego odbioru):**
  - (1) bez zapasowych naciśnięć spoza poleceń wiersza; każde OK nad Netflixem po asercji warunku wstępnego (np. `pageScreen` `search` albo `pageTextFocus` `active=true` dla `OPEN`), a niespełniony warunek zatrzymuje wiersz i idzie do użytkownika;
  - (2) na końcu sesji, po `A close`, sprawdzić i zapisać, że nie działa ani `MediaStation.exe`, ani `msedge.exe` z `profiles\netflix`;
  - (3) bez drugiego ekranu pytania tylko między wierszami, gdy OSK jest zamknięta, a produkt w stanie neutralnym; formularz, który zabiera foreground, nigdy przy otwartej OSK. Wiersz, w którym formularz mógł zamknąć klawiaturę, zapisuje to w dowodzie (R5-F8, R5-F9).
- **R5-A7 (L1, A16 bez zmian):** dowód z R5-F12 dopisany do tej lekcji.

## R5 Rekordy decyzji

Kandydat jeden: „produkt nie rusza kursora, a podgląd tłumi strona arkuszem `pointer-events`” (AD-8, P8.23, `7c04ee0`, `30af6c6`). Jest trudny do odwrócenia i zaskakujący bez kontekstu (zastąpił 8.15 i 8.20). Jest jednak zapisany w AD-8 jako decyzja Winstona z powodem (zmiana R14 na prośbę użytkownika, DW-287), więc ADR byłby powtórzeniem. „Klawiatura bez pola” (AD-8, AD-9, `0777118`) też jest w architekturze. Nic nie zapisano. Propozycja z rundy 3 (`adr-app-type-without-host-is-unavailable-not-failed`) stoi bez zmian, niezatwierdzona.

## R5 Werdykt odbioru

**accepted-with-open-items** (kryteria zadeklarowane; werdykt maszynowy bez decyzji człowieka, to nie odbiór użytkownika).

Wszystkie 25 wpisów są `done`.

| Kryterium | Stan | Źródło |
|---|---|---|
| R14 i Done when 9 w nowym brzmieniu | spełnione w E2E | drift 0, brak podglądu, rogi, pauza bez regresji (R5-F3, R5-F4) |
| R8 i Done when 6 | spełnione według AD-8 i EXP | R5-F5; z jawnym stanem przejściowym DW-299 |
| B23 (R5, R14) | zamknięte w kodzie | R5-F2 |
| B11 | bez zmiany zachowania, z dowodem do odbioru | R5-F1, zgodnie z kryterium 3 wpisu |
| Done when 7 | wykazane wcześniej | zielone pełne przebiegi; dziś czerwone powtarzalnie na UM760 (R5-F10) |
| Pozostałe | bez regresji | jak w „R4 Werdykt odbioru” i ODB2 (B1, B2, B4–B10, B12, B13, B37–B42 pass) |

Otwarte pozycje z właścicielem:
- DW-285, DW-286, DW-287, DW-288 (odbiór);
- DW-289 (status);
- DW-290, DW-292, DW-295, DW-284 (Winston);
- DW-291, DW-293, DW-294, DW-298, DW-300 (kontrole i budowa);
- DW-296 (odbiór, potem Winston i Sally);
- DW-299 (Sofia, po zgodzie na kontrolę pauzy);
- DW-301 (R5-A4);
- DW-156;
- uzgodnienia R5-F6 (Sofia, Sally, Winston);
- otwarte pozycje rund 3–4, które nie są bezprzedmiotowe (DW-262–DW-283 według „R3 Stan DW”, R3-F9 (a), (c)).

Epikę zamyka dopiero „accepted” użytkownika po odbiorze na UM760.

## R5 Lista odbioru (dla `fp-acceptance`, UM760; zastępuje listy rund 1–4)

Na `master` `322cec2` albo nowszym z tym samym kodem (`git diff --stat 083f678 HEAD -- src tests tools web` pusty). Warunki przebiegu:
- pilot odłożony i mysz w spoczynku przy kontrolach i wstrzykiwanych częściach (A9, DW-268); scenariusze z ręką użytkownika osobno;
- R5-A6 (warunek wstępny przed każdym OK nad Netflixem, sprzątanie Edge na końcu, pytania tylko przy zamkniętej OSK);
- odczyt logu w trybie `osk`: wpis `action` istnieje dla Home i `Keyboard` (AD-13; R5-F1), a `oskClosed` ma pole `action`.

Wiersze ODB2, które przeszły i których runda 5 nie zmieniła, wystarczy pokazać skrótem jako regresję: B4–B10 (wpisywanie, warianty, 123), B12, B13, B27–B31 (długi klik, seria „Usuń”), B33–B36 (Home nad Eksploratorem, Alt+Tab), B37–B39 („Niedostępne”).

1. **S1/B1 na nowo: `tools/check-osk-netflix.ps1`**, kod 0. Teraz mierzy:
   - drift 0 we wszystkich `cursor-still-*`;
   - zaczep z wcięciem;
   - cztery rogi bez ruchu strony;
   - `cursor-after-*` bez najechania;
   - dodatni `preview-control`;
   - F2 bez pola na `browse`, późne pole i OSK nad ekranem głównym;
   - brak `ShowShell` po Back.

   Asercje `cursor-band` i `reopen-open-back` mają znane ograniczenie (DW-298).
2. **S2/B2 na nowo: `tools/check-netflix-dpad.ps1`**, kod 0, kroki 1–17. Krok 13 to obserwacja DW-262. Pojedynczy czerwony krok 14 to DW-156: powtórzyć raz i nazwać. Klucz `device` to ruch z ręki. **Kontrola pauzy domyślnie nie biegnie**: ostatnia zmiana `web/page` (8.23) ma zielony przebieg `-174456`; nowy przebieg tylko za zgodą użytkownika (DW-166).
3. **Kapsuła (8.14) i wskazówka (8.25), wzrokowo na TV z 3 m:**
   - klawisze, rząd wariantów i `focus-pill` jako pozioma kapsuła (skrót B8);
   - **nowe:** okno bez pola ma nad klawiszem `q` wskazówkę „Tu nie ma pola do pisania. Gotowe zamyka klawiaturę.” (DESIGN `osk-hint`, AD-9 „Wskazówka bez pola”).
4. **B11 na nowo (8.21, DW-285):** użytkownik naciska Back na swoim pilocie przy otwartej klawiaturze nad wyszukiwarką Netflixa, co najmniej 3 razy, także z ekranu `browse`.
   - Oczekiwane: `oskClosed` `reason=back` `action=back`, Netflix zostaje na wierzchu, bez `ShowShell` i bez `appStateChanged` netflix foreground→background.
   - Gdy w próbie Back pojawi się wpis `action` `kind=home` `source=remote`, to przycisk pilota wysyła AC Home albo pomyłka przycisku; rozstrzyga użytkownik, a wiersz zapisuje surowy wpis `action`.
   - `reason=back`, a zaraz potem wyjście do shella, to DW-290 (podwójny Back).
   - `action=back` bez naciśnięcia może być samozamknięciem portu (DW-292), co rozpoznaje `oskWindowHidden`/`oskShowFailed`.
5. **B14 na nowo (8.25, DW-286, R8 po zmianie):** F2 albo przycisk Klawiatura z pilota użytkownika (`source=remote` nie biegł w E2E).
   - (a) na `browse` bez pola: OSK ze wskazówką, `oskOpened` `field=false`, bez `oskIgnored`; drugie naciśnięcie zamyka (`reason=keyboard` `action=keyboard`);
   - (b) na `search` z fokusem na wynikach: OSK bez pola. **Fokus nie przechodzi na pole wyszukiwania**: to stan przejściowy DW-299, do pokazania i decyzji użytkownika. Po zamknięciu ring stoi na pierwszym wyniku, nie na karcie sprzed otwarcia;
   - (c) przy otwartej OSK bez pola OK na polu wyszukiwania D-padem: `oskFieldGained` bez zamknięcia, potem litery trafiają do pola;
   - (d) na ekranie głównym MediaStation: OSK ze wskazówką, bez fokusu zakładki i kafelka; drugie naciśnięcie zamyka i fokus wraca; Home przy otwartej OSK nad ekranem głównym zostaje na Home;
   - (e) znaki wpisane bez pola nie trafiają nigdzie i nie ma ich w logu (`textInsertDropped` 0).

   Obserwacja DW-300: przy (c) kursor stojący w pasie wskazówki nie przeskakuje na klawisz.
6. **B16–B22 i DW-287 na nowo (8.23, R14 po zmianie):**
   - (a) kursor (mysz albo żyroskop) nad miniaturką wyników, potem otwarcie klawiatury OK na polu: **kursor zostaje na miejscu**, miniaturka nie gra;
   - (b) zamknięcie „Gotowe”, Back i Home: kursor zostaje tam, gdzie był, bez skoku w róg (zmiana wobec ODB2, w którym oczekiwano odsunięcia), bez podglądu; pierwszy ruch pokazuje kursor, a najechanie wraca od drugiego ruchu (EXP → Pointer);
   - (c) kursor wprowadzony do okna zaczepia clip i do zamknięcia nie wychodzi z okna (R5 jako zaczep);
   - (d) obserwacje: zamknięcie Backiem z żyroskopem w ruchu nad kartą, gdzie drżenie może obudzić najechanie (DW-296); kółko myszy przy otwartej OSK z kursorem nad wynikami przewija stronę pod klawiaturą (DW-295, Winston).
7. **B23 na nowo (8.22, DW-288):** kursor żyroskopu w każdym z czterech rogów okna nad miniaturkami, po 3 s, potem OK i klik myszy.
   - Oczekiwane: brak podglądu, klawiatura zostaje, `pageClicks` 0, a kursor staje ok. 13 px od rogu prostokąta okna.
   - Każdy podgląd w rogu zostawia DW-288 `open`.
8. **B32 na nowo (8.24, DW-289):** trzy rundy Home wstrzykniętego z otwartą klawiaturą (OK na kafelku i `OPEN` z asercją warunku wstępnego między nimi, R5-A6 (1)).
   - Oczekiwane jak w ODB2 (`oskClosed` `reason=exit` `action=home` × 3, `ShowShell`, `owner=shell`), ale **asercja kursora się zmienia**: po każdym Home kursor stoi tam, gdzie był przed Home, z dryfem 0 (nie `-Expect parked`).
   - Do tego Home z pilota użytkownika (`source=remote`).
9. **Pierwszy klik po ponownym otwarciu (B25, B26; teraz bramka bez zaczepu 8.23).**
   - Zamknąć Backiem, otworzyć znowu i od razu, bez ruchu, kliknąć OK w trybie myszy i myszą, z kursorem poza oknem. Oczekiwane: klik połknięty, OSK zostaje, pole ma fokus, brak `textFocusLost`.
   - Klik z kursorem w oknie wpisuje klawisz pod kursorem.
   - Zamknięcie tylko przy kliku w ciągu ms od otwarcia, zanim okno się pokaże, to DW-284 (Winston).
10. **„Niedostępne” (8.17) skrótem:** OK na `moonlight-pc` daje chip i linię, bez AppMenu, `info` bez `warn` (B37–B39).
11. **Prywatność (S32/B41) i cichy log (S33/B42)** jak w ODB2: liczenie tylko wpisów OSK, skan surowych linii bez `appLaunch` i ścieżek profilu, `preOpenActions` jako pomiar DW-261, cisza globalnie z nazwanym `appIconMissing`. Doszło: wpisy `oskOpened` `field=false`, `oskFieldGained`, `snapshotPublished` `shellOsk` też nie niosą tekstu.
12. **Nie dotyczy z powodem:**
    - S30 Klawiatura nad Moonlightem (brak hosta `moonlight`, DW-247 i DW-248 w epic-moonlight-native);
    - B43: pad, Notatnik (plan nic w nim nie robi; DW-301 to test, nie scenariusz odbioru), monitor o innej skali;
    - prawdziwego PIN-u nie wpisywać (DW-260).
13. **Decyzje `(auto)` rundy 5 do uchylenia** (lista niżej); wiersz D1. Decyzje z ODB2 D1 o odsunięciu kursora (plan 8.15) i odroczeniu (plan 8.20) są nieaktualne i nie wracają na listę.

## R5 Decyzje `(auto)` rundy

- 2026-11-15, Sofia (`742907b`):
  - DW-287 i DW-286 to zmiany wymagań R14 i R8 (przepisane), a nie obejścia;
  - pięć wpisów jednym torem;
  - 8.24 osobno po 8.23;
  - R5 i Done when 3 zostawione do decyzji Winstona.
- 2026-11-15, plan 8.21:
  - kryterium 3 (bez zmiany zachowania Back i Home);
  - `action` jako enum bez pola `source`;
  - test na prawdziwym `InputHub` przez szwy;
  - podwójny Back do Winstona (DW-290).
- 2026-11-15, plan 8.22:
  - clip zwężony o wcięcie narożnika;
  - bramka kliku zostaje prostokątem okna;
  - wcięcie przy każdym pomiarze;
  - ryzyko podniesione do `high`.
- 2026-11-15, Winston (`7c04ee0`, `0777118`):
  - AD-8 „Kursor stoi tam, gdzie go zostawiono” (bez ruchu kursora, zaczep tylko z kursorem w środku, bramka przed zaczepem, arkusz `pointer-events` na stronie; R5 zostaje jako zaczep);
  - AD-8 „Klawiatura bez pola” i AD-9 „Wskazówka bez pola”.
- 2026-11-15, Sally (`8010a9f`): EXPERIENCE „Klawiatura bez pola” (tekst nigdzie, wskazówka, późne pole przejęte, na `search` fokus do pola, DW-227 tylko z polem) i Pointer po 8.23 (DW-297).
- 2026-11-15, plan i budowa 8.23:
  - selektor `:not(:root)`;
  - kontrole czytają stronę przy wyłączonych arkuszach;
  - odczep przy utracie clipu, także podmienionego przez inny proces;
  - `ClickGate` zostaje przy porażce `ClipCursor`;
  - niezależny przegląd z Notes Sofii (od `c77dc01` nieważne, R5-F11).
- 2026-11-15, Build lead: 8.24 zamknięte bez zmiany kodu na dowodzie z E2E 8.23.
- 2026-11-15, Winston i budowa 8.25:
  - wariant bez `web/page`; oddanie fokusu polu `search` i fokus po zamknięciu bez pola przechodzą do DW-299 jako stan przejściowy;
  - `Keyboard` nad ekranem głównym przy `Starting` otwiera OSK;
  - ryzyko podniesione do `medium`.
- 2026-11-15, Ticket lead 8.23 i 8.25: odmowa narzędzia w sesji E2E to blokada uprawnień, nie stop użytkownika; wznowienie bez nowej próby od zera (tylko w transkryptach, R5-F7).
- 2026-11-15, Build lead: DW-301 nie blokował scalenia 8.25.
- 2026-11-15, to retro:
  - bez remediacji;
  - werdykt `accepted-with-open-items`;
  - `dotnet test` i kontrole nie uruchomione;
  - DW-301 nie blokuje werdyktu (R5-F10);
  - pozycje R4-F2, R4-F3 i R4-A3 bezprzedmiotowe.

Kontrola pauzy w E2E 8.23 to decyzja użytkownika, a reguła przeglądu decyzja użytkownika z `c77dc01`, więc żadna z nich nie jest decyzją `(auto)`. Decyzje rund 1–4 obowiązują, poza tymi, które 8.23 uczyniło bezprzedmiotowymi (R5-F6).

## R5 Otwarte pytania

- Czy użytkownik przyjmuje stan przejściowy DW-299 (F2 na `search` nie oddaje fokusu polu, ring po zamknięciu na pierwszym wyniku) do czasu zgody na przebieg kontroli pauzy, czy chce go w tej epice?
- Czy usunąć wpis oglądania „Jaat” z „Viewing activity” konta Netflix (R5-F9)? To decyzja użytkownika; agent konta nie rusza.
- Kto bierze DW-301 i czy test Notatnika wychodzi z `merge_checks` (R5-A4)?

## R5 Założenia

- Epika wskazana jawnie, ta sama co w rundach 1–4; `tickets.py status`: 25/25 `done`, `pending_tickets` puste.
- Werdykt maszynowy **accepted-with-open-items** jest wydany bez decyzji człowieka. Zamknięcia DW-288 i DW-287 w kodzie oceniłem z planów, AD-8, rejestru i dowodów E2E zapisanych w planach. Folderów dowodów na dysku nie otwierałem.
- Odmowy narzędzia w E2E 8.23 i 8.25 znam z transkryptów sesji, które przeczytał subagent tej sesji; ich identyfikatory podaje R5-F7. Wystąpienie w 8.21 znam tylko z briefu.
- Formularze, które zamykały klawiaturę w ODB2, znam z briefu; ODB2 zapisuje tylko brak drugiego ekranu.
- Przegląd granic jest zawężony (R5, „Przegląd granic wpisów”); `bmad-review` nie biegł na diffie rundy.
- Każda pozycja „R5 Action items” jest propozycją. Poza tym dokumentem nic nie zostało zmienione.

# Runda 4: remediacja R3-R1, wpis 8.20 (2026-11-15)

Retro bez nadzoru (`bmad-retrospective -H`), krótka aktualizacja, ran on UM760 (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; komenda z AGENTS.md, 2026-11-15). Uruchomione tu: `tickets.py status`, git (`log`, `diff`, `worktree list`), odczyt P8.20, W8.20, BM, `deferred-work.md` (DW-156, DW-265, DW-277, DW-284), AD-8 i `measurements.jsonl` z `osk-netflix-evidence-20261115-074739`. Żywych przebiegów, kontroli i Netflixa nie uruchamiałem (brief). `dotnet test` też nie (R4-F4).

## R4 Podsumowanie epiki

20 wpisów, wszystkie `status done`, `state done` (`tickets.py status`); `pending_tickets` puste, żaden wpis na `built`. Nowy jest tylko 8.20 (`106c335`, Sofia, z R3-R1).

| Ref | Zakres (od `baseline_revision`) | Kod +/− | Scalenie / done | E2E (HEAD, wynik) | Niezależny przegląd |
|---|---|---|---|---|---|
| 8.20 | `106c335..745eb05` (koniec: HEAD, wywnioskowany) | src +113/−25 (3 pliki: `ClipCursorGate.cs`, `PointerInput.cs`, `InputHub.cs`), tests +468/−1, tools +48 | `3479820` / `745eb05` | `a0fe634`, pass (D-pad: przebieg 1 fail kroku 14, przebieg 2 pass) | nie (`followup_review_recommended: false`, R4-F5) |

Kod produktu, na którym biegło E2E, równa się `master`: po `a0fe634` są tylko commity dokumentów (`git diff --stat a0fe634 745eb05` daje tylko P8.20 i BM). Jeden commit kodu (`a0fe634`, w nim łatki przeglądu dev); wpis zmienia też AD-8 (zdanie `[ticket 8.20, 2026-11-15 (auto)]`), `.memlog.md` i rejestr (`Update` DW-265, DW-277, nowy DW-284). Metryki (BM, wiersz 8.20): 9,40 USD równoważnika API, 43,3 min ściany, 28,5 min aktywnie, 13 pp limitu 5 h; plan 4,01 (Opus, 8,0 min), dev 4,32 (Sonnet, 18,0 min), E2E 0,61, Ticket lead 0,46. To najtańszy wpis remediacji poza 8.14 (6,02, R3-F15).

Inwentarz: W8.20, P8.20 (Intent, Design Notes, Implementation Notes z mutacjami, Review Triage Log z 28 ustaleniami, E2E checks), BM, rejestr, AD-8, dowody E2E na dysku. Brak: zapisów rozmów sesji (jak w rundach 1–3), wyniku `dotnet test` z kontroli scalenia Build leada (R4-F4); worktree `constant-wave` jest usunięty (`git worktree list`), a w repo nie ma plików `.trx`.

## R4 Ustalenia

Dyspozycje jak w rundzie 1: **teraz**, **odbiór**, **odroczyć** (z właścicielem), **przyjąć**.

- **R4-F1. 8.20 zamyka R3-F17 i R3-R1. Sprawdziłem to w źródle na `745eb05`, nie tylko w handoffie.** Hook podaje polityce `_pointer.ClickClip` (`InputHub.cs:385`, to jedyny konsument). `ClickClip` to `ClipCursorGate.ClickGate` = `Current ?? _deferredGate`. `_deferredGate` dostaje zmierzony, ważny prostokąt tylko w gałęzi odroczenia i jest zerowane na początku każdego `Apply` i w `ForceRelease` (`ClipCursorGate.cs`, `Apply`, gałąź `Current is null`). Wciśnięcie w punkcie odsunięcia (2,2) leży poza tym prostokątem, więc `outsideClip` w `InputPolicy` je połyka, a zwolnienie idzie za nim (`_swallowedButtons`). Core bez zmian (`git diff 106c335 745eb05 -- src/MediaStation.Core` pusty). Trzy warunki z briefu:
  - **Odroczenie tylko, gdy przywrócenie nastąpi.** `RestoreStillDue` sprawdza punkt zdarzenia hooka ±1 px od `_parkedAt` i `_cameFrom` w nowym prostokącie. To ta sama reguła co w `RestoreCursor`, wspólna przez `WayBackHolds`. Inaczej `ForgetPark()` bez ruchu kursora i clip od razu.
  - **Najwyżej 100 ms.** `RestoreDeferralLimitMs = 100`, zegar `_deferredSince` ustawiany przy pierwszym odroczeniu i czyszczony przy każdym `Apply` poza hookiem, przy wyjściu z `osk`, w `ForgetPark` i `ForceRelease`. Limit sprawdza się tylko przy zdarzeniu hooka. Bez zdarzenia nie ma wciśnięcia do oceny, a clip zakłada timer (Review Triage Log, odrzucone z uzasadnieniem).
  - **Reguły 8.15 i 8.18 nietknięte (A14).** W `tests/` usunięta jest jedna linia (`: null);` w konstruktorze `Rig`, gdzie dopisano argument zegara) i żadna asercja. Dodano 19 testów (`git diff 106c335 745eb05 -- tests`). Z nich `OskWindowCornerClickTests` na prawdziwym oknie łączy odroczenie z regułą regionu 8.18, a `PointerInputTests` z prawdziwymi `PointerInput`, `ClipCursorGate` i `InputPolicy` to test AC1. Test AC1 padał na stanie bez poprawki. Mutacje A–D i dwie mutacje zegara padają (P8.20 Implementation Notes). Pełne `dotnet test`: 3841/3841 (P8.20, etap budowy).

  Odstępstwo dev (2026-11-15 (auto)): w hooku bez `eventPoint` predykat nie jest oceniany. Produkcja zawsze podaje punkt (`PointerInput.ProcessCore`), więc to dotyczy tylko API testów. Zostaje wariant z oknem jeszcze niewidocznym w chwili wciśnięcia. Ta luka jest starsza niż 8.15, trwa milisekundy i jest w DW-284 (Winston, AD-8, low). Nie blokuje, bo wymaga wciśnięcia w ciągu ms od otwarcia, zanim okno się pokaże. *Przyjąć; odbiór* (lista, pozycja 5).
- **R4-F2. Luka dowodowa: żywa ścieżka odroczenia nie wystąpiła, ale to wystarcza dla werdyktu.** W `osk-netflix-evidence-20261115-074739` oba rekordy `reopen-click-done` i `reopen-click-back` mają `atPark false`, `clicked false`, a kursor po ponownym otwarciu stał w (3048,1924) i (1193,1594), nie w (2,2). Przywrócenie przyszło więc poza hookiem przed kliknięciem, jak przewidziało `deferred` P8.20. Dlaczego to wystarcza:
  - defekt R3-F17 też był znany tylko z czytania kodu, nigdy nie zaobserwowany na żywo (R3 Założenia), a poprawka jest sprawdzona na tym samym poziomie i mocniej: test na prawdziwych klasach pada przed poprawką, a mutacje padają;
  - żywe kontrole na kodzie równym `master` nie mają regresji (`cursor-*` 8.15, `cursor-corner-*` 8.18, zero `oskWindowActivated`);
  - E2E pokazało, że w zwykłej drodze (otwarcie klawiszami, mysz w spoczynku) gałąź odroczenia w ogóle nie jest osiągana, więc objaw R3-F17 jest rzadszy, niż zakładało retro rundy 3.

  Użytkownik w odbiorze zobaczy tylko skutek: OSK zostaje otwarta, pole ma fokus, strona nie reaguje. Nie zobaczy, która gałąź zadziałała, bo produkt nie loguje odroczenia (plan: bez nowego wpisu logu, AD-14), a `check-osk-netflix.ps1` klika tylko przy `atPark`. Żywy dowód samej gałęzi wymagałby nowego wpisu logu (decyzja Winstona, AD-14) albo zdarzenia myszy wstrzykniętego, zanim przyjdzie synchronizacja, czego kontrola nie zgra deterministycznie. *Przyjąć* (zapis luki); możliwość dla Winstona: R4-A3.
- **R4-F3. `Update` DW-265 z 8.20 obiecuje za dużo.** Zdanie „ścieżkę odroczenia na żywo mierzy dopiero odbiór epiki na UM760 (S27, kursor w spoczynku tuż po otwarciu)” nie da się spełnić: odbiór widzi skutek, nie gałąź (R4-F2). Pozycja `deferred` P8.20 (`atPark`) nie ma własnego DW. *Odroczyć* (Sofia przy zamknięciu, R4-A1).
- **R4-F4. Jednorazowy czerwony test w `dotnet test` (1 z 3841) z kontroli scalenia: nie da się go zidentyfikować z dowodów w repo.** P8.20 podaje 3841 zielonych i 0 nieudanych (etap budowy). BM nie zapisuje wyników testów. Kontrola scalenia to gołe `dotnet test` (`_bmad/custom/fp-orchestrator.toml:8`), bez loggera, więc nazwa testu została tylko w wyjściu sesji Build leada. Worktree jest usunięty, plików `.trx` nie ma (`TestResults/` w repo puste, z 2026-10-29). `dotnet test` nie uruchomiłem, bo nie spełnia warunku briefu („nie rusza żywej maszyny”): klasy z kolekcji `ForegroundHarness` biorą foreground, otwierają prawdziwy Notatnik i wpisują do niego przez `SendInput`, zakładają hooki `WH_*_LL` i pokazują okno OSK (`ForegroundTextSinkNotepadTests.cs:19-35`, `OskWindowCornerClickTests`). To czwarte wystąpienie niestałego testu w tej epice: R2-F6, R3-F13 (hipoteza 8.18: `PackagePart.CleanUpRequestedStreamsList` przy równoległym ładowaniu XAML), przegląd 8.19 z uciętą nazwą i teraz 8.20. Nadal nie ma dla niego DW. *Odroczyć*: właściciele w R4-A1 (Sofia: DW) i R4-A2 (Smithy: kontrola scalenia zachowuje nazwę testu). Dotyczy procesu i następnej epiki zmieniającej `tests/MediaStation.App.Tests`.
- **R4-F5. Niezależny przegląd 8.20 nie biegł, zgodnie z decyzją użytkownika (2026-11-15).** Przegląd biegnie tylko przy `followup_review_recommended: true` (`5bc01b0`). P8.20 dał `false`: przegląd dev thorough z 4 soczewkami miał 28 ustaleń, 0 `high` i jeden załatany `medium`. BM nie ma etapu `review`. Notes W8.20 (Sofia, 2026-11-15 (auto)) mówią „niezależny przegląd w osobnej sesji przed scaleniem”. Decyzja użytkownika ma pierwszeństwo przed decyzją `(auto)`, więc ta linia Notes jest już nieaktualna. Retro zapisuje to jako fakt, bez nowego wymagania. *Przyjąć.*
- **R4-F6. Krok 14 `check-netflix-dpad.ps1` raz czerwony w E2E 8.20 (`watch-keys-held: 10.05 s ... expected within 10`, `netflix-dpad-evidence-20261115-075128`), przebieg 2 zielony (`-075711`).** E2E wykluczyło przebieg 1 jawnie, z nazwą rodziny DW-156. 8.20 nie dotyka `web/`, odtwarzacza ani D-pada. DW-156 nie dostał `Update` z 8.20 (ostatni jest z 8.9). *Odroczyć* (Sofia, R4-A1).
- **R4-F7. Drobne:**
  - P8.20 „E2E checks” podaje „07:45-08:03 (zegar maszyny)”, a to czas UTC: `measurements.jsonl` ma `+00:00`, strefa maszyny to CET, a commit `a0fe634` jest z 08:46 lokalnie. To samo co R3-F16;
  - frontmatter `deferred` P8.20 nie wymienia DW-284, który założył sam plan (decyzja 5). To piąte wystąpienie L1 (R3-F11).

  *Przyjąć.*

**Przegląd granic (inline, zawężony do diffu `src` 8.20):** sprawdziłem, czy `ClickClip` ma innych konsumentów (nie ma, `grep`), czy przytrzymanie myszy 8.16 może wystartować z połkniętego wciśnięcia (nie, bo wciśnięcie nie dochodzi do WPF, a zwolnienie jest połknięte) i czy po wygaśnięciu albo fałszywym predykacie clip zakładany w hooku łamie 8.15 (nie: kursora nie rusza `SetCursorPos`, a `ClipCursor` w hooku był też przed 8.15; przyciągnięcie do rogu prostokąta jest wybraną drogą z decyzji 3 i DW-277, a klik w tym rogu połyka reguła regionu 8.18). Nowych ustaleń produktu brak. Nie sprawdzone tym przeglądem: `tools/` (pokryte przeglądem dev i E2E).

## R4 Weryfikacja zachowania

Żywych przebiegów w rundzie retro nie było (brief). Werdykt opiera się na E2E 8.20 na `a0fe634`, którego kod produktu równa się `master`.

| Kontrola | Kod / wynik | Dowody |
|---|---|---|
| `tools/check-osk-netflix.ps1` | 0, PASS; `reopen-click-*` 2 × `atPark false` (R4-F2); `cursor-after-*` (2,2) bez podglądu; `oskWindowActivated` 0 | `osk-netflix-evidence-20261115-074739` |
| `tools/check-netflix-dpad.ps1` | przebieg 1: 1 (krok 14, DW-156); przebieg 2: 0, kroki 1–17 | `-075128`, `-075711` |
| `dotnet test` | 3841/3841 (dev, po łatkach); jednorazowy czerwony w kontroli scalenia według Build leada, niezidentyfikowany (R4-F4) | P8.20 etap budowy |
| `check-netflix-pause.ps1` | nie biegła; `git diff --stat 106c335 745eb05 -- web` pusty | — |

## R4 Realizacja poprzedniej rundy

| Pozycja (właściciel) | Wylądowało? | Źródło |
|---|---|---|
| R3-R1 (Sofia, budowa) | tak | 8.20, `a0fe634`, `3479820`; R4-F1 |
| A14 część 2: test reguł innych wpisów przy nowej gałęzi na wspólnym stanie | tak w tym wpisie (AC4 W8.20), bez zmiany skilla | `OskWindowCornerClickTests`, mutacje A–D; `.agents/skills` bez commitów od `04f967f` |
| A9 (pilot odłożony przy kontrolach) | tak w E2E 8.20 | P8.20 E2E checks, wiersz 3 |
| A10–A13, A14 część 1, A15, A16 (Smithy, Sofia, Orchestrator) | nie (zmiany skilli i procesu poza rundą) | `git log 04f967f..HEAD -- .agents/skills _bmad/custom AGENTS.md` pusty |
| Dopiski Sofii do A1, Winston, Sally (R3) | jeszcze nie (zamknięcia nie było) | — |

## R4 Action items

**Remediacja przed odbiorem: brak.** Nie ma realnego defektu produktu bez właściciela, a DW-284 jest starszy niż 8.15, ma niską wagę i właściciela.

- **R4-A1 (Sofia przy zamknięciu; dopiski do A1 rundy 3):**
  - poprawić zdanie `Update` DW-265 z 8.20: odbiór widzi skutek, nie gałąź odroczenia (R4-F2, R4-F3);
  - pozycję `deferred` P8.20 (`atPark`) zapisać jako DW albo jako przyjętą lukę;
  - `Update` DW-156 z przebiegiem `-075128` (R4-F6);
  - DW dla niestałego testu App.Tests z czterema wystąpieniami i hipotezą 8.18 (R4-F4);
  - linia Notes W8.20 o przeglądzie jest nieaktualna wobec decyzji użytkownika (R4-F5), do zapisu jako fakt.
- **R4-A2 (Smithy: `fp-orchestrator`, Build lead, kontrola scalenia; wartość w `_bmad/custom/fp-orchestrator.toml` za zgodą Orchestratora):** czerwony `dotnet test` w kontroli scalenia zostawia nazwę testu w handoffie i w planie, np. przez `--logger "trx;LogFileName=..."` do folderu dowodów albo `--logger "console;verbosity=normal"` z wycinkiem. Ponowienie do zielonego bez nazwy to brak dowodu (R4-F4).
- **R4-A3 (Winston, opcjonalnie, odroczyć):** przy decyzji DW-284 rozważyć, czy odroczenie przywrócenia ma mieć wpis `debug`/licznik (AD-14), żeby kontrola mogła żywo pokazać gałąź 8.20 (R4-F2). Bez tego luka zostaje przyjęta.

## R4 Rekordy decyzji

Żadna decyzja 8.20 nie spełnia testu ADR. Droga „prostokąt bramki w odroczeniu”, predykat i limit 100 ms są odwracalne i zapisane w AD-8 (`[ticket 8.20]`) i w P8.20 (decyzje 1–3). Nic nie zapisano. Propozycja z rundy 3 (`adr-app-type-without-host-is-unavailable-not-failed`) stoi bez zmian, niezatwierdzona.

## R4 Werdykt odbioru

**accepted-with-open-items** (kryteria zadeklarowane; werdykt maszynowy bez decyzji człowieka, to nie odbiór użytkownika).

Jedyny powód `rejected` z rundy 3 (R3-F17) jest zamknięty przez 8.20 (R4-F1). Wszystkie 20 wpisów są `done`. Done when 3 i R5 są spełnione także w sekwencji R3-F17 na poziomie testów na prawdziwych klasach (R4-F2). Pozostałe kryteria są jak w tabeli „R3 Werdykt odbioru”, bez regresji w E2E 8.20. Otwarte pozycje z właścicielem:
- DW-284 (Winston): wciśnięcie przed pokazaniem okna;
- DW-277: dryf żyroskopu, tolerancja ±1 px, wygasanie `_parkedAt`;
- DW-156 (krok 14);
- niestały test App.Tests (R4-F4);
- luka żywego dowodu gałęzi odroczenia (R4-F2);
- DW-262–DW-283 według tabeli „R3 Stan DW” (DW-265 dostał `Update` z 8.20, stan `closed` bez zmian);
- uzgodnienia z rundy 3 (R3-F9 (a), (c)).

Epikę zamyka dopiero „accepted” użytkownika po odbiorze na UM760.

## R4 Lista odbioru (dla `fp-acceptance`, UM760; zastępuje listy rund 1–3)

Na `master` `745eb05` albo nowszym z tym samym kodem. Warunek przebiegu: pilot odłożony i mysz w spoczynku przy kontrolach i wstrzykiwanych częściach pokazu (A9, DW-268); scenariusze z ręką użytkownika osobno. Pozycje ODB, które przeszły i których rundy 3–4 nie zmieniły (S4–S16, S18–S21, S25, S28, S31, S34, S35), wystarczy pokazać skrótem jako regresję. Każda pozycja jest wykonalna na opublikowanym produkcie (A13), poza 10, która jest „nie dotyczy” z powodem.

1. **S1 na nowo: `tools/check-osk-netflix.ps1`** kod 0:
   - krok 4 `cursor-center` `verdict ok`;
   - krok 4.6: cztery rogi bez kliku strony;
   - krok 7: kursor poza OSK bez podglądu, rekordy `reopen-click-*` (`atPark false` z `Note` to wynik oczekiwany, R4-F2).

   Problem `moving` to ruch z ręki: powtórzyć z odłożonym pilotem.
2. **S2 na nowo: `tools/check-netflix-dpad.ps1`** kod 0, kroki 1–17. Klawisz `device`: zapisać nazwę klawisza (R3-F1). Krok 13 to obserwacja DW-262. Pojedynczy czerwony krok 14 `watch-keys-*` to DW-156: powtórzyć raz i nazwać.
3. **Kształt klawiszy (8.14, DW-269): ocena wzrokowa na TV z 3 m.** Litery, „Usuń”, „Spacja”, „123”, „Gotowe”, warstwa cyfr, rząd wariantów i `focus-pill` mają kształt poziomej kapsuły, kropki wariantów są wewnątrz.
4. **Kursor po zamknięciu (8.15, DW-263, R14).** Kursor żyroskopu nad kartą wyników w oknie OSK, potem zamknięcie: „Gotowe”, Back, Home i zdjęcie fokusu.
   - Oczekiwane: brak podglądu, kursor w lewym górnym rogu.
   - To samo z żyroskopem w ruchu w chwili zamknięcia (warunek powrotu DW-263, DW-276).
   - Ponowne otwarcie: kursor wraca w okno klawiatury (DW-277).
5. **Klik i OK w rogach oraz pierwszy klik po ponownym otwarciu (8.18, 8.20, DW-265, R5).**
   - (a) Kursor żyroskopu w każdym z czterech rogów, OK pilota i klik myszy: klawiatura zostaje, pole bez zmiany (S24, S27 uwaga 1).
   - (b) **Nowy scenariusz:** zamknąć OSK Backiem z pilota (kursor skacze w lewy górny róg), otworzyć ją znowu (OK na polu wyszukiwania D-padem albo klawisz Keyboard), a zaraz potem, bez ruszania żyroskopem, nacisnąć OK pilota w trybie myszy. Wariant: fizyczna mysz w spoczynku i od razu klik.
     - Oczekiwane: OSK zostaje otwarta, pole ma fokus, strona nie reaguje, w logu nie ma `oskClosed` ani utraty fokusu pola po otwarciu.
     - Kursor zwykle wraca w okno przed klikiem, więc klik może wpisać klawisz pod kursorem. To zachowanie poprawne (klik w oknie idzie do panelu, R5).
     - Z drgnięciem ręki kursor może stanąć na krawędzi okna. Klik w rogu jest wtedy połknięty.
     - Która gałąź zadziałała, nie widać (R4-F2).
     - Zamknięcie OSK tylko przy OK w ciągu milisekund od otwarcia, zanim okno się pokaże, to DW-284 (Winston), nie regresja 8.20.
     - Każde inne zamknięcie przy pierwszym kliku przywraca DW-265 do `open`.
6. **Długi klik i przytrzymania (8.16, R15, DW-264, DW-241, DW-242).**
   - Długi klik myszy albo żyroskopu na literze z wariantami otwiera rząd bez litery bazowej.
   - Przytrzymane „Usuń” kasuje seryjnie z OK pilota i z przycisku myszy, a puszczenie kończy serię.
   - Przytrzymane „Gotowe” i litera bez wariantów nic nie robią.
   - **Decyzja do potwierdzenia: na „Usuń” kolizja S27 wygrała na korzyść (c) „zmienić”, nie (d) „nic”** (Notes epiki, 2026-11-15 (auto), Sofia).
7. **Kafelek PC „Niedostępne” (8.17, R16, Done when 10).**
   - OK na kafelku `moonlight-pc` daje od razu chip „Niedostępne” i linię „Jeszcze nie w tej wersji”.
   - Long OK nie otwiera AppMenu, a fokus schodzi z kafelka swobodnie.
   - W logu jest tylko `appStateChanged … to: unavailable` `info`, zero `warn`.
   - **Decyzja do pokazania:** stan trwa do restartu MediaStation i nie ma „Zamknij” (AD-10).
8. **S32 na nowo (prywatność, Done when 5).** Liczyć tylko wpisy OSK (bez globalnego FORBID) i skanować surowe linie bez ścieżek profilu (DW-268 punkt 4). Wymagane zera jak w S32 z 2026-11-14, plus `preOpenActions` jako pomiar DW-261.
9. **S33 na nowo (cichy log).** Liczone globalnie; każdy dozwolony `warn` ma nazwę i przyczynę (`appIconMissing`). Próba kafelka PC nie może dać `warn` ani `commandFailed`.
10. **S30: Klawiatura nad Moonlightem „nie dotyczy”** z powodem: produkt nie ma hosta `moonlight` poza dev harnessem. DW-247, DW-248 i część `moonlight` Done when 6–7 przechodzą do epic-moonlight-native.
11. **Prawdziwego PIN-u nie wpisywać przez OSK**, dopóki DW-260 nie jest rozstrzygnięty.
12. **Decyzje `(auto)` rund 3 i 4 do uchylenia** (listy „R3 Decyzje `(auto)` rundy” i niżej).

## R4 Decyzje `(auto)` rundy

- 2026-11-15, plan 8.20, decyzja 1: polityka dostaje zmierzony prostokąt odroczonego clipu. Odrzucony wariant to zakładanie clipu od razu przy wciśnięciu, bo `ClipCursor` przyciągnąłby kursor przed przywróceniem.
- 2026-11-15, plan 8.20, decyzje 2–3: odroczenie tylko przy punkcie zdarzenia ±1 px od punktu odsunięcia, najwyżej 100 ms. W przeciwnym razie przywrócenie przepada, a kursor może zostać przyciągnięty do krawędzi okna (DW-277).
- 2026-11-15, plan 8.20, decyzja 5: wciśnięcie przed pokazaniem okna zostaje w DW-284, bo zmiana reguły AD-8 „Ważny prostokąt” należy do Winstona.
- 2026-11-15, dev 8.20: bez `eventPoint` w hooku predykat nie jest oceniany (zachowanie sprzed 8.20, tylko API testów).
- 2026-11-15, Sofia (W8.20 Notes): R3-F17 idzie do remediacji, nie do DW; ryzyko `high`, P2; `after` na 15 i 18.
- 2026-11-15, E2E 8.20: przebieg 1 D-pada (krok 14) wykluczony powtórzeniem bez zmiany kodu, z nazwą DW-156.
- 2026-11-15, to retro: `dotnet test` nie uruchomione (R4-F4); werdykt `accepted-with-open-items` bez remediacji.

Niezależny przegląd 8.20 nie biegł z decyzji użytkownika (R4-F5), więc to nie jest decyzja `(auto)`. Decyzje rund 1–3 obowiązują bez zmian.

## R4 Otwarte pytania

- Czy użytkownik chce żywego dowodu gałęzi odroczenia (R4-A3, nowy wpis logu), czy przyjmuje dowód z testów (R4-F2)?
- Reguła przeglądu z rundy 3 (R3-F10) zostaje pytaniem do użytkownika. W 8.20 flaga `false` wynikała z reguły Finalize i przegląd dev nie miał `high`.

## R4 Założenia

- Epika wskazana jawnie, ta sama co w rundach 1–3; `tickets.py status`: 20/20 `done`, `pending_tickets` puste.
- Werdykt maszynowy **accepted-with-open-items** wydany bez decyzji człowieka. Zamknięcie R3-F17 sprawdziłem czytaniem źródła na `745eb05` i z dowodów P8.20 (testy, mutacje). Testów sam nie uruchomiłem.
- Jednorazowego czerwonego testu (R4-F4) znam tylko ze słów briefu (raport Build leada). W repo nie ma jego śladu, więc go nie identyfikuję.
- Rekordy E2E sprawdzone na dysku tylko dla `reopen-click-*` i `cursor-after-*` w `-074739`; reszta tabeli E2E przyjęta z P8.20.
- Każda pozycja „R4 Action items” jest propozycją; poza tym dokumentem nic nie zostało zmienione.

# Runda 3: remediacja po odbiorze UM760 (2026-11-15)

Retro bez nadzoru (`bmad-retrospective -H`), ran on UM760 (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; komenda z AGENTS.md, 2026-11-15). Uruchomione tu: `tickets.py status`, git (`log`, `diff`, `merge-base --is-ancestor`), `git_evidence.py` (zakresy planów rundy), `build_metrics.py summary`, odczyt planów, rejestru, architektury, UX i folderów dowodów E2E w `%LOCALAPPDATA%\MediaStation\logs\`; przegląd granic wpisów (subagent tej sesji, tylko odczyt kodu). Żywych przebiegów, kontroli, testów i Netflixa nie uruchamiałem (brief, „Limity”).

## R3 Podsumowanie epiki

19 wpisów, wszystkie `status done`, `state done` (`tickets.py status`, 2026-11-15); `pending_tickets` puste, żaden wpis na `built`. Runda obejmuje sześć wpisów remediacji z `d0a22b6` i `8bc2204` (Sofia, po werdykcie użytkownika „not accepted” z ODB, `c9f89b5`), zbudowanych jednym torem 19 → 18 → 15 → 16 → 14, z 17 obok.

| Ref | Zakres planu (od `baseline_revision`) | Kod +/− (src, tests, tools, web) | Scalenie / done | E2E (HEAD przebiegu, wynik) | Niezależny przegląd |
|---|---|---|---|---|---|
| 8.19 | `8bc2204..952ac5e` | tools +667/−57 | `bbe78c7` / `952ac5e` | `ad87a0c`, pass (w tym 2 przebiegi z wstrzykniętym wejściem, kod 1 zgodnie z planem) | tak, łatki `b87da81` (tools) |
| 8.18 | `952ac5e..0149ab1` | src +123/−15, tests +512/−2, tools +90/−1 | `6c30b3d` / `0149ab1` | `44fe0b2`, pass | tak, łatka `d11df95` (src i krok 4.6) |
| 8.15 | `0149ab1..c4bf568` | src +347/−23, tests +772/−17, tools +222/−8 | `b3651fe` / `4490d0c` | #1 `f8af060` fail (błąd skryptu kroku 7), #2 `e9b612a` pass | tak, łatka `0718870` (src) |
| 8.16 | `c4bf568..83a3015` | src +485/−52, tests +1118/−33, tools +166/−12 | `05c5e6f` / `83a3015` | #1 `8e74ae7` pass, #2 `9b121dc` pass (po łatkach przeglądu) | tak, łatka `9b121dc` (src) |
| 8.14 | `83a3015..a9f2c5a` | src +9/−3, tests +290/−1 | `b41b6bf` / `fc0a346` | `4bd3a72`, pass | nie (`risk low`, `followup_review_recommended: false`) |
| 8.17 | `a9f2c5a..b77f978` (koniec wywnioskowany: HEAD, ostatni commit rundy) | src +54/−3, tests +287/−2, web +34/−7 | `60feb03` / `b77f978` | `6546fdf`, pass | tak, łatki `9492d81` (tylko testy) |

Zakresy liczy `git_evidence.py` od bazy planu do następnej bazy; zawierają też commity dokumentów między scaleniami (decyzje Winstona `2a8aed0`, `4159e10`, Sally `8adc57c`, zablokowane plany `ae2dc42`, `4e4db67`). Cała runda `0327e14..b77f978`: 59 commitów, 8 scaleń, z czego 6 zmierzonych (`merges_measured` 6 < `merge_count` 8: dwa scalenia starej gałęzi w gałąź `-2` przy ponowieniu 8.16 i 8.17, `c4bf568` i `a9f2c5a`, leżą poza pierwszym rodzicem); src +1018/−96, tests +2979/−55, tools +1145/−78, web +34/−7. W rundzie leżą też zmiany procesu spoza epiki: `5bc01b0` i `aefc90c`, `d29e129` (`fp-orchestrator`), `92728ec` (AGENTS.md, tagi sesji).

Inwentarz: ODB (plan, wyniki S1–S35, werdykt użytkownika dosłownie), Notes epiki (`d0a22b6`, `8bc2204`), sześć plików wpisów i planów (Implementation Notes, Design Notes, Review Triage Log, E2E checks, Independent review), `T` (wpisy 14–19), DW-262–DW-283 i aktualizacje DW-36, DW-241, DW-242, AD-8, AD-9, AD-10, AD-14, AD-16 (`ARCH`), EXPERIENCE i DESIGN (`8adc57c`), BM, foldery dowodów `osk-netflix-evidence-20261115-*` i `netflix-dpad-evidence-20261115-*` (10 i 10). Brak zapisów rozmów sesji Nimbalyst, jak w rundach 1 i 2: dlaczego sesja coś wybrała, wiem tylko z planów i commitów.

## R3 Ustalenia

Dyspozycje jak w rundzie 1: **teraz**, **odbiór**, **odroczyć** (z właścicielem), **przyjąć**.

### Dlaczego E2E 8.13 przeszło, a odbiór UM760 zobaczył defekty

E2E 8.13 dało kod 0 obu kontroli (R2, „Weryfikacja zachowania”), a odbiór na tym samym kodzie produktu (`2531aac`) dał S1, S2 czerwone i pięć uwag użytkownika. Każda ma inną przyczynę procesu:

- **R3-F1. S1 (4 px w kroku 4) i S2 (8 keydown w kroku 11): kontrole nie odróżniały drugiego źródła wejścia od błędu produktu.** E2E biegnie zawsze bez nikogo przy pilocie; na odbiorze pilot z żyroskopem był w ręku użytkownika. Plan 8.19 odtworzył oba kształty: ruch kursora z drugiego procesu w kroku 4 daje komunikat „disagree” (`osk-netflix-evidence-20261114-235738`), a dwa klawisze głośności w kroku 9 dają kształt S2 kroku 11 (`netflix-dpad-evidence-20261115-000126`); w spoczynku 3 × 0 px i 3 × bez problemu (P8.19 Design Notes). Klawisze S2 nie są zidentyfikowane, bo rejestrator przed 8.19 nie zapisywał nazw (`other x8`); przyczyna S2 jest więc zgodnym kształtem, a nie dowodem. Od 8.19 kontrole nazywają `moving` i klawisz `device` z krokiem i właścicielem foreground (E2E 8.19, `-004054`, `-004346`). Odbiór dał też dwa Backi z pilota w trakcie wstrzykiwanych kroków (ODB „Uwagi z przebiegu” (1), S17, S21), bo strzałki, OK i Back pilota G20S Pro przychodzą jako `source=keyboard`. *Zamknięte w kontrolach (8.19, DW-267 closed); odbiór* (S1 i S2 na nowo, pilot odłożony, DW-268 Update 8.19); proces: A9.
- **R3-F2. Elipsa zamiast kapsuły: test słownika przypinał tłumaczenie tokenu, nie jego znaczenie.** `OskWindowSourceTests` wymagał `OskKeyRadius` = `Pixels(rounded.full)` = 9999, a WPF przycina zbyt duży promień osobno w każdej osi (P8.14 Intent, Implementation Notes: stara asercja usunięta, nowy test na prawdziwym oknie padał na 9999 z „41,1 … expected 28”). Zrzuty E2E od 8.4 (`osk-open.png` i in.) oglądano, ale żaden plan nie porównywał kształtu klawisza z mockupem `key-netflix-search-osk.html` ani z DESIGN `osk-key`. *Zamknięte w 8.14; odbiór* (ocena wzrokowa na TV); proces: A10.
- **R3-F3. Kursor nad miniaturką po zamknięciu: kontrola sama parkowała kursor przed krokami 5 i 7.** Wynik produktu (gdzie stoi kursor po zamknięciu OSK) przykrywał krok przygotowawczy kontroli; EXPERIENCE mówi, że w Netflixie kursora nie ma („Bez myszy, kursor ukryty”), ale żaden `verify` epiki nie mierzył kursora po zamknięciu (DW-263 Update 8.15; P8.15 Intent). *Zamknięte w 8.15 (krok 7 z kontrolą pozytywną `preview-control`); odbiór*; proces: A11.
- **R3-F4. Klik w zaokrąglonym rogu zamykający OSK był znany i odroczony przez to retro.** AD-8 przyjmował róg jako ryzyko („kilka pikseli”, P8.18 Design Notes), a przegląd diffu rundy 1 zgłosił dokładnie ten defekt (F28, punkt 2: bramka z `GetWindowRect`, okno z `CreateRoundRectRgn`) jako *odroczyć* do sweepu. Ani runda 1, ani runda 2 nie wpisały go na listę odbioru; kursor żyroskopu pchnięty w górę i w prawo staje właśnie w rogu (S24, S27 uwaga 1). *Zamknięte w 8.18 (DW-265 closed z warunkiem powrotu); odbiór*; proces: A12 (dotyczy tego retro).
- **R3-F5. Moonlight w S30: retro wpisało na listę odbioru scenariusz, którego produkt nie mógł wykonać.** Pozycja 4 list rund 1 i 2 kazała sprawdzić Klawiaturę „nad prawdziwym `moonlight` z włączonym hostem `alder`”, a opublikowany produkt nie ma hosta `moonlight` poza dev harnessem (`MissingHostPort`; Notes epiki, „Resolved (2026-11-06)”: droga przez Klawiaturę nad `moonlight` „tam, gdzie da się je uruchomić”, a `native` to `MissingHostPort`). Skutek był znany od odbioru epic-home-screen: DW-36 („każdy OK na kafelku bez hosta daje `warn commandFailed`”, `source_spec` S5 tamtego odbioru). Próba dała `warn startWithoutHost`, `commandFailed unexpected` i 45 s „Zamykanie”, a te `warn` zbiły asercje ciszy S32 i S33, choć klawiatura była w porządku (ODB S30, S32, S33). Brak hosta to zakres epic-moonlight-native; błędem tej epiki był sposób pokazania przewidzianego braku hosta (8.17). *Zamknięte w 8.17; Klawiatura nad prawdziwym Moonlightem (DW-247, DW-248) zostaje w epic-moonlight-native*; proces: A13.
- **R3-F6. Długi klik myszy i powtarzane „Usuń”: odbiór zadziałał jako punkt decyzji.** Oba zachowania były zapisane i nazwane jako decyzje do odbioru (F27, DW-241, DW-242; ODB S27), a użytkownik wybrał zmianę (S27 (b), (c)) i zostawienie „nic” dla (d). To nie przeoczenie procesu. Zostaje luka EXPERIENCE (Notes epiki, „Open (2026-11-15)”: Sally ma dopisać oba zachowania) i kolizja (c)/(d) na „Usuń” rozstrzygnięta przez Sofię na korzyść (c), do uchylenia w odbiorze. *Przyjąć; odbiór* (S27 na nowo).

### Luka dowodowa: łatki przeglądu bez własnego przebiegu żywych kontroli

- **R3-F7. Łatki przeglądów 8.19 (`b87da81`), 8.18 (`d11df95`) i 8.15 (`0718870`) nie miały własnego E2E, ale późniejsze E2E na kodzie z tymi łatkami pokrywają je jako bramkę regresji; nowe gałęzie, które łatki dodały, nie biegły na żywo.** Sprawdzone: każda łatka jest przodkiem HEAD-ów późniejszych E2E (`git merge-base --is-ancestor`: `d11df95` ⊂ `e9b612a` (8.15 #2), `9b121dc` (8.16 #2), `4bd3a72` (8.14), `6546fdf` (8.17); `0718870` ⊂ `9b121dc`, `4bd3a72`, `6546fdf`; `b87da81` ⊂ `44fe0b2` (8.18) i wszystkich dalszych). Po łatkach nikt nie zmieniał tych plików (`git log d11df95..b77f978 -- PointerInput.cs PointerStroke.cs` daje tylko `f8af060` i `0718870` z 8.15, a `HitClipWindow` jest nietknięte; `ClipCursorGate.cs` i `InputHub.cs` bez commitów po `0718870`; kontrola D-pada bez commitów po `b87da81`). E2E 8.17 biegło na `6546fdf`, którego kod produktu równa się `master` (`git diff 6546fdf b77f978 -- src tools web` różni się tylko w `Tile.test.tsx` i `focus.test.ts`), i oba przebiegi dały kod 0; w `osk-netflix-evidence-20261115-064133` krok 4.6 ma cztery rogi z `reached true`, `pageClicks 0`, `closed 0`, `pointerEntries 0`, krok 7 kursor w (2,2) bez podglądu i `preview-control` z `previewOpen true`, `end-replay` z zerami; te same rekordy rogu (`up-right` z `pageClicks 0`, `closed 0`), kursora po Back w (2,2) i zera `end-replay` mają przebiegi 8.15 #2 (`-030448`), 8.16 #2 (`-045006`) i 8.14 (`-052030`). **Werdykt: luka 8.18 (i tak samo 8.15, 8.19) jest pokryta dla regresji tego, co kontrole mierzą.** Nie pokryte na żywo: strażnik skali regionu (`null` przy innej skali, DW-273; UM760 ma jeden monitor), odroczenie parkowania w callbacku hooka przy poruszanym kursorze (DW-276), werdykt `outside` i reguła nazw klawiszy poza głośnością (DW-270, DW-271). 8.16 zrobiło to dobrze: przegląd zmienił `src/`, więc E2E powtórzono (#2 na `9b121dc`). *Odbiór* (rogi, zamknięcie z ruchem żyroskopu); proces: A14.

### Decyzje AD i UX w trakcie budowy

- **R3-F8. 8.16 i 8.17 stanęły na planie, bo slicing zostawił decyzje AD i UX na budowę; koszt był mały, bo zatrzymał je plan.** 8.16: plan `blocked` na AD-8/AD-9 (`ae2dc42`, 04:39), Winston `2a8aed0` (04:47), ponowienie od `c4bf568`; R15 wymagał OK `repeat` w `osk` i przytrzymania myszy, których AD-8 nie miało, a Notes epiki zapisały tylko lukę EXPERIENCE („wpis nie czeka na Sally”), nie AD. 8.17: plan `blocked` na luce intencji (`4e4db67`, 06:35), Sally `8adc57c` (06:41), Winston `4159e10` (06:49), plan #2 gotowy `d1e0c15` (07:31); R16 („nazwany stan niedostępności”) dodawał stan, którego nie było w AD-10, EXPERIENCE ani DESIGN. Pierwsze próby kosztowały 5,5 min i 3,01 USD (8.16) oraz 3,8 min i 2,55 USD (8.17) (BM). Precedens istniał: 2026-11-13 Sofia przy sprawdzeniu zestawu kazała Winstonowi dopisać DW-227 do AD-8/AD-9 i Backspace do AD-1 *przed* startem wpisów 8 i 5 (Notes epiki). 8.15 nie stanęło: zmianę AD-8 zrobiła budowa jako „Zmianę AD w budowie” (P8.15 decyzja 3), czyli zgodnie z regułą. **Wniosek dla Sofii:** decyzje zapadły późno, ale nie za późno; przy slicingu remediacji wymaganie, które dodaje stan, regułę trybu albo zachowanie nieopisane w AD lub UX, idzie do Winstona i Sally przed startem wpisu, jak 2026-11-13. *Przyjąć*; proces: A15.
- **R3-F9. „Niedostępne” to nowy stan produktu w pięciu dokumentach, a nie poprawka tej epiki.** `AppLifecycleState.Unavailable` (AD-10 „Typ bez hosta”, `ARCH:461-478`), wpis `info` bez `warn` (AD-14 „Wejście w `Unavailable`”, `ARCH:660`), wartość `unavailable` w kontrakcie (AD-16 `state`, `ARCH:713`), EXPERIENCE State Patterns i Tile/AppMenu (`EXPERIENCE.md:87,96,117-123,380`), DESIGN chip `block` „Niedostępne” (`DESIGN.md:242-244,515-517`). Skutki poza epiką: dotyczy też kafelków `native`; epic-moonlight-native musi zdjąć stan dla typów, którym da host, i rozstrzygnąć przypadek hosta bez klienta (`ARCH:478`); stan nie ma wyjścia z Shella aż do restartu MediaStation (EXPERIENCE „Wyjście”), co jest decyzją (auto) do pokazania użytkownikowi. Rozbieżności: (a) Done when 10 i R16 mówią „„Zamknij” kończy się od razu”, a w produkcie AppMenu na `Unavailable` się nie otwiera, więc „Zamknij” nie istnieje (E2E 8.17 wiersz 5: „not-applicable”, `CloseApp` tylko w testach); (b) EXPERIENCE i AD-10 różnią się o `RestartApp` (DW-283, Sally); (c) DW-266 i DW-36 nie dostały `Update` z 8.17 (status `open`, brak wpisu; diff `60feb03` dopisuje tylko DW-281–DW-283). *Odbiór* (stan „Niedostępne”); (a) i (c): uzgodnienie przez Sofię (A1).

### Proces, rejestr i przegląd

- **R3-F10. Niezależny przegląd 8.15 znalazł główny defekt rundy, choć budowa ustawiła flagę przeglądu na `false`.** Plan 8.15 zapisał `followup_review_recommended: true` (decyzja 7: nowy efekt Win32 w ścieżce hooka, wyścig wątków), a dev przestawił flagę na `false` regułą Finalize (jeden `medium` patch; P8.15 Auto Run Result, frontmatter `:15`). Przegląd i tak biegł (BM: `review #1` 8.15; przyczyny uruchomienia plan nie zapisuje) i znalazł, że parkowanie kursora w callbacku `WH_MOUSE_LL` cofa przepuszczony ruch, czyli R14 nie działałby przy żyroskopie w ruchu; E2E tego nie widziało (P8.15 Independent review, „Główne znalezisko”). Od `5bc01b0` (00:20, decyzja użytkownika 2026-11-15) flaga jest jedynym wyzwalaczem przeglądu. *Przyjąć* (zapis faktu); decyzja o regule należy do użytkownika: Open.
- **R3-F11. Lekcja L1 wraca czwarty raz:** frontmatter `deferred` żadnego z sześciu planów nie wymienia DW założonych przez niezależny przegląd (P8.19 `[]` przy DW-270–272; P8.18 jeden wpis przy DW-273–275; P8.15 `[]` przy DW-276, 277; P8.16 `[]` przy DW-278–280; P8.17 `[]` przy DW-281–283). Brief przeglądu w `fp-orchestrator` (`references/ticket.md:45`) każe pisać DW do rejestru i triaż do planu, ale nie do frontmattera. *L1 bez zmian, z tym dowodem* (A16).
- **R3-F12. Lekcja L3 zadziałała w tej rundzie:** w dodanych liniach `src`, `tests`, `tools`, `web` znaki polskie występują tylko w cytatach etykiet UI i tytułów AD w komentarzach angielskich („Usuń”, „Narożniki”), bez zdań po polsku (`git diff 0327e14 b77f978 | grep` diakrytyków). *Przyjąć.*
- **R3-F13. Niestały test App.Tests (R2-F6) wystąpił trzeci raz, a 8.18 znalazło prawdopodobną przyczynę.** Przegląd 8.19 miał jeden czerwony test w pierwszym pełnym przebiegu, nazwa ucięta (P8.19 Independent review); budowa 8.18 złapała jednorazowe `ArgumentOutOfRangeException` w `PackagePart.CleanUpRequestedStreamsList` przy równoległym ładowaniu XAML okna OSK i dała `[Collection("ForegroundHarness")]` klasom okna (P8.18 Implementation Notes). Dziś wszystkie cztery klasy, które tworzą `OskWindow` (`OskKeyShapeTests`, `OskWindowCornerClickTests`, `OskWindowHarnessTests`, `OskWindowHitTestTests`), są w tej kolekcji, a późniejsze pełne przebiegi są zielone (3730, 3793, 3801, 3822). DW dla niestałego testu nadal nie istnieje (R2-F6 przypisało go Sofii). *Odroczyć* (A1: DW z tą hipotezą, zamknięcie po kilku czystych przebiegach).
- **R3-F14. DW-262 (krok 13 D-pada) nie wrócił:** krok 13 bez problemu w 10 przebiegach `check-netflix-dpad.ps1` rundy z kodem 0 (plan 8.19 `-234059`, `-234651`; E2E 8.19, 8.18, 8.15 ×2, 8.16 ×2, 8.14, 8.17), w dwóch przebiegach z wstrzykniętą głośnością (`-000126`, `-004346`: problemy tylko w kroku 11) i w S2 odbioru. *Odroczyć* (Sofia przy zamknięciu: obserwacja do zamknięcia jako niepowtórzona albo zostaje).
- **R3-F15. Metryki budowy remediacji (BM, `build_metrics.py summary`, wiersze 8.14–8.19 bez 8.13).** Razem 99,53 USD równoważnika API: przegląd 37,36 (5 sesji), plan 29,75 (8), dev 24,81 (7), E2E 3,50 (8), Ticket lead 4,11 (8). Najdroższe wpisy: 8.16 (24,45 z próbą zablokowaną), 8.19 (20,43), 8.15 (19,51); najtańszy 8.14 (6,02). Plan 8.19 trwał 51,7 min, bo rozpoznanie zrobiło 8 żywych przebiegów. Udział w limicie 5 h liczony na etapie `ticket` obejmuje etapy w nim zagnieżdżone, więc nie sumuje się z resztą. *Przyjąć* (zapis).
- **R3-F16. Drobne:** P8.14 „E2E checks” podaje „05:19-05:30 (czas lokalny)”, a folder `osk-netflix-evidence-20261115-052030` i commit `1bddacb` (06:29 lokalnie) wskazują, że to czas UTC. *Przyjąć.*

### Przegląd granic wpisów (diff `0327e14..b77f978 -- src`, `web/shell/src/tileView.ts`)

Każdy wpis miał przegląd własnej gałęzi (dev thorough, a 8.19, 8.18, 8.15, 8.16, 8.17 także niezależny), więc retro nie powtarzało soczewek na całym diffie. Zakres zawężony do granic, których żadna sesja nie widziała: bramka rogów 8.18 wobec przytrzymania myszy 8.16, odsunięcie i przywrócenie kursora 8.15 wobec bramki kliku 8.18 i przytrzymań 8.16, `repeat` OK w `osk` 8.16 wobec zmiany trybu, `Unavailable` 8.17 wobec OSK i strażnika „inna aplikacja jest aktywna”, promień 8.14 wobec trafień kursora. Przegląd zrobił subagent tej sesji (tylko odczyt kodu), a ustalenie niżej sprawdziłem u źródła. **Nie sprawdzone tym przeglądem:** `tools/` (zmiany kontroli z 8.19, 8.18, 8.15, 8.16 pokryły ich przeglądy i E2E), testy, dokumenty.

- **R3-F17. Odroczone przywrócenie kursora zostawia pierwszy klik po ponownym otwarciu OSK bez bramki (8.15 × 8.18; major, blokuje odbiór).** Po zamknięciu OSK pilotem kursor jest odsunięty (`_parkedAt` ustawione). Gdy przy ponownym otwarciu pierwsze zdarzenie myszy w callbacku hooka zastaje `Current is null`, `ClipCursorGate.Apply(..., inPointerHook: true)` woła `Defer()` i zwraca `Unchanged` bez `ClipCursor` (`src/MediaStation.App/Platform/Input/ClipCursorGate.cs:191-196`, łatka przeglądu 8.15 `0718870`). Hook podaje polityce `_pointer.Clip`, czyli `_clipGate.Current` = `null` (`PointerInput.cs:93`, `InputHub.cs:381-383`), a `outsideClip` wymaga `clip is { } rectangle` (`src/MediaStation.Core/Input/InputPolicy.cs:390-392`), więc wciśnięcie dostaje `PassDecision`: ani reguła prostokąta, ani reguła regionu 8.18 (`LandsOnWindow == false`) nie działają. Sekwencja: Back albo „Gotowe” z pilota zamyka OSK, synchronizacja poza hookiem odsuwa kursor do (2,2); OSK otwiera się znowu (`Keyboard` albo `textFocus`), a synchronizacja routingu mierzy okno, które jeszcze się nie pokazało (`WindowOskPort.OnShow` biegnie z kolejki portu na wątku okna, a pokazanie okna robi WindowManager, podczas gdy wiersz routingu jest zapisywany od razu), więc clip i przywrócenie czekają na następne zdarzenie; jeśli tym zdarzeniem jest wciśnięcie lewego przycisku (OK pilota w trybie myszy żyroskopu to klik, P8.18 Intent i `T` wpis 18; mysz w spoczynku), klik przechodzi do strony w (2,2), `mousedown` zdejmuje fokus z pola, a `textFocusLost` zamyka OSK, czyli dokładnie objaw DW-265, który 8.18 usunęło. Przed `0718870` to samo wciśnięcie zakładało clip w callbacku i było oceniane wobec świeżego prostokąta. Odroczenie nie sprawdza, czy przywrócenie w ogóle nastąpi (wystarczy `_parkedAt`, które nie wygasa, DW-277); luka trwa do timera `CursorSyncTimerId` (ok. 10–16 ms od pierwszego zdarzenia myszy), a `Keyboard` z pilota jako HID nie woła `SyncClip`. Test `ClipCursorGateTests.cs:993` sprawdza, że `Current` jest `null` po odroczeniu, ale żaden test nie łączy tego z bramką kliku; krok 7 kontroli zamyka i nie klika od razu po ponownym otwarciu. **Pewność:** ścieżka kodu przeczytana od hooka do decyzji (potwierdzone); że synchronizacja routingu zastaje okno jeszcze niewidoczne i że pierwszym zdarzeniem jest wciśnięcie, jest prawdopodobne, nie zmierzone. *Teraz:* remediacja R3-R1.
- **Sprawdzone i czyste:** wciśnięcie połknięte w rogu (8.18) nie dochodzi do WPF, a jego zwolnienie połyka `_swallowedButtons`, więc przytrzymanie 8.16 nie startuje; przeciągnięcie w róg daje `MouseLeave` i kończy przytrzymanie (samo `mouseup` do strony to DW-274). Zamknięcie OSK w trakcie przytrzymania: `OnHide` → `ResetPointer` → `UpdateHoldTimer` anuluje timer, a tick między zamknięciem w Orchestratorze a schowaniem okna odrzuca `IsUnusable` w `OnHoldElapsed`; przywrócenie z wciśniętym przyciskiem daje tylko ruchy, a pierwszy komunikat po `Show` jest bazą, więc nie wywoła długiego kliku ani kasowania. `repeat` OK po wyjściu z `osk`: `SyncMode` czyści siatkę, a `repeat` w drodze trafia na `_osk == null` (w `app` `PageKeyOf(Ok, Repeat)` jest `null`, w `shell` `IsShellAction(Ok, Repeat)` fałsz), szybkie `osk→app→osk` czyści `_okSeries` w `Show`. `Unavailable`: OSK otwiera się tylko nad `Foreground`, Shell nie wysyła Intentu dla kafelka `unavailable`, gałąź przed `AnotherAppIsActive` publikuje tylko snapshot. Promień 28 (8.14) zmniejsza przerwy między klawiszami, a region okna (`OskPanelRadius` 22) się nie zmienił, więc 8.18 bez wpływu. Timery `CursorSyncTimerId`, `DeadlineTimerId` i `DispatcherTimer` OSK są rozdzielne i zabijane przy zamknięciu.

## R3 Weryfikacja zachowania

Żywych przebiegów w tej rundzie retro nie było (brief). Werdykt opiera się na E2E wpisów: ostatnie (8.17, `6546fdf`) biegło na kodzie produktu równym `master` (R3-F7) i obie kontrole dały kod 0.

| Kontrola | Kod / wynik | Dowody | Wersja |
|---|---|---|---|
| `tools/check-osk-netflix.ps1` | 0, PASS: krok 4 `cursor-center` `ok` 0 px, 4.6 cztery rogi bez kliku strony, 4.7 i 4c przytrzymania, 7 kursor (2,2) bez podglądu, `preview-control` true, krok 8 zera | `osk-netflix-evidence-20261115-064133` | `6546fdf` (kod = `master`) |
| `tools/check-netflix-dpad.ps1` | 0, PASS, kroki 1–17 (15 nie dotyczy bez `-EpisodePrompts`) | `netflix-dpad-evidence-20261115-064506` | `6546fdf` |
| Kafelek `moonlight-pc` bez hosta na opublikowanym produkcie | jeden `appStateChanged notRunning→unavailable` `info`, zero `warn`; chip „Niedostępne” na zrzucie | `e2e-8.17-20261115-065055` | `6546fdf` |
| Kontrole z wstrzykniętym wejściem (`moving`, `device`) | 1, zgodnie z planem, z nazwaną przyczyną | `-004054`, `-004346` | `ad87a0c` (przed łatkami `b87da81`) |
| `dotnet test` | 3822/3822; `npm test` 1990/1990 | P8.17 Independent review | `c994af8` (kod C# = `master`) |
| `tools/check-netflix-pause.ps1` | nie biegła w rundzie (DW-166, DW-230); `git diff --stat c1c2292 b77f978 -- web/page` pusty | — | — |

## R3 Realizacja poprzednich rund

| Pozycja (właściciel) | Wylądowało? | Źródło |
|---|---|---|
| R2 A1: porządki rejestru, właściciele DW-259–262, DW dla R2-F6 (Sofia przy zamknięciu) | jeszcze nie (zamknięcia nie było) | brak DW niestałego testu (R3-F13); DW-259–262 `open` |
| R2 A2: DW-260, DW-261, `ARCH:714` (Winston) | nie | DW-260, DW-261 `open`; „Nie ma osobnego projektu testów App” nadal w `ARCH:744` |
| A3, A4 (sweep następnej epiki zmieniającej OSK) | nie (poza rundą) | — |
| L1 `deferred` jako merge check (Smithy) | nie, czwarte wystąpienie | R3-F11 |
| L2 bramka pauzy z diffu (Sofia, Build lead) | tak w praktyce | każdy plan rundy sprawdza `git diff --stat <baza> -- web/page` (np. P8.18, P8.17) |
| L3 polskie komentarze (Build lead) | tak w skutku, bez linta | R3-F12 |
| L4 pozycje skillowe (Orchestrator) | częściowo | `5bc01b0` zmienił regułę przeglądu (A6 starego retro odwrócone decyzją użytkownika) |
| R2 lista odbioru | wykonana w ODB | S1–S35; werdykt „not accepted” |

## R3 Action items

### Remediacja przed odbiorem

Jedna pozycja (Orchestrator odsyła ją do Sofii jako wpis remediacji; to `bug` w drodze wskaźnika okna OSK, po 8.17 w tym samym torze co 18 → 15).

- **R3-R1 (Sofia: wpis remediacji w epic-osk, `bug`, `risk high`, niezależny przegląd w Notes wpisu; budowa sama poprawia AD-8 według „Zmiany AD w budowie”, bo to wykonanie zapisanej reguły „klik poza oknem OSK w `osk` jest połykany”): pierwszy klik po ponownym otwarciu OSK jest oceniany bramką kliku także wtedy, gdy przywrócenie kursora i clip są odroczone z callbacku hooka (R3-F17).** Gdy `ClipCursorGate` odracza przywrócenie i clip w callbacku myszy, wciśnięcie w tym samym zdarzeniu nadal jest połykane, jeśli ląduje poza prostokątem zmierzonego okna OSK albo poza jego regionem (np. polityka dostaje zmierzony prostokąt odroczonego clipu zamiast `null`, albo odroczenie dotyczy tylko ruchu, a wciśnięcie zakłada clip od razu); odroczenie zachodzi tylko, gdy przywrócenie naprawdę nastąpi. Reszta zachowania 8.15 bez zmian (ruch kursora nigdy w callbacku hooka, przywrócenie przed `ClipCursor`). Weryfikacja: test na prawdziwych `PointerInput` i `ClipCursorGate` z odroczeniem: po odsunięciu kursora i nowym wierszu `osk` pierwsze zdarzenie w hooku to `WM_LBUTTONDOWN` w punkcie odsunięcia, a decyzja to `Swallow` z połkniętym zwolnieniem (pada na `b77f978`); ten sam test z wciśnięciem w regionie okna przechodzi; w `check-osk-netflix.ps1` krok 7 po każdej rundzie otwiera OSK znowu i od razu, bez ruchu, klika w punkcie odsunięcia: OSK zostaje otwarta, `pageClicks 0`, brak `textFocusLost`; potem raz `check-osk-netflix.ps1` i `check-netflix-dpad.ps1` z kodem 0. Kontrola pauzy nie biegnie (`web/page` bez zmian).

### Proces (właściciel, proponowane, nie zastosowane)

- **A9 (Smithy: `fp-acceptance`; sesja następnego odbioru):** kontrole S1 i S2 biegną z pilotem odłożonym i myszą w spoczynku (warunek DW-268 z 8.19); problem `moving` albo klawisz `device` to powtórzenie przebiegu, nie werdykt o produkcie; wstrzykiwane części pokazu z pilotem odłożonym, bo strzałki, OK i Back pilota są w logu `source=keyboard` (R3-F1).
- **A10 (Sofia przy `verify`, Smithy: `fp-e2e`):** token DESIGN przeniesiony na inną platformę (CSS → XAML) ma test wyrenderowanej semantyki, nie równości z tokenem; E2E z zrzutem komponentu porównuje go z mockupem i nazywa atrybuty (kształt, promień, fokus) (R3-F2).
- **A11 (Smithy: soczewka verification-gap w briefie przeglądu; Sofia przy `verify`):** przegląd kontroli pyta, co kontrola robi między krokami produktu; krok, który ustawia stan, za który odpowiada produkt (pozycja kursora, fokus), najpierw mierzy go bez ingerencji (R3-F3).
- **A12 (to retro, `bmad-retrospective`; Orchestrator):** ustalenie przeglądu odroczone przez retro, które dotyczy przepływu odbioru, trafia na listę odbioru jako oczekiwana obserwacja albo do remediacji przed odbiorem (R3-F4).
- **A13 (to retro; Smithy: `fp-acceptance`):** przed wpisaniem scenariusza na listę odbioru sprawdzić, czy opublikowany produkt może go wykonać (mapa hostów `HostSelection`, `apps.json`); niewykonalny to „nie dotyczy” z powodem od razu (R3-F5).
- **A14 (Smithy: `fp-orchestrator` `references/ticket.md`, decyzja Orchestratora):** po przeglądzie, który zmienił `src/` albo `tools/check-*`, Ticket lead uruchamia E2E jeszcze raz (jak 8.16) albo plan zapisuje jawnie, które późniejsze E2E na `master` to pokryje i czego nie (R3-F7). Łatka przeglądu, która dodaje nową gałąź na wspólnym stanie (tu odroczenie clipu w `0718870`), dostaje test, że reguły innych wpisów na tym stanie dalej działają (tu bramka kliku 8.18), bo E2E w bezruchu tej gałęzi nie przejdzie (R3-F17).
- **A15 (Sofia przy slicingu i sprawdzeniu zestawu):** nowe wymaganie, które dodaje stan, regułę trybu albo zachowanie nieopisane w AD lub UX, idzie do Winstona i Sally przed startem wpisu (precedens 2026-11-13) (R3-F8).
- **A16 (Smithy: brief przeglądu w `references/ticket.md`):** sesja przeglądu dopisuje DW, które założyła, do frontmattera `deferred` planu (L1, R3-F11).

### Dla Sofii przy zamknięciu (dopiski do A1)

- Done when 10 i R16: „„Zamknij” kończy się od razu” wobec AD-10 (AppMenu na `Unavailable` się nie otwiera); propozycja: „„Zamknij” i restart, gdy dotrą, kończą się w jednym kroku pętli; w Shellu kafelek `Unavailable` nie ma AppMenu” (R3-F9 (a), uzgodnienie specyfikacji z dowodem E2E 8.17 wiersz 5).
- `Update` DW-266 i DW-36 z wynikiem 8.17 (stan `Unavailable`, brak `warn`), właściciel reszty: epic-moonlight-native (R3-F9 (c)).
- Właściciele DW-262–DW-283 według tabeli „R3 Stan DW”; DW dla niestałego testu App.Tests z hipotezą 8.18 (R3-F13).

### Dla Winstona i Sally (proponowane)

- Winston: DW-273 (cichy powrót do reguły prostokąta), DW-274 (ruch i kółko w rogu), DW-279 (granica serii kasowania), DW-282 (wiązanie zbioru hostów) obok DW-260, DW-261 z rundy 2 i `ARCH:744`.
- Sally: EXPERIENCE dla długiego kliku myszy i powtarzanego „Usuń” (Notes epiki, „Open (2026-11-15)”) oraz DW-283 (`RestartApp` w `Unavailable`).

## R3 Stan DW-262–DW-283

Bez sortowania (to robi Sofia przy zamknięciu); stan z `deferred-work.md` na `b77f978`.

| DW | Stan | Właściciel w rejestrze | Uwagi retro |
|---|---|---|---|
| DW-262 | open | następna zmiana ścieżki Back / Winston (AD-8) | nie wrócił w 10 przebiegach i S2 (R3-F14) |
| DW-263 | closed (8.15) | — | warunek powrotu w odbiorze: podgląd albo kursor w OSK przy poruszanym żyroskopie |
| DW-264 | open | Sofia, Sally, Winston | zbudowane w 8.16, zostaje do odbioru |
| DW-265 | closed (8.18) | — | warunek powrotu: S27 powtórzone w odbiorze |
| DW-266 | open | epic-moonlight-native, Sofia | brak `Update` z 8.17 (R3-F9 (c)) |
| DW-267 | closed (8.19) | — | przyczyna w kontrolach; S2 jako kształt (R3-F1) |
| DW-268 | open | Sofia, Smithy (`fp-acceptance`) | warunek S1/S2 dopisany w 8.19; A9, A13 |
| DW-269 | open | Sally, bmad-build | zbudowane w 8.14, zostaje do oceny wzrokowej |
| DW-270, 271, 272 | open | bmad-build | z przeglądu 8.19 (kontrole) |
| DW-273 | open | Winston (AD-14), bmad-build | z przeglądu 8.18 |
| DW-274 | open | Winston (AD-8), bmad-build | z przeglądu 8.18 |
| DW-275 | open | fp-e2e | krok 4.6 na kodzie bez poprawki |
| DW-276 | open | bmad-build, fp-e2e | zamknięcie z poruszanym kursorem; odbiór |
| DW-277 | open | bmad-build | tolerancja przywrócenia ±1 px; odbiór (dryf żyroskopu) |
| DW-278 | open | bmad-build, Winston | czas myszy z wątku okna |
| DW-279 | open | Winston, bmad-build | seria po pustym polu, `foreground` |
| DW-280 | open | bmad-build, fp-e2e | brak kroków żywych dla trzech przypadków 8.16 |
| DW-281 | open | bmad-build | nieosiągalne dziś |
| DW-282 | open | bmad-build albo Winston | test tekstu źródła |
| DW-283 | open | Sally | EXPERIENCE wobec AD-10 |

Zamknięte w rundzie: DW-263, DW-265, DW-267. Otwarte: 19 (DW-262, 264, 266, 268–283). „Następna epika” bez nazwy nie występuje; nazwane właścicielami są role, nie epiki, więc przypisanie epiki zostaje Sofii.

## R3 Rekordy decyzji

Test ADR (trudne do odwrócenia, zaskakujące bez kontekstu, prawdziwy kompromis, niezapisane jako ADR) spełnia jedna decyzja rundy; tryb bez nadzoru tylko ją proponuje, nic nie zapisano.

- **adr-app-type-without-host-is-unavailable-not-failed** — typ aplikacji bez hosta w tej wersji to osobny stan `Unavailable` (spoczynek bez wyjścia z Shella do restartu MediaStation), a nie `Failed` z powodem ani ukryty kafelek (Winston `4159e10`, Sally `8adc57c`, P8.17 Design Notes „Odrzucone tam: `ErrorCode.HostMissing`, powód w `Failed`, ukrycie kafelka”; commit `6546fdf`). Miejsce: obok `src/MediaStation.Core/Orchestrator/Orchestrator.Launch.cs`. Powód z dokumentów: `Failed` kazałby Shellowi rozgałęziać każdą regułę błędu (OK → AppMenu, `warn` przy wejściu, AD-14) (`EXPERIENCE.md:380`). Zatwierdzone: nie (headless). Uwaga: decyzja jest już opisana w AD-10, więc ADR może być zbędny, jak w rundzie 1.

Pozostałe decyzje rundy (próby kursora i nazwy klawiszy w kontrolach 8.19, bramka regionu 8.18, odsunięcie kursora 8.15, `repeat` OK w `osk` 8.16, promień 28 w słowniku 8.14) są zapisane w AD-8, AD-9 i planach jako „Zmiana AD w budowie” albo decyzje planów i są odwracalne.

## R3 Werdykt odbioru

**rejected** (kryteria zadeklarowane; werdykt maszynowy bez decyzji człowieka, nie odbiór użytkownika).

Powód jedyny: R3-F17 stoi nierozwiązane. Pierwszy klik po ponownym otwarciu OSK po odsunięciu kursora może przejść do strony i zamknąć klawiaturę z `textFocusLost`, co łamie R5 („klik poza OSK jest połykany”) i Done when 3 oraz wraca dokładnie z objawem DW-265, który użytkownik zgłosił w S27, a 8.18 usunęło; pozycje 4 i 5 listy odbioru (ponowne otwarcie, OK pilota w trybie myszy) są sekwencją, która go wyzwala. Po remediacji R3-R1 i jej weryfikacji epika spełnia kryteria na bieżącej maszynie z pozycjami otwartymi niżej (accepted-with-open-items). Decyzja człowieka (Orchestrator lub użytkownik) może werdykt uchylić, uznając R3-F17 za odroczone; wtedy lista odbioru zostaje bez zmian, a pozycja 5 ma oczekiwać możliwego zamknięcia przy pierwszym kliku po ponownym otwarciu.

Wszystkie 19 wpisów `done`. Kryteria:

| Done when | Stan na bieżącej maszynie | Dowód | Zostaje na odbiór |
|---|---|---|---|
| 1, 2, 4, 6 | spełnione jak w rundach 1 i 2; regresji brak | E2E 8.14–8.19: `check-osk-netflix.ps1` i `check-netflix-dpad.ps1` kod 0, ostatnie na `6546fdf` = kod `master` | J3 na TV skrótem |
| 3. Jeden fokus, kursor w oknie OSK | spełnione dla zmierzonych dróg, w tym rogi (4.6); **niespełnione w sekwencji R3-F17** | `-064133` krok 4, 4.6; R3-F17 z kodu | po R3-R1: rogi i ponowne otwarcie żyroskopem (lista 4, 5) |
| 5. Tekst nie w logach | spełnione | krok 8 zera we wszystkich E2E rundy; ODB S32 (pomiar OSK) zera | S32 na nowo bez globalnego FORBID |
| 7. `foreground` `SendInput` Unicode | spełnione testami (bez zmian od 8.7) | `dotnet test` 3822/3822 | część `moonlight` w epic-moonlight-native |
| 8. Vitest `childList`, bramki D-pada i pauzy | spełnione; pauza „nie dotyczy” z powodem (`web/page` bez zmian od `c1c2292`) | E2E rundy; `git diff --stat c1c2292 b77f978 -- web/page` pusty | DW-230, DW-262 obserwacje |
| 9. Kursor po zamknięciu, długi klik, powtarzane „Usuń” | spełnione na bieżącej maszynie (kursor w bezruchu) | `-064133`: `cursor-after-*` (2,2) bez podglądu, `cursor-long-click`, `cursor-hold-delete`, `ok-hold-delete` | żyroskop w ruchu (DW-276, DW-263 warunek), ocena (c)/(d) |
| 10. Kafelek bez hosta bez `warn`, „Zamknij” od razu | spełnione dla wejścia; „Zamknij” niedostępne w Shellu (AD-10), `CloseApp` w jednym kroku tylko w testach | E2E 8.17 wiersze 3–5 | stan „Niedostępne” (lista 7); uzgodnienie brzmienia (Sofia) |

R1–R16: R14, R15, R16 spełnione z dowodem jak wyżej; R5 niespełnione w sekwencji R3-F17; pozostałe jak w rundzie 2. Otwarte pozycje DW-262–DW-283 mają właściciela (tabela „R3 Stan DW”) i nie blokują.

## R3 Lista odbioru (dla `fp-acceptance`, UM760; zastępuje listy rund 1 i 2)

Odbiór po remediacji R3-R1 i jej scaleniu (werdykt `rejected` do tego czasu), na `master` z tą poprawką. Warunek przebiegu: pilot odłożony i mysz w spoczynku przy kontrolach i wstrzykiwanych częściach pokazu (A9, DW-268); scenariusze z ręką użytkownika osobno. Pozycje z ODB, które przeszły i których runda 3 nie zmieniła (S4–S16, S18–S21, S25, S28, S31, S34, S35), wystarczy pokazać skrótem jako regresję.

1. **S1 na nowo: `tools/check-osk-netflix.ps1`** kod 0; krok 4 `cursor-center` `verdict ok`, krok 4.6 cztery rogi bez kliku strony, krok 7 kursor poza OSK bez podglądu. Problem `moving` znaczy ruch z ręki: powtórzyć przy odłożonym pilocie (8.19, DW-267, DW-271).
2. **S2 na nowo: `tools/check-netflix-dpad.ps1`** kod 0, kroki 1–17. Klawisz `device` nazywa klawisz i krok: zapisać nazwę, bo przyczyna S2 z 2026-11-14 jest tylko zgodnym kształtem (R3-F1); krok 13 to nadal obserwacja DW-262.
3. **Kształt klawiszy (8.14, DW-269): ocena wzrokowa na TV** z 3 m: litery, „Usuń”, „Spacja”, „123”, „Gotowe”, warstwa cyfr, rząd wariantów i `focus-pill` to pozioma kapsuła, kropki wariantów wewnątrz.
4. **Kursor po zamknięciu (8.15, DW-263, R14):** kursor żyroskopu nad kartą wyników w oknie OSK, zamknięcie „Gotowe”, Back, Home i zdjęciem fokusu: brak podglądu, kursor w lewym górnym rogu; to samo **z żyroskopem w ruchu w chwili zamknięcia** (warunek powrotu DW-263, DW-276); ponowne otwarcie: kursor wraca w okno klawiatury (DW-277).
5. **Klik i OK w rogach (8.18, DW-265):** kursor żyroskopu w każdym z czterech rogów, OK pilota i klik myszy: klawiatura zostaje, pole bez zmiany (powtórzenie S24 i S27 uwagi 1; warunek powrotu DW-265). Do tego **pierwszy klik zaraz po ponownym otwarciu** (zamknięcie Backiem z pilota, otwarcie, od razu OK pilota w trybie myszy bez ruszania żyroskopem): klawiatura zostaje otwarta (R3-F17, R3-R1).
6. **Długi klik i przytrzymania (8.16, R15, DW-264, DW-241, DW-242):** długi klik myszy albo żyroskopu na literze z wariantami otwiera rząd bez litery bazowej; przytrzymane „Usuń” kasuje seryjnie z OK pilota i z przycisku myszy, puszczenie kończy serię; przytrzymane „Gotowe” i litera bez wariantów nic nie robią. **Decyzja do potwierdzenia: S27 (c) „zmienić” wygrało z (d) „nic” na „Usuń”** (Notes epiki, 2026-11-15 (auto), Sofia).
7. **Kafelek PC „Niedostępne” (8.17, R16, Done when 10):** OK na kafelku `moonlight-pc` daje od razu chip „Niedostępne” i linię „Jeszcze nie w tej wersji”, bez „Uruchamiam…” dłużej niż chwilę; long OK nie otwiera AppMenu; fokus schodzi z kafelka swobodnie; w logu tylko `appStateChanged … to: unavailable` `info`, zero `warn`. **Decyzja do pokazania:** stan trwa do restartu MediaStation i nie ma „Zamknij” (AD-10, EXPERIENCE „Wyjście”).
8. **S32 na nowo (prywatność, Done when 5):** liczone tylko na wpisach OSK (bez globalnego FORBID), skan surowych linii bez ścieżek profilu użytkownika (DW-268 punkt 4, Notes epiki 2026-11-15); wymagane zera jak w S32 z 2026-11-14 plus `preOpenActions` jako pomiar DW-261.
9. **S33 na nowo (cichy log):** globalnie, każdy dozwolony `warn` nazwany z przyczyną (`appIconMissing`); po 8.17 próba kafelka PC nie może dać `warn` ani `commandFailed`.
10. **S30: Klawiatura nad Moonlightem „nie dotyczy”** z powodem od razu: produkt nie ma hosta `moonlight` poza dev harnessem; DW-247, DW-248 i Done when 6–7 w części `moonlight` przechodzą do epic-moonlight-native (Notes epiki 2026-11-15).
11. **Prawdziwego PIN-u nie wpisywać przez OSK**, dopóki DW-260 nie jest rozstrzygnięty (bez zmian od rundy 2).
12. **Decyzje `(auto)` rundy 3 do uchylenia** (lista w „R3 Decyzje `(auto)` rundy”).

## R3 Decyzje `(auto)` rundy

Najpierw te, które użytkownik mógłby chcieć uchylić:

- 2026-11-15, Sofia (Notes epiki): kolizja S27 (c)/(d) na „Usuń” rozstrzygnięta na korzyść (c); R5 (clip w trakcie wpisywania) zostaje, choć użytkownik ocenił go jako mało potrzebny.
- 2026-11-15, Winston i Sally (`4159e10`, `8adc57c`): typ bez hosta to stan `Unavailable` bez AppMenu i bez wyjścia do restartu MediaStation; dotyczy też `native`.
- 2026-11-15, plan 8.15 decyzje 1–2: kursor po zamknięciu jest odsuwany do lewego górnego rogu monitora (+2 px), nie ukrywany; przy następnym clipie wraca, jeśli nikt nim nie ruszył.
- 2026-11-15, plan 8.18 decyzje 2–5: połykanie kliku w rogu w hooku zamiast zmiany kształtu okna; przy wyniku nieznanym albo regionie w innej skali zostaje reguła prostokąta (cicho, DW-273).
- 2026-11-15, plan 8.19 decyzje 2–4: ruch z innego źródła i klawisz spoza mapy są problemem kontroli (kod 1), nie „nie dotyczy”; produkt nadal przepuszcza do strony klawisze pilota spoza `input.json` (głośność), zgodnie z AD-8.
- 2026-11-15, Winston (`2a8aed0`) i build 8.16: OK `repeat` w `osk` po `long`; od progu zwolnienie przycisku myszy nie jest klikiem (Review 8.16, adversarial 12 odrzucone jako decyzja AD-8).
- 2026-11-15, Sofia: kolejność 19 → 18 → 15 → 16 → 14, 17 obok; bez nowego Refactor sweep; kontrola pauzy w żadnym wpisie (żaden nie zmienia `web/page`).
- 2026-11-15, przeglądy 8.18 i 8.15: DW-265 i DW-263 zamknięte bez żywej reprodukcji, z warunkiem powrotu do `open` w odbiorze.

Decyzje `(auto)` rund 1 i 2 obowiązują bez zmian; użytkownik nie uchylił żadnej z 12 w D1 odbioru.

## R3 Otwarte pytania

- Reguła przeglądu (R3-F10): od `5bc01b0` przegląd biegnie tylko przy fladze `followup_review_recommended`, a w 8.15 flaga `false` nie powstrzymała przeglądu, który znalazł główny defekt rundy. Czy reguła Finalize ma zachować `true` z planu, gdy plan nazwał ryzyko, którego nie sprawdzi E2E? To decyzja użytkownika (2026-11-15); retro podaje dowód.
- Czy stan „Niedostępne” bez wyjścia do restartu jest akceptowalny dla użytkownika (lista, pozycja 7)?
- Przyczyna S2 z 2026-11-14 (które klawisze) nie jest znana; rozstrzygnie ją dopiero następny przebieg z nazwą klawisza `device`, jeśli się powtórzy.

## R3 Założenia

- Epika wskazana jawnie, ta sama co w rundach 1 i 2; `tickets.py status`: 19/19 `done`, `pending_tickets` puste.
- Werdykt maszynowy **rejected** wydany bez decyzji człowieka, z jednego powodu (R3-F17); nie jest odbiorem użytkownika. Uznanie R3-F17 za blokujące to ocena retro: ścieżka kodu jest potwierdzona, wyzwolenie (okno jeszcze niewidoczne przy synchronizacji routingu, wciśnięcie jako pierwsze zdarzenie) prawdopodobne, nie zmierzone; łamie R5 i odtwarza objaw, który użytkownik odrzucił. Gdyby Orchestrator albo użytkownik uznali R3-F17 za odroczone, werdykt to accepted-with-open-items. Epikę zamyka dopiero „accepted” użytkownika po odbiorze na UM760, a zamknięcie robi Sofia.
- R3-F17 pochodzi z przeglądu granic zrobionego przez subagenta tej sesji; sprawdziłem je u źródła na `b77f978`: `ClipCursorGate.cs:191-196`, `PointerInput.cs:93`, `InputHub.cs:381-383`, `InputPolicy.cs:390-392`, `WindowOskPort.cs:338-365`, `ClipCursorGateTests.cs:993`. Pozostałe „sprawdzone i czyste” punkty przeglądu przyjęte z jego raportu ze źródłami, bez remediacji.
- Brak żywych przebiegów, testów i kontroli w tej rundzie retro (brief); dowody E2E i przeglądów wzięte z planów i sprawdzone na dysku dla `osk-netflix-evidence-20261115-064133` (`measurements.jsonl`: rekordy kroków 4, 4.6, 4.7, 4c, 7, `end-replay`) i z listy folderów dowodów 2026-11-15.
- Pokrycie luki dowodowej (R3-F7) to wniosek z przodków git i braku zmian w plikach po łatkach, nie z nowego przebiegu.
- Zakres planu 8.17 kończy się na HEAD `b77f978` (wywnioskowany); dwa scalenia przy ponowieniach 8.16 i 8.17 nie są zmierzone przez `git_evidence.py` (poza pierwszym rodzicem), ich treść pokrywają scalenia `05c5e6f` i `60feb03`.
- Ustalenia R3-F1–F6 opierają się na planach 8.14–8.19, DW i ODB; przyczyna S1 i S2 to wynik rozpoznania 8.19 (odtworzony kształt), nie powtórzenie odbioru.
- Każda pozycja „R3 Action items” i rekord decyzji są propozycjami; poza tym dokumentem nic nie zostało zastosowane ani zapisane.


# Runda 2: remediacja 8.13 (2026-11-14)

Retro bez nadzoru (`bmad-retrospective -H`), ran on UM760 (host `MEDIASTATION`, płyta `F7BSI`, model `EliteMini Series`; komenda z AGENTS.md, 2026-11-14). Tu uruchomione: `tickets.py status`, git, `git_evidence.py` (zakres rundy), odczyt źródła na `a2c4bf0`. Żywych przebiegów, testów i kontroli pauzy w tej rundzie nie uruchamiałem (decyzja Orchestratora 2026-11-14 (auto); uzasadnienie w „R2 Weryfikacja zachowania”). Nic nie wpisano w okna użytkownika.

## R2 Podsumowanie epiki

13 wpisów, wszystkie `status done`, `state done` (`tickets.py status`, 2026-11-14); `pending_tickets` puste, żaden wpis na `built`.

| Ref | Pozycja retro 1 | Zakres planu | Commity | Kod +/− | Merge / done | Niezależny przegląd |
|---|---|---|---|---|---|---|
| 8.13 (bug, risk high) | R1 (F25) | `6068847..a2c4bf0` (koniec wywnioskowany: HEAD, ostatni commit rundy) | 13 (1 merge, zmierzony) | +1044/−162 w 20 plikach `src`, `tests`, `tools` | `5c1b82b` / `a2c4bf0` | tak, sesja „Review 8.13”, łatki `2531aac` |

Commity rundy poza zakresem planu: `6068847` (Sofia: wpis 8.13), `ac2d85b` (staged builds w `fp-orchestrator`). W zakresie leży też `a3b6582` (poprawka `fp-orchestrator`, nie kod epiki). `2531aac` to kod napisany przez sesję Review.

Inwentarz: plik wpisu i plan 8.13 (Implementation Notes, Design Notes z decyzjami 1–6, Review Triage Log, E2E checks z trzema próbami, Independent review), Notes epiki (`6068847`), `T` (wpis 13 z decyzją Build leada), AD-9 i AD-13 z `.memlog.md`, DW-259–DW-262, foldery dowodów E2E (`osk-netflix-evidence-20261114-121843`, `-122712`, `-153904`; `netflix-dpad-evidence-20261114-122201`, `-123027`, `-123646`), `build-metrics.jsonl`. Brak zapisów sesji Nimbalyst, jak w rundzie 1.

## R2 Ustalenia

### Domknięcie F25 (sprawdzone w źródle na `a2c4bf0`, nie tylko w handoffie)

| Element | Stan | Źródło |
|---|---|---|
| Strzałki, OK i Back w `osk` nie zostawiają `action` | **zamknięte** | `src/MediaStation.Core/Input/LogActionSink.cs` `Deliver`: `return` dla `Up/Down/Left/Right/Ok/Back`, gdy `_routing.Current.Mode == InputMode.Osk`; Home i `Keyboard` zostają. `OrchestratorActionSink` wymaga `routing`, a `CompositionRoot.cs:400` podaje tę samą kopię `routing`, której używają `InputPolicy` i `InputHub` (`:411-414`) |
| `oskActionApplied` bez `kind` i `phase` | **zamknięte** | `src/MediaStation.App/Platform/Window/WindowOskPort.cs:427-434`: `showId`, `focusChanged`, `typed`, `deleted`, `close` |
| `TracingInputTarget` milczy w `osk` | **zamknięte** | `src/MediaStation.App/Platform/Input/TracingInputTarget.cs`: `keyEnter`, `keyTrace`, `hidTrace` tylko poza `osk`; `keyTraceFailed` bez kodu klawisza zostaje |
| Inne drogi logu | **czyste** | `OrchestratorLoop.LogOsk` (`OrchestratorLoop.cs:239-258`) loguje tylko `reason`, `showId`, `appId`; `CommandRouter` przekazuje `SendOskAction` do portu bez wpisu (`CommandRouter.cs:160-162`); `oskPointerApplied` bez pozycji (`WindowOskPort.cs:472-479`) |
| Test odtworzenia na prawdziwym sinku i porcie | **jest** | `WindowOskPortTests.The_typed_word_cannot_be_replayed_from_the_log_of_the_sink_and_the_port_in_osk_mode` (`OrchestratorActionSink` z `routing` i prawdziwy port); padł na `6068847` z 46 parami, które odtwarzały słowo (P8.13 Implementation Notes); `OrchestratorLoopTests.Once_the_keyboard_is_open_no_entry_of_any_source_carries_a_panel_key` (prawdziwa pętla, `CommandRouter`, `InputHubRoutingPort`, jedna kopia routingu; mutacja z osobną kopią daje czerwień); `CompositionRootStartupOrderTests` pilnuje wspólnej kopii; teoria parytetu portu PowerShell z modelem na `tools/fixtures/osk-replay-walks.json` (13 chodów) |
| Krok 8 `check-osk-netflix.ps1` | **jest** | `tools/check-osk-netflix.ps1:1238-1251`: `Get-OskShowLeaks` (`tools/MediaStation.Checks.psm1:464-531`) tnie log na pokazy i liczy `panelActionEntries`, `appliedWithKind`, `otherKeyEntries` (`vk`, `usage`, `kind` panelu), `fieldsOutsideList`; każdy licznik > 0 to problem, a `Get-OskReplayText` (`:337`) jest dowodem pomocniczym (`replayHoldsMarker`); 8 przypadków w `tools/check-run-entries.ps1` wykrywa stary kształt logu |

- **R2-F1. F25 jest domknięte w sensie, w jakim retro rundy 1 je zgłosiło:** z logu nie da się odtworzyć wpisanego słowa ani ciągu kierunków. Dowód żywy: krok 8 na kodzie równym `master` (`osk-netflix-evidence-20261114-153904`: 11 pokazów, 0 wpisów panelu, 0 `oskActionApplied` z `kind`/`phase`, 0 innych wpisów z klawiszem, 0 pól spoza listy, odtworzenie bez znacznika) i grep całego logu dnia w przeglądzie 8.13 (33 pokazy przebiegów z gałęzi, zero wpisów z `kind` panelu; P8.13 Independent review). *Zamknięte.*
- **R2-F2. Wyciek szczątkowy przez `oskActionApplied` (DW-260, medium, open, Winston).** Bez `kind` log nadal mówi: (a) który znak jest wariantem (polską literą) i na której pozycji (`CloseVariants` daje `typed:true, focusChanged:true`); (b) Actions bez skutku (strzałka na krawędzi) pokazują kolumnę; (c) na warstwie „123” liczby ruchów zostawiają 1–2 kandydatów na cyfrę, czyli krótki kod, np. PIN profilu, da się prawie odtworzyć. Tekst wyszukiwania (J3) nie jest odtwarzalny. Poprawka zmienia kształt wpisu, który kryterium 2 wpisu 8.13 wymagało, więc to decyzja AD-9/AD-13. *Odroczyć* (Winston); w odbiorze nie wpisywać przez OSK prawdziwego PIN-u, dopóki DW-260 nie jest rozstrzygnięty, chyba że użytkownik zdecyduje inaczej (lista odbioru, pozycja 12).
- **R2-F3. Okno otwarcia (DW-259 punkt 1, DW-261, low, open, Winston).** Action wpisana przez pompę w trybie `app`, która czeka w kolejce Orchestratora za komunikatem otwarcia, trafia potem do panelu i wpisuje znak, a jej wpis `action` leży przed `oskOpened`, poza krokiem 8; `Route(InputMode.Osk)` jest ostatnim poleceniem `OpenOsk`, a `inputRouting` jest logowane przed `Apply`. To pierwsze klawisze naciśnięte w chwili otwarcia (panel widoczny po ok. 5 ms). *Odroczyć* (Winston: kolejność poleceń `OpenOsk` i reguła logu na granicy trybu); w odbiorze grep logu dnia także przed `oskOpened`.
- **R2-F4. Krok 13 `check-netflix-dpad.ps1` (Back) czerwony w 2 z 3 przebiegów E2E 8.13** (`back-watch` w `netflix-dpad-evidence-20261114-122201`, `back-title` po `backTimeout`/`staleAnswer` w `-123027`), zielony w `-123646`. Diff 8.13 nie dotyka trybu `app` ani ścieżki Back, przebiegu na bazie nie było, przyczyna (opóźnienie Backu Netflixa jak w DW-90) nie jest dowiedziona. Śledzone w DW-262 (low, unverified, open). W rundzie 1 dzisiejszy przebieg D-pada na `efc2264` miał krok 13 zielony. *Odbiór* jako obserwacja (lista, pozycja 13).
- **R2-F5. Lekcja L1 wraca trzeci raz:** P8.13 ma `deferred: []`, choć budowa założyła DW-259 (Design Notes, decyzja 5), a przegląd DW-260–DW-262. *Lekcja L1 bez zmian, z tym dowodem.*
- **R2-F6. Jeden test `MediaStation.App.Tests` padł w pierwszym pełnym przebiegu 8.13 i przeszedł w kolejnych, niezidentyfikowany** (P8.13 Implementation Notes); to drugie takie wystąpienie po przeglądzie 8.8 (runda 1, „Pytania, których retro nie rozstrzyga”). Bez wpisu DW. *Odroczyć:* Sofia zakłada DW (niestały test App.Tests, właściciel sweep następnej epiki); przy następnym wystąpieniu zapisać nazwę testu.
- **R2-F7. Proces 8.13 zadziałał:** test odtworzenia padł przed zmianą (dowód kryterium), przegląd znalazł luki weryfikacji (V1, V2: wspólna kopia routingu i prawdziwa pętla) i je załatał testami, które mutacja czyni czerwonymi; E2E po łatkach dał kod 0. Łatki przeglądu zmieniły tylko komentarz w `src` (`InputRoutingState.cs`), resztę w `tests` i `tools` (`git diff --stat 106c610 2531aac -- src web`). *Przyjąć.*

## R2 Weryfikacja zachowania

Żywych przebiegów w tej rundzie nie było. Werdykt opiera się na E2E 8.13, bo kod na `master` jest równy kodowi z tych przebiegów: `git diff --stat 2531aac a2c4bf0 -- src tests tools web` jest pusty, a między przebiegiem D-pada #3 (`106c610`) a `2531aac` jedyna zmiana w `src` to komentarz w `InputRoutingState.cs`.

| Kontrola | Kod / wynik | Dowody | Wersja |
|---|---|---|---|
| `tools/check-osk-netflix.ps1` | 0, PASS, krok 8 z zerami | `osk-netflix-evidence-20261114-153904` | `2531aac` (= `master`) |
| `tools/check-osk-netflix.ps1` | 0, PASS | `-121843`, `-122712` | `979b8e6`, `0286114` |
| `tools/check-netflix-dpad.ps1` | 0, PASS, kroki 1–17 (krok 15 nie dotyczy bez `-EpisodePrompts`) | `netflix-dpad-evidence-20261114-123646` | `106c610` (kod produktu = `master`) |
| `tools/check-netflix-dpad.ps1` | 1, krok 13 (`back-watch`; potem `back-title`) | `-122201`, `-123027` | `979b8e6`, `0286114` |
| `dotnet test` | 3644/3644 (Notatnik nie działał) | P8.13 Independent review | `2531aac` |
| `check-run-entries.ps1`, `check-checks-module.ps1` | 0 w Windows PowerShell 5.1 i pwsh 7 | P8.13 Independent review | `2531aac` |
| `tools/check-netflix-pause.ps1` | nie biegła (DW-166, DW-230); diff 8.13 nie dotyka `web/` | — | — |

Dodatkowego `check-osk-netflix.ps1` na `master` nie uruchamiałem: przebieg `-153904` był na tym samym kodzie i krok 8 to dokładnie bramka F25.

## R2 Realizacja poprzedniej rundy

| Pozycja rundy 1 (właściciel) | Wylądowało? | Źródło |
|---|---|---|
| R1: log nie pozwala odtworzyć tekstu z OSK (Sofia, budowa) | tak | wpis 8.13, `5c1b82b`; R2-F1 |
| A1: porządki rejestru (Sofia przy zamknięciu) | jeszcze nie (czeka na zamknięcie) | Notes epiki `6068847`: „Pozostałe pozycje retro … zostają na zamknięcie epiki” |
| A2: `ARCH:714`, DW-249/DW-252 (Winston) | nie | `ARCH:714` bez zmian |
| A3, A4: sweep następnej epiki zmieniającej OSK | nie (poza rundą) | — |
| L1–L4: lekcje procesu | L1 nie (R2-F5); L2–L4 brak dowodu | P8.13 frontmatter |

## R2 Action items

### Remediacja przed odbiorem

**Brak.** F25 jest domknięte (R2-F1). Szczątkowe wycieki DW-260 i DW-261 nie pozwalają odtworzyć tekstu wyszukiwania J3, mają właściciela (Winston) i punkt odbioru; krok 13 D-pada to obserwacja w DW-262.

### Odroczone (właściciel, proponowane, nie zastosowane)

- **A1–A4 i L1–L4 z rundy 1** obowiązują bez zmian (niżej, runda 1), z dopiskami:
  - A1 (Sofia przy zamknięciu): także właściciel i nazwana epika dla DW-259, DW-260, DW-261, DW-262; nowy DW dla R2-F6 (niestały test App.Tests).
  - A2 (Winston): rozstrzygnąć DW-260 (kształt `oskActionApplied` w `osk`, zwłaszcza warstwa „123” i warianty) i DW-261 (kolejność `OpenOsk`, reguła logu na granicy trybu), najlepiej przed epiką, która wprowadzi wpisywanie PIN-u albo haseł.
  - L1: trzecie wystąpienie (R2-F5).

## R2 Rekordy decyzji

Żadna nowa decyzja rundy nie przechodzi testu ADR: bramka w `LogActionSink` i kształt wpisów są zapisane w AD-13 i AD-9 (`ARCH`, wpis `[ticket 8.13, 2026-11-14 (auto)]`) i są odwracalne. Propozycje z rundy 1 (dwa ADR) zostają bez zmian; nic nie zapisano.

## R2 Werdykt odbioru

**accepted-with-open-items** (kryteria zadeklarowane; werdykt maszynowy bez decyzji człowieka, nie odbiór użytkownika).

Wszystkie 13 wpisów `done`. Jedyny powód odrzucenia z rundy 1 (F25) jest domknięty i sprawdzony w źródle, testach i żywym kroku 8 (R2-F1). Done when 1–8 są spełnione na bieżącej maszynie jak w rundzie 1, a Done when 5 i R7 teraz także w zamierzonym sensie dla tekstu wyszukiwania. Otwarte pozycje są śledzone w DW z właścicielem albo na liście odbioru: DW-260 (medium; cyfry krótkich kodów i pozycje polskich liter z logu), DW-261, DW-262 i pozycje rundy 1. Żadna nie blokuje odbioru J3 na UM760.

## R2 Lista odbioru (dla `fp-acceptance`, UM760; zastępuje listę z rundy 1)

1. J3 pilotem na TV: wyszukiwanie w Netflixie, litery D-padem, long OK na polski wariant, „Usuń”, „Spacja”, „123”, „Gotowe”, Back, Home (Done when 1–4; DW-109, DW-111: zamknięcie zaraz po ostatniej literze i ring na starej karcie).
2. Na produkcie M1–M4 i M6 (DW-222); na bieżącej maszynie PASS (`osk-netflix-evidence-20261114-153904`), w odbiorze na TV jako pokaz.
3. Prywatność (Done when 5, R7, 8.13): po sesji wyszukiwania z tekstem użytkownika grep logu dnia (`%LOCALAPPDATA%\MediaStation\logs\mediastation-<data>.jsonl`): tekst nie występuje; między `oskOpened` a `oskClosed` nie ma `action` z `kind` panelu ani `oskActionApplied` z `kind`/`phase`; sprawdzić też wpisy `action` tuż przed `oskOpened` (od OK na polu albo `Keyboard`, DW-261).
4. Klawiatura nad prawdziwym `moonlight` z włączonym hostem `alder`: Unicode, polskie znaki i `VK_BACK` w Moonlight/SDL, szybkie klikanie (DW-248, DW-247; R8, Done when 6–7); tylko pilotem, bo z padem D-pad steruje naraz OSK i aplikacją (F26, odroczone do epic-moonlight-native).
5. Po zimnym starcie: brak `oskShowFailed` / `notVisible`, `visibleMs` poniżej 100 (limit 200 ms, DW-257).
6. Monitor o skali innej niż systemowa, jeśli dostępny (DW-11; ryzyko przyjęte, App `SYSTEM_AWARE`).
7. Zwolnienie clipu kursora, gdy obce okno przejmie pierwszy plan przy otwartej OSK, i powrót clipu z aplikacją (DW-243).
8. Mysz fizyczna i żyroskop pilota w OSK: fokus pod kursorem, klik, drżenie (DW-245), brak długiego kliku na warianty (DW-242), brak powtarzania „Usuń” (DW-241); przytrzymanie OK ≥ 600 ms na „Usuń”, „Gotowe” albo literze bez wariantów nic nie robi (F27) — decyzja UX użytkownika: zostawić czy traktować jak OK.
9. Pad XInput, pilot HID (Home, Back) i `ClipCursor` w `osk` po podziale `InputHub` (P8.2:170; DW-256 `OnRawInput` bez testu, DW-244 DPI ≠ 96).
10. Home pilotem nad obcym oknem (`edge`, `moonlight`, pulpit) (DW-187).
11. Fizyczny Alt+Tab i UAC przy otwartej OSK: OSK zostaje, po powrocie otwiera ją Klawiatura albo OK (decyzja wariant b, `ARCH:296`); aplikacja `foreground` z innym oknem najwyższego poziomu (DW-250).
12. Prawdziwy ekran `limit` (DW-86), inny profil tylko za zgodą użytkownika (DW-87), profil z PIN-em jako wejście tekstowe (DW-88), jeśli konto go ma: **prawdziwego PIN-u nie wpisywać przez OSK, dopóki DW-260 nie jest rozstrzygnięty** (cyfry z warstwy „123” dają w logu 1–2 kandydatów na cyfrę), chyba że użytkownik zdecyduje inaczej; do pokazu wystarczy wejście w pole PIN i zamknięcie OSK.
13. **Obserwacja DW-262: krok 13 `check-netflix-dpad.ps1` (Back)** padł w 2 z 3 przebiegów E2E 8.13 w różnych podkrokach (`back-watch`, `back-title` po `backTimeout`/`staleAnswer`), przyczyna niedowiedziona (wzorzec DW-90). W odbiorze: Back pilotem na `/watch` i na karcie tytułu kilka razy; gdy ekran się nie zmieni albo aplikacja zejdzie w tło po `backTimeout`, zapisać czas i wpis do DW-262.
14. **DW-230: krok 9b `check-netflix-pause.ps1`** jest znanym niestałym czerwonym krokiem (czerwony 3 razy w 8.4 i z `master` `51f7c84`, zielony w 8.9 i 8.11); w odbiorze wyłączony z werdyktu pauzy z nazwą kroku i wpisu. Właściciela przypisze Sofia przy zamknięciu; DW-255 (krok 8e) tak samo.
15. Konto Netflix: w 8.4 i 8.9 kontrola pauzy biegła wielokrotnie, pozycja jednego tytułu mogła się przesunąć (83,04 s przed przebiegiem 8.11); wcześniejsza decyzja użytkownika dla takich przesunięć to „zostaw” (DW-168).
16. **Pytanie do użytkownika: czy treść Notatnika jest nienaruszona?** Test 8.7 przed naprawą `ca0b926` wpisał 635 znaków w przywróconą kartę Notatnika użytkownika (F21); użytkownik został powiadomiony.

## R2 Decyzje `(auto)` rundy

Najpierw te, które użytkownik mógłby chcieć uchylić:

- 2026-11-14, plan 8.13, decyzja 5 (DW-259) i przegląd 8.13 (DW-260, DW-261): przyjęte ryzyko szczątkowe w logu `osk` (okno otwarcia, liczba ruchów, pozycje wariantów, cyfry krótkich kodów) do decyzji Winstona, zamiast łatki w 8.13 (P8.13 Design Notes, Independent review).
- 2026-11-14, Build lead: E2E #3 jednym przebiegiem D-pada na gałęzi zamiast przebiegu na bazie `6068847`; kod 0 zamknął wynik `pass`, a porażki kroku 13 uznano za nieregularne opóźnienie Backu Netflixa (T, wpis 13; P8.13 „Attempt 3”); przegląd przeniósł to do DW-262 jako niedowiedzione.
- 2026-11-14, plan 8.13, decyzja 1: bramka w `LogActionSink` po trybie z `InputRoutingState`; wyciszone wszystkie fazy `up/down/left/right/ok/back`, Home i `Keyboard` zostają; odrzucone wpisy w pętli Orchestratora i tryb w rekordzie `Action` (AD-16).
- 2026-11-14, plan 8.13, decyzje 2–4: `oskActionApplied` bez `kind`/`phase`; `TracingInputTarget` milczy w `osk`; dubler `LogOskPort` w tym samym kształcie.
- 2026-11-14, plan 8.13, decyzja 6: kontrola odtwarza tekst portem modelu panelu w PowerShell (`Get-OskReplayText`), pilnowanym testem parytetu na wspólnym fixture.
- 2026-11-14, build 8.13 („Zmiana AD w budowie”): AD-13 i AD-9 opisują wyciszenie i kształt `oskActionApplied` (`ARCH`, `.memlog.md`).
- 2026-11-14, Review 8.13: odrzucone A12 (`Get-RunEntries` pomija nieparsowalne linie; 0 takich na 25 091).
- 2026-11-14, Sofia (`6068847`): remediacja R1 jako wpis 13 (`bug`, `risk high`, `after = [11]`, niezależny przegląd, bez kontroli pauzy); pozostałe pozycje retro na zamknięcie epiki.

Decyzje `(auto)` rundy 1 (niżej, „Otwarte pytania”) obowiązują bez zmian.

## R2 Otwarte pytania

- Czy DW-260 ma być rozstrzygnięty przed odbiorem, jeśli użytkownik chce w odbiorze pokazać profil z PIN-em (pozycja 12)? Retro zaleca: odbiór bez prawdziwego PIN-u, DW-260 do Winstona przed epiką z wpisywaniem PIN-u albo haseł.
- Pytania rundy 1 (test Notatnika w domyślnym `dotnet test`, folder `frozen-smoke`) zostają; niestały test App.Tests ma teraz drugie wystąpienie (R2-F6).

## R2 Założenia

- Epika wskazana jawnie, ta sama co w rundzie 1; `tickets.py status`: 13/13 `done`, `pending_tickets` puste.
- Werdykt maszynowy **accepted-with-open-items** bez decyzji człowieka; nie jest odbiorem użytkownika.
- Brak żywych przebiegów i testów w tej rundzie: równość kodu `master` z kodem E2E sprawdzona `git diff --stat` (sekcja „R2 Weryfikacja zachowania”); dowody E2E i przeglądu wzięte z P8.13 i z istnienia folderów dowodów w `%LOCALAPPDATA%\MediaStation\logs\` (folder `-153904` sprawdzony na dysku).
- F25 sprawdzone w źródle na `a2c4bf0`: `LogActionSink.cs`, `OrchestratorActionSink.cs`, `CompositionRoot.cs:396-414`, `WindowOskPort.cs:423-436` i `:472-479`, `TracingInputTarget.cs`, `OrchestratorLoop.cs:239-258`, `CommandRouter.cs:157-162`, `check-osk-netflix.ps1:1238-1251`, `MediaStation.Checks.psm1:464-531`, nagłówki testów w diffie `5c1b82b`. Testów nie uruchamiałem.
- Uznanie DW-260 za nieblokujące to ocena retro: tekst wyszukiwania (Outcome, J3) nie jest odtwarzalny, a krótkie kody cyfrowe nie są częścią Done when; ryzyko zostaje jawne na liście odbioru (pozycja 12).
- Zakres planu 8.13 kończy się na HEAD `a2c4bf0` (wywnioskowany).

# Runda 1: wpisy 8.1–8.12 (2026-11-14)

Retro bez nadzoru (`bmad-retrospective -H`), 2026-11-14, ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), `master` `efc2264`. Werdykt maszynowy nie jest odbiorem użytkownika: epikę zamyka dopiero „accepted” użytkownika po odbiorze na UM760 (`fp-acceptance`), a zamknięcie robi Sofia.

Skróty: **E** = `epic-osk.md`, **T** = `tickets/tickets.toml`, **P8.x** = plan wpisu 8.x w `tickets/`, **DW** = `../../deferred-work.md`, **ARCH** = `../../architecture-mediastation/architecture-mediastation.md`, **ML** = `../../architecture-mediastation/.memlog.md`, **STR** = `../epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md`.

## Podsumowanie epiki

**Epika:** `epic-osk` (R9 inicjatywy, klawiatura ekranowa), folder `_bmad-output/initiative-mediastation-mvp/tickets/epic-osk`. `tickets.py status`: 12/12 `done`, `pending_tickets` puste, żaden wpis nie stoi na `built`.

| Ref | Wpis | Stan | Scalenie | Zakres planu (od `baseline_revision`) |
|---|---|---|---|---|
| 8.2 | Podział `InputHub` i `InputPolicy` | done | `7fc65b0` | `5dee169..c1297d8` |
| 8.1 | Spike: nakładka OSK nad Edge `--kiosk`, technika panelu | done | `fe8455e` | `c1297d8..33a04c2` |
| 8.3 | `ShowOsk`/`HideOsk`, tryb `osk`, bramka `Keyboard` | done | `6d82a07` | `33a04c2..ffb10d4` |
| 8.12 | Ekran bez mutacji `childList` | done | `74fda65` | `ffb10d4..51f7c84` |
| 8.4 | Tracer: OSK nad wyszukiwarką Netflixa | done | `9de32d3` | `51f7c84..0f869d6` |
| 8.5 | Pełny panel: „Usuń”, „Spacja”, „123”, warianty | done | `6b7693f` | `0f869d6..2ef74c1` |
| 8.6 | Kursor w OSK: clip, fokus pod kursorem | done | `181a30c` | `2ef74c1..ff0d7d0` |
| 8.7 | `TextSink` `foreground` (`SendInput` Unicode) | done | `108411d` | `ff0d7d0..ae6fe40` |
| 8.8 | Zamknięcie przy każdym wyjściu, `osk` po nowym dokumencie | done | `a8707cc` | `ae6fe40..ab90181` |
| 8.9 | Pole z fokusem po Home, powrocie, Alt+Tab | done | `0e68b31` | `ab90181..a890b09` |
| 8.10 | Utracony key-up nie zamraża klawisza | done | `a1ef314` | `a890b09..cf5ab30` |
| 8.11 | Refactor sweep | done | `c1c2292` | `cf5ab30..efc2264` (koniec wywnioskowany: HEAD, ostatni commit epiki `efc2264`) |

Kolejność baz według historii: 8.2, 8.1, 8.3, 8.12, 8.4, 8.5 … 8.11 (8.2 zaczęło się przed 8.1). Każdy wpis budowano w worktree i scalano; zakresy z planów pokrywają też commity dokumentów między scaleniami (replany Sofii `51f7c84`, AD Winstona `0f869d6`, `5a7f7d2` routing budów).

**Inwentarz dowodów.**
- Dostępne: plik epiki, 12 plików wpisów i 12 planów (każdy z `baseline_revision`, Verification, Review Triage Log, a 8.1, 8.4, 8.6, 8.7, 8.8, 8.11 z niezależnym przeglądem), `git_evidence.py` dla 12 zakresów i całości `5dee169..efc2264` (59 commitów, 12 scaleń, wszystkie 12 zmierzone: `merges_measured` = `merge_count`; 189 ścieżek, +26 948 / −3 357, w tym `_bmad-output/`), rejestr DW, architektura z `.memlog.md`, poprzednie retro (`STR`), foldery dowodów kontroli w `%LOCALAPPDATA%\MediaStation\logs\` (poza repo).
- Brak: zapisów sesji Nimbalyst (rozmów budów i przeglądów). Analiza lekcji procesu opiera się więc tylko na planach, rejestrze i commitach; czego sesje próbowały i porzuciły, nie sprawdzono.
- Analizy pomocnicze zrobili subagenci tej sesji (widoki zbiorcze, zgodność ze specem, decyzje `(auto)` i poprzednie retro, przegląd diffu `bmad-review`); ustalenia, na których stoją action items, sprawdziłem u źródła (sekcja „Założenia”).

## Ustalenia

Dyspozycje: **teraz** (wraca do budowy przed odbiorem), **odbiór** (punkt odbioru na UM760), **odroczyć** (z właścicielem), **przyjąć** (odstępstwo zapisane, kolejne retro go nie zgłasza).

### Zmiana architektury

- **F1. Core bez Win32 i bez App.** Brak P/Invoke, WPF i `using MediaStation.App` w `src/MediaStation.Core`; granicę trzyma `src/MediaStation.Core/BannedSymbols.txt:1-4`. Core zna okno OSK tylko jako `long` (`OskTarget.Hwnd`, `clipHwnd` w `Orchestrator.Osk.cs`). Referencje projektów bez zmian. *Przyjąć.*
- **F2. Wyjątek AD-2 (panel OSK w WPF) jest zapisany i przestrzegany.** `ARCH:119`, reguły okna `ARCH:407-417`; jedyne `#pragma warning disable RS0030` przy `oskWindow.Show()` w `CompositionRoot.cs:277-279`. Uwaga z `E:120` (AD-2 mówiło „wszystkie punkty”, a M5 nie przeszedł) jest nieaktualna: obecne brzmienie `ARCH:119` podaje tylko powód z kliku. *Przyjąć.*
- **F3. Nowy cykl przestrzeni nazw w App: `Platform.Window` ↔ `Shell`.** `src/MediaStation.App/Platform/Window/WindowOskPort.cs:5` używa `MediaStation.App.Shell` (model panelu), a `src/MediaStation.App/Shell/OskWindow.xaml.cs:11` używa `MediaStation.App.Platform.Window` (`IOskSurface`); oba kierunki z 8.4 (`5d21dd5`). Architektura nie ma reguły warstw w App, więc to nie naruszenie; nie śledzi tego żaden DW. *Odroczyć:* przenieść `IOskSurface` do `Shell` w następnym sweepie `Shell/Osk`.
- **F4. Architektura mówi „nie ma osobnego projektu testów App”** (`ARCH:714`), a `tests/MediaStation.App.Tests` istnieje od `0bf5035` (2026-10-28) i ta epika go rozbudowała (harness okna OSK, Notatnik). *Odroczyć:* Winston przy następnej zmianie architektury.

### Mapa duplikacji

- **F5. Deklaracje Win32 w kontrolach.** `tools/check-osk-netflix.ps1:115-139` ma własny `Add-Type` z 23 deklaracjami, w tym wszystkie 9 z `tools/MediaStation.Checks.psm1:25-34`; opakowanie per-monitor DPI jest w trzech miejscach (`check-osk-netflix.ps1:511-520`, `MediaStation.Checks.psm1:219-236`, `check-moonlight-return.ps1:133-143`). 8.4 i 8.6. Pokrewne DW-140 i DW-213 (open) nie wymieniają `Add-Type`. *Odroczyć* do sweepu narzędzi.
- **F6. Funkcje zakończenia kontroli skopiowane** (`check-osk-netflix.ps1:178-197` z `check-netflix-dpad.ps1:251-380`). Wymaga tego reguła `stop-functions` (`tools/check-checks-module.ps1:241`), co 8.11 rozważył (`P8.11:164`). *Przyjąć.*
- **F7. Ścieżki D-pada w kontroli pinują układ panelu** (`check-osk-netflix.ps1:103-104`, krok 4b `:767-800`; układ `OskPanelModel.cs:122-123`); zmiana układu w 8.5 wymusiła ręczną poprawkę. *Przyjąć* (żywa kontrola ma pinować układ).
- **F8. Fake'i testowe.** `IOskSurface` ma 8 implementacji (4 „rzucające” w `tests/MediaStation.Core.Tests/WindowOskPortTests.cs:315,653,674,864`), `IWindowApi` 6. *Odroczyć* (jeden konfigurowalny fake przy podziale pliku, F10).
- **F9. Drobne powtórzenia bez skutku:** `GetForegroundWindow` + `GA_ROOT` w trzech plikach (`Win32ForegroundTarget.cs:13-44` z 8.7, `Win32ForegroundWindow.cs:17-23`, `Win32WindowApi.cs:81,122`); mapowanie „nieudane uzbrojenie long → `Press`” w `InputPolicy.cs:245-250` i `GamepadPolicy.cs:150-155` (reguła jest już w jednym miejscu, `InputHolds.cs:79-116`, DW-223 done). *Przyjąć.*

### Rozmiar i wzrost

- **F10. `tools/check-osk-netflix.ps1`: 1266 linii w jednym pliku**, 12 kroków w jednym `try` (krok 6d ok. 145 linii); rosła w 8.4 (+635), 8.5, 8.6, 8.8, 8.9 (+230). `check-netflix-dpad` jest podzielona na `tools/check-netflix-dpad/steps-*.ps1`. Sweep 8.11 jej nie dzielił; brak DW. Podobnie `WindowOskPortTests.cs` (1126 linii, 50 testów i 9 fake'ów w jednym pliku, wbrew konwencji partiali `BrowserHostTests.*.cs`). *Odroczyć* do sweepu następnej epiki, która zmienia OSK (epic-moonlight-native).
- **F11. Legalnie duże:** `WindowOskPort.cs` (600, jedna rola portu), `InputPolicy.cs` (565) i `InputHub.cs` (517) po podziale 8.2, `OskPanelModel.cs` (395, czysty model bez WPF), `driver.ts` (822 po wydzieleniu `watch-panel-controller.ts`, DW-212 done). *Przyjąć.*

### Rozbieżności wzorców

- **F12. Nowe komentarze po polsku mimo `languages.toml` i lekcji A7.** Nowe (nie przeniesione) linie: `src/MediaStation.App/Platform/Input/InputHubRoutingPort.cs:76,92`, `InputHub.cs:323` (8.6), `IWindowApi.cs:18-19` (8.4), `web/page/runtime/screen.ts:4-5,15` (8.12), `GamepadPoller.cs:114` (8.11), `TeardownSequence.cs:8` (8.7). Przeglądy i tak łatały polskie komentarze (`P8.3:127`, `P8.6:114`, `P8.8:162`, `P8.10:132`). *Odroczyć* (poprawka przy następnej edycji pliku); lekcja procesu w L3.
- **F13. Logowanie spójne** (`ILog`, nazwy camelCase z prefiksem `osk*`, `textInsert*`), drobne odstępstwa: literał `"browser"` w `MissingWebTextSink.cs:26,36`, wspólna nazwa `textInsertDropped` dla obu ujść (`ForegroundTextSink.cs:228`, `BrowserHost.TextSink.cs:165`). *Przyjąć.*

### Zgodność specyfikacji z wykonaniem

Stan R1–R13 i Done when 1–8 w sekcji „Werdykt odbioru”. Rozbieżności:

- **F14. Done when 5 / R7: żywa asercja prywatności sprawdza log procesu i dowody, nie snapshot ani view-model.** `tools/check-osk-netflix.ps1:1226-1233` szuka znacznika i polskiej litery w logu przebiegu i w `measurements.jsonl`; słowa „snapshot” w skrypcie nie ma, a `verify` 8.4 wymagał „ani w snapshocie” (T:85). Strukturalnie tekst nie wchodzi do Core: `CoreMessageContractTests.Osk_records_have_no_text_property_besides_the_target_app_id`, `OrchestratorOskTests.Osk_trace_has_no_text_property…`, `OrchestratorLoopTests.Osk_decisions_and_commands_reach_the_log_without_text`, `ForegroundTextSinkTests.No_log_entry_holds_the_typed_text_or_the_key`, więc snapshot i view-model (oba z Core) nie mają skąd go wziąć. *Odbiór* (Done when 5 i tak wymaga sesji na UM760); luka kontroli *odroczona* (A4).
- **F15. R6 „zamknięcie aplikacji docelowej”: `CloseApp`/`RestartApp` nad aplikacją z otwartą OSK są ignorowane** (decyzja (auto) 8.8, `P8.8:118`, test `Closing_the_target_app_while_the_keyboard_is_open_is_ignored_and_the_keyboard_stays_open`). `CloseApp` przyjmuje tylko aplikację w `Background`/`Failed` (`Orchestrator.Stop.cs:33`), więc z OSK nad aplikacją w `Foreground` nie da się go wywołać z menu; zamknięcie celu to w praktyce `ProcessExited`, `CdpLost`, `PageVersionRejected`, które zamykają OSK z `HideOsk` pierwszym. *Przyjąć*; na liście decyzji do odbioru.
- **F16. Zachowanie dodane w sweepie: limit 200 ms w `OskWindowExecutor.Show` zamyka OSK, gdy okno pokaże się po 200–625 ms** (`P8.11:217`, `P8.11:223`, DW-257 open). Sweep miał nie zmieniać zachowania; zostało to nazwane i przyjęte (auto) z obserwacją w odbiorze. W dzisiejszym przebiegu okno było widoczne po 5 ms (krok 2). *Odbiór* (DW-257).
- **F17. Brak trybu `-LocalPage` w `check-osk-netflix`** (`P8.4:113` pkt 5): dowód zastępczy przy „nie dotyczy” z powodu bramki profilu nie istnieje. W tej epice nie był potrzebny, bo od 8.4 każdy przebieg zmierzył prawdziwe pole. *Przyjąć*.
- **F18. Przeinterpretowania między wpisami, wszystkie zapisane jako decyzje:** DW-227 (8.3 ignorował `textFocus{false}`, 8.8 nim zamyka; Winston `ARCH:372`); R10 „pole znowu znane” jako pamięć hosta, nie ponowienie faktu przez stronę (Winston, `ARCH:297`, `ML:271`); utrata aktywacji okna nie jest faktem, Alt+Tab nie zamyka OSK (wariant b, `ARCH:296`, `ML:274`); 8.10: zmiana `mode` kończy `repeat` i `long`, trzymany klawisz daje nowe naciśnięcie po 60 s, trzy asercje testów zmienione mimo „bez zmian” w `verify` (`P8.10:104-138`, T:119). *Przyjąć*; na liście decyzji.
- **F19. Weryfikacja na produkcie, a nie na ścieżce produktu:** „hook ich nie łapie” (Done when 7) sprawdza hook procesu testu z prawdziwym `InputPolicy`, nie `InputHub` produktu (`P8.7:160`); pole poza `Foreground` w 6d tworzy sama kontrola przez emulację fokusu na własnym połączeniu CDP (`P8.9:103`). *Przyjąć*; oba na liście odbioru.

### Przegląd diffu (bmad-review)

`bmad-review` (soczewki adversarial, edge-case-hunter, verification-gap) na `git diff 5dee169..efc2264 -- src tests web tools`, z wagą na granicach wpisów. Zakres przeczytany w całości: `WindowOskPort.cs`, `Orchestrator.Osk.cs`, `Orchestrator.TextFocus.cs`, `PointerInput.cs`, `ForegroundTextSink.cs`, `KeyInjector.cs`, `BrowserHost.TextSink.cs`, `OskWindowExecutor.cs`, `web/page/runtime/text-focus.ts` i cały diff `src` (7,8 tys. linii) oraz `web` przez soczewki. **Nie sprawdzone przeglądem:** `tools/check-osk-netflix.ps1` i reszta `tools/check-*`, `tools/osk-overlay-probe/`, `RawInputReader.cs`, `GamepadPoller.cs`, `DevicePathCache.cs`, `OskWindow.xaml`, `OskResources.xaml`, `web/page/drivers/netflix/*` i `web/page/runtime/screen.ts` (ostatnie dwa pokrywa zielony Vitest i dzisiejszy PASS D-pada). Ograniczenia epiki (lista CDP AD-1, znacznik `dwExtraInfo` AD-8, WindowManager AD-15, Core bez Win32, brak znaku w żadnym wpisie logu) są dotrzymane: `BrowserHost.TextSink.cs:14`, `KeyInjector.cs:24-30,56-65`, `InputPolicy.cs:201,367`.

- **F25. Wpisany D-padem tekst da się odtworzyć z logu aplikacji (major, blokuje odbiór).** W trybie `osk` każda Action trafia do logu jako `action {kind, phase, source}` (`src/MediaStation.Core/Input/OrchestratorActionSink.cs:11-18` przez `LogActionSink`, sprzed epiki), a panel dopisuje `oskActionApplied {showId, kind, phase, focusChanged, typed, deleted, close}` (`src/MediaStation.App/Platform/Window/WindowOskPort.cs:427-436`, 8.4 `5d21dd5`, `deleted` z 8.5). Każde pokazanie zaczyna z fokusem na `q` (`OskPanelModel.cs:161-168`), a ruch fokusu jest deterministyczny, więc ciąg `kind` od `oskOpened` z `typed:true` wskazuje każdy wpisany klawisz. **Sprawdzone na dzisiejszym logu** (`%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-14.jsonl`, 11:16:11–11:16:14): `down, down, ok(typed)`, `up, up, ok(typed)` … odtwarza znacznik kroku 3 litera po literze. Komentarz w `WindowOskPort.cs:426` mówi, że wpis nie podaje klawisza, bo „the focus position and the character would spell the typed text out”, ale sekwencja `kind` robi to samo. Test `tests/MediaStation.Core.Tests/WindowOskPortTests.cs:574-592` sprawdza tylko brak jednoznakowych napisów, a asercja kontroli (`check-osk-netflix.ps1:1228-1233`) szuka znacznika jako napisu, więc obie przechodzą. Wpisy wskaźnika (`oskPointerApplied`, `WindowOskPort.cs:472-479`) nie mają pozycji ani klawisza: ta droga nie przecieka. Przeczy to wynikowi epiki („bez wycieku wpisanego tekstu”, `E:22`) i ograniczeniu „tekst z OSK nigdy nie jest logowany” (`E:43`, `ARCH:573`, spec Constraints „Prywatność”) w jego zamierzonym sensie; dowody kontroli i fragmenty logów trafiają do publicznego repo, a odbiór (pozycja 3 i 12 listy) każe wpisać prawdziwe wyszukiwanie i być może PIN. Nie śledzone w DW. *Teraz:* remediacja R1.
- **F26. Pad steruje naraz OSK i aplikacją `native`/`moonlight` (major).** `GamepadPolicy.cs:205-212`: w trybie `osk` pad daje Actions, ale XInput jest tylko odpytywany i niczego nie połyka, a wiersz `osk` tabeli AD-8 zakłada „połykane → OSK” (`ARCH:352`). OSK otwiera się nad `native`/`moonlight` od 8.3 (`Orchestrator.Osk.cs:88-89`). Skutek: Y na padzie nad Plexem albo Moonlightem i D-pad przesuwa jednocześnie fokus OSK i menu aplikacji (albo zdalnego hosta). Nad Netflixem (`web`) nie dotyczy, bo Netflix w Edge nie obsługuje pada w tej ścieżce. Weryfikacja nad Plexem i UI Moonlighta należy do epic-moonlight-native (Boundaries `E:70`). Nie śledzone. *Odroczyć* do epic-moonlight-native (nowy DW, Winston: AD-8 dla pada w `osk`); punkt odbioru: Klawiatura nad Moonlightem pilotem, nie padem.
- **F27. Przytrzymanie OK ≥ 600 ms na klawiszu bez wariantów nic nie robi.** `InputPolicy.cs:444-445` uzbraja `long` dla każdego OK w `osk`, po `long` zwolnienie nie daje `press` (`InputPolicy.cs:266-270`), a `OskPanelModel.cs:186` na `long` otwiera tylko warianty. To jest zapisane zachowanie 8.5 (macierz I/O `P8.5:68`, test `OskPanelTests.Long_ok_on_a_key_without_variants_types_nothing_and_opens_nothing`), ale EXPERIENCE nie mówi, co robi long OK poza literą z wariantami (EXPERIENCE `:185`). Skutek: przytrzymane „Usuń”, „Gotowe” albo litera bez wariantów nie działa, co wygląda jak zgubione naciśnięcie. Przesłanka DW-241 („przytrzymanie Usuń kasuje jeden znak”) jest błędna dla przytrzymań ≥ 600 ms. *Odbiór* (decyzja UX użytkownika; poprawka przesłanki DW-241 przez Sofię).
- **F28. Drobne ustalenia przeglądu, wszystkie *odroczyć* (do sweepu następnej epiki zmieniającej OSK, nowe DW przez Sofię):**
  - granica 8.8/8.9: po `PageSessionReady` OSK zostaje otwarta, a fakt `textFocus` zapomniany (`Orchestrator.Leave.cs:151,160-166`), strona nie wyśle go drugi raz (`text-focus.ts:56-60`); po zerwaniu CDP `Keyboard` daje `noTextFocus`, choć kursor stoi w polu;
  - klik w zaokrąglonym rogu okna OSK trafia w okno pod spodem: bramka używa `GetWindowRect` (`PointerInput.cs:245`, `InputPolicy.cs:385-387`), okno ma region `CreateRoundRectRgn` (`OskWindowChrome.cs:82-83`);
  - wynik `Hide` ignorowany (`Win32WindowManagerPort.cs:327`): odrzucone `SW_HIDE` zostawiłoby topmost okno, które Core uważa za zamknięte (pokazanie ma `OskShowFailed`, schowanie nie);
  - `SyncMode` porównuje tylko `InputMode`, nie `epoch` (`InputHolds.cs:189-194`): osk→app→osk między zdarzeniami przenosi `repeat`/`long`;
  - cel `web` wpisuje bez sprawdzenia okna na wierzchu (`WindowOskPort.cs:528-531`): po Alt+Tab klik w widoczną OSK pisze w ukrytą stronę;
  - pole usunięte z DOM może zostawić `textFocus:true` (`text-focus.ts:94-123`), do potwierdzenia, czy Chromium wysyła `focusout`;
  - zamknięcie rzędu wariantów (okno maleje o 86 px) może przesunąć fokus pod kursor (`OskPanelController.cs:106-109`; pokrewne DW-240, DW-245);
  - Enter z fizycznej klawiatury przy otwartej OSK wpisuje klawisz z fokusem (Enter → OK w `input.json`), zgodnie z AD-8, ale nienazwane;
  - rekordy z tekstem (`OskStep` `OskPanelModel.cs:62`, `Item` `ForegroundTextSink.cs:231`, `OskDelivery`) mają generowane `ToString()` z tekstem; dziś nikt go nie loguje;
  - luka testów prywatności: `LogOskPortTests.cs:79-99` sprawdza listę pól na dublerze `LogOskPort`, którego nie ma w `src` (`CompositionRootStartupOrderTests.cs:90`), nie na prawdziwym porcie (wchodzi do R1).
- Już śledzone, zgłoszone także przez przegląd: DW-249 (znaki w kolejce po `HideOsk`), DW-257/DW-231 (200 ms), DW-236 (rozmieszczenie z ekranu głównego), DW-250 (cel `foreground`), DW-244 (sonda foreground w `PointerInput` bez testu).

### Proces i rejestr

- **F20. Bramka pauzy nie biegła w 8.8, choć 8.8 zmienił `web/page/runtime/text-focus.ts`** (`git diff a8707cc^1 a8707cc -- web/page`: +39/−5 w `text-focus.ts`); `E:104` każe uruchamiać pauzę przy zmianie `web/page`, a `E:104` wymienia 8.8 tylko pośrednio („wpisy, które zmieniają `web/page`”). Skutek dziś żaden: pauza biegła zielono w 8.9 i w 8.11 (`netflix-pause-evidence-20261114-090607`, krok 9b zielony) na kodzie strony równym HEAD (późniejsze `ff6ef00` zmienia tylko `watch-panel.test.ts`). *Lekcja L2.*
- **F21. Incydent Notatnika (8.7).** Pierwszy rig testu wpisywał w przywróconą kartę Notatnika użytkownika (635 znaków), przy każdym przebiegu, a porównanie z baseline to maskowało (`P8.7:191`); Implementation Notes mówiły o „pierwszych przebiegach” (`P8.7:116`). Naprawa `ca0b926`: własny pusty plik w `%TEMP%\MediaStation.App.Tests\`, nowe okno z nazwą pliku w tytule, `AssertOwnDocumentIsActive` przed klawiszem, zamknięcie tylko własnej karty i okna, przy karcie w oknie użytkownika zamyka tylko ją i pada (`tests/MediaStation.App.Tests/ForegroundTextSinkNotepadTests.cs:486-534`). Ryzyko szczątkowe: test biegnie w każdym `dotnet test` (merge check) i za każdym razem otwiera Notatnik, który przywraca sesję użytkownika; test „burst” sprawdza kartę raz przed 5 klawiszami (`:152-157`). *Odbiór* (pytanie do użytkownika o treść Notatnika), *odroczyć* opt-in tego testu (A3).
- **F22. Dryf rejestru.** `status: open` mimo Update „zamknięte/zrobione”: DW-222, DW-226, DW-228, DW-17. DW-230 nie ma właściciela ani Update o zielonym 9b w 8.9 i 8.11. Właściciel „następna epika” bez nazwy: DW-225, 241, 246, 249, 251, 252 oraz DW-137, 180, 186, 211, 213, 214; DW-249 i DW-252 czekają na decyzję Winstona do AD-9. DW-234, 235, 236, 238 mają właściciela „epic-osk”, która się kończy, i nie dostały Update. Obserwacje bramek DW-126, 146, 147, 150–152, 154, 156, 165 mają właściciela „epic-osk”. *Sofia przy zamknięciu epiki* (A2).
- **F23. Dryf frontmattera `deferred` wrócił (lekcja DW-218 z poprzedniego retro).** `deferred: []` mimo DW z planu lub jego przeglądu: `P8.12:18` (DW-228, 229), `P8.4:24` (DW-230–238), `P8.6:22` (DW-242–246), `P8.8:22` (DW-252–254), `P8.9:22` (DW-255); w 8.11 lukę złapał dopiero przegląd (`P8.11:244`). *Lekcja L1.*
- **F24. Niezależny przegląd zadziałał.** Przegląd 8.7 znalazł incydent Notatnika, przegląd 8.11 nazwał zmianę zachowania 200 ms (F16) i poprawił mapowanie `MSLLHOOKSTRUCT`, przegląd 8.8 odstępstwo `CloseApp`. *Przyjąć* jako potwierdzoną praktykę (lekcja A6 z poprzedniego retro).

## Weryfikacja zachowania

Na UM760 (MEDIASTATION / F7BSI / EliteMini Series), `master` `efc2264`, `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` (kod 0, 0 ostrzeżeń, 2026-11-14 12:14). Zakres według decyzji Orchestratora z briefu: raz każda kontrola, bez kontroli pauzy, bez operacji zasilania i ekranu, bez wpisywania w okna użytkownika.

| Kontrola | Wynik | Dowody |
|---|---|---|
| `tools/check-osk-netflix.ps1` | **kod 0, PASS**, wszystkie kroki 1–8 z 4b, 6b, 6c, 6d (trzy rundy 6d zmierzone, żadna „nie dotyczy”) | `%LOCALAPPDATA%\MediaStation\logs\osk-netflix-evidence-20261114-111546` |
| `tools/check-netflix-dpad.ps1` | **kod 0, PASS**, kroki 1–17; krok 15 „nie dotyczy” tylko z braku przełącznika `-EpisodePrompts` (domyślny przebieg) | `%LOCALAPPDATA%\MediaStation\logs\netflix-dpad-evidence-20261114-111917` |
| `dotnet test` | 3559/3559 (App.Tests, w tym 5 testów z Notatnikiem, i Core.Tests); Notatnik nie działał przed i po przebiegu | — |
| `web/`: `npm run contracts`, `typecheck`, `npm test` | kod 0; 52 pliki, 1983 testy | — |

Co zaobserwowano w `check-osk-netflix` (z logu przebiegu): okno OSK utworzone przy starcie i ukryte; po OK na ikonie wyszukiwania pokazane przez WindowManager (kolejka 0 ms, widoczne po 5 ms); M1 we wszystkich 5 punktach okno pod kursorem to okno klawiatury; M2 foreground bez zmiany, `hasFocus` i fokus pola `true`, 0 ringów; M3 litery w `/search?q=` po 5–16 ms; kursor zatrzymany na krawędzi, klik wpisuje i kasuje, klik poza oknem połknięty; słowo przez „123”, „Usuń”, „Spacja” i long OK; Home ×3 zamyka, OK na polu otwiera znowu; nowy dokument dostał ponownie `osk{active:true}`; obce okno na wierzchu nic nie zmieniło; pole zapamiętane poza `Foreground` otworzyło OSK dopiero przyciskiem Klawiatura; „Gotowe” i Back zamknęły z ringiem na wynikach; zero `oskWindowActivated`; znacznik i polska litera nieobecne w logu i dowodach. Jedyny wpis warn/error: `appIconMissing ×1` (rzutka kafelka testowego, bez związku z OSK).

W `check-netflix-dpad` żadna z obserwacji DW-126, 146, 147, 150–152, 154, 156, 165 nie wróciła (brak wpisów warn w podsumowaniu przebiegu).

Nie sprawdzono na żywo w tym retro (świadomie): kontrola pauzy (decyzja Orchestratora; DW-166 konto, DW-230 niestały 9b; ostatni przebieg zielony z 8.11, `netflix-pause-evidence-20261114-090607`, na kodzie strony równym HEAD), Klawiatura nad `moonlight`/`native`, fizyczna mysz, żyroskop i pilot HID, monitor o innej skali, TV. To idzie do listy odbioru.

## Realizacja poprzedniego retro

Poprzednie retro: `STR` (epic-netflix-stabilization), Action items w dwóch rundach (`STR:298-305`, `STR:107-111`); przy zamknięciu Sofia wykonała A3, A4, B1, resztę przekazała Orchestratorowi (`epic-netflix-stabilization.md:91-95`).

| Pozycja (właściciel) | Wylądowało? | Źródło |
|---|---|---|
| A1: brief i `verify` bez operacji zasilania i ekranu (Orchestrator, Build lead) | częściowo: w epice tak, w skillu brak | Constraint `E:54`, plany `P8.4:45`, `P8.5:51` i in.; `.agents/skills/fp-orchestrator/references/build-lead.md` bez reguły |
| A2/B2: `-SelfTest` pauzy i home-s10 w `merge_checks` (Orchestrator, Smithy) | tak (przed epiką) | `be24b4a`, `_bmad/custom/fp-orchestrator.toml:12`; zaostrzone w 8.11 (`c323fc8`) |
| A3: Vitest dla ekranu bez `childList` (Sofia) | tak | R13 `E:38`, 8.12, `web/page/drivers/netflix/screen-without-childlist.test.ts`; DW-84 done |
| A4, B1: rejestr (Sofia) | tak | `epic-netflix-stabilization.md:93` |
| A5: reguła „Zmiana AD w budowie” (Orchestrator, Winston) | tak | `ARCH:715-717`, `ML:245`; stosowana w 8.1–8.10 (`ML:260-287`) |
| A6: niezależny przegląd przy `risk = high` (Orchestrator) | tak w epice (`E:105`, przeglądy 8.1, 8.4, 8.6, 8.7, 8.8, 8.11), nie w skillu | `build-lead.md:37,43` uruchamia przegląd tylko przy `followup_review_recommended` |
| A7: nowe komentarze po angielsku (Build lead) | częściowo | Constraint `E:55`; nowe polskie komentarze nadal powstają (F12) |
| A8/A13: przykład czerwonego kroku w `AGENTS.md` (Orchestrator, Smithy) | nie | `AGENTS.md:43` nadal „step 5 …, DW-96” |
| A8/A24: przegląd z AD jako `claims` | nie | `build-lead.md:45`: `claims` to tylko plan |
| A8/A28: reguła CPU obok żywej kontroli | brak dowodu | grep „CPU” w `fp-orchestrator` bez trafień |
| A26: porządki użytkownika; A27: propozycje ADR (użytkownik) | brak dowodu rozstrzygnięcia | w repo nadal tylko dwa `adr-*.md` z 2026-10-30 |
| B3: łatki z Review z krótkim ponownym sprawdzeniem (Orchestrator) | nie w skillu, w praktyce tak w 8.11 | `build-lead.md:54`; `P8.11:215` |
| B4: DW-176 i DW-188 do Winstona | tak (przed epiką) | `ML:240-243`, `ML:259` |
| R2-P1 / DW-218: frontmatter `deferred` przy każdym DW | nie, dryf wrócił | F23 |

## Action items

### Remediacja przed odbiorem

Jedna pozycja. Wszystko inne (obie żywe kontrole kod 0, testy zielone, luki sprzętowe) idzie do odbioru albo jest odroczone.

- **R1 (Sofia: wpis remediacji w epic-osk; budowa sama poprawia AD-13 według „Zmiany AD w budowie”, bo to wpis logu; Winston tylko, gdy wybór zmienia regułę logu wejścia poza `osk`): log aplikacji nie pozwala odtworzyć tekstu wpisanego w OSK (F25).** W trybie `osk` ani `action`, ani `oskActionApplied` nie niosą ciągu `kind` klawiszy D-pada i OK, z którego da się odczytać wpisane klawisze (np. brak wpisu `action` dla Actions przekazanych do panelu i `oskActionApplied` bez `kind`, albo jeden wpis podsumowania przy schowaniu z liczbą znaków bez kolejności). Diagnostyka zachowuje to, czego dziś używają kontrole i przeglądy (`showId`, `typed`, `deleted`, `close`, `focusChanged`, czasy). Weryfikacja: test, który z prawdziwym `WindowOskPort` i `LogActionSink` wpisuje słowo wieloznakowe D-padem i sprawdza, że z wpisów logu nie da się go odtworzyć (zastępuje słabe asercje `WindowOskPortTests.cs:574-592` i `LogOskPortTests.cs:79-99`), oraz krok 8 `check-osk-netflix.ps1`, który odtwarza ciąg klawiszy z logu przebiegu i wymaga, by nie dawał znacznika; potem raz `check-osk-netflix.ps1` i `check-netflix-dpad.ps1` z kodem 0 (kontrole D-pada i inne mogą czytać `action` poza `osk`: sprawdzić, czy któraś opiera się na `action` w `osk`).

### Odroczone (właściciel, proponowane, nie zastosowane)

- **A1 (Sofia, przy zamknięciu epiki):** poprawić rejestr z F22: `status` DW-17, 222, 226, 228; właściciel i Update DW-230 (zielony 9b w 8.9 i 8.11); nazwana epika zamiast „następna epika” dla DW-225, 241, 246, 249, 251, 252, 137, 180, 186, 211, 213, 214; nowy właściciel DW-234, 235, 236, 238 i obserwacji bramek DW-126, 146, 147, 150–152, 154, 156, 165; DW-249 i DW-252 do Winstona (AD-9); nowe DW dla F26 (pad w `osk` nad `native`/`moonlight`, właściciel epic-moonlight-native i Winston dla AD-8) i dla każdej pozycji F28 (właściciel: sweep następnej epiki zmieniającej OSK); poprawiona przesłanka DW-241 (F27).
- **A2 (Winston):** `ARCH:714` „nie ma osobnego projektu testów App” uaktualnić (F4); przy DW-249/DW-252 rozstrzygnąć AD-9.
- **A3 (sweep następnej epiki zmieniającej OSK, epic-moonlight-native):** test Notatnika (F21) jako opt-in (kategoria wykluczona z domyślnego `dotnet test` i z `merge_checks`, uruchamiana jawnie, gdy Notatnik użytkownika jest zamknięty) albo z twardym `Skip`, gdy Notatnik działa przed startem; podział `check-osk-netflix.ps1` na pliki kroków jak `check-netflix-dpad/` (F10) i `WindowOskPortTests.cs` na partiale z jednym konfigurowalnym fake'iem (F8); `IOskSurface` do `Shell` (F3); wspólny `Add-Type` i `Invoke-PerMonitor` w `MediaStation.Checks.psm1` (F5); polskie komentarze z F12 przy edycji plików.
- **A4 (ta sama budowa co A3):** asercja prywatności w `check-osk-netflix.ps1` obejmuje też snapshot i view-model, jeśli host je zrzuca (F14).

### Lekcje procesu

- **L1 (Smithy, `fp-orchestrator` / Build lead):** sprawdzenie frontmattera `deferred` planu wobec DW utworzonych w budowie jako merge check, nie tylko w przeglądzie (F23, drugi raz po DW-218).
- **L2 (Sofia przy slicingu, Build lead przy scaleniu):** bramka pauzy wynika z diffu (`git diff --stat -- web/page` niepuste), a nie z listy wpisów w Notes (F20).
- **L3 (Build lead):** nowe polskie komentarze łapie linter albo merge check (grep znaków diakrytycznych w dodanych liniach `src/`, `web/`, `tests/`), bo sama reguła w Constraints (A7 poprzedniego retro) nie wystarczyła (F12).
- **L4 (Orchestrator):** pozycje poprzedniego retro przypisane skillowi (A1, A6, A8, B3) nadal nie są w `fp-orchestrator`; ich zastosowanie to decyzja Orchestratora albo zlecenie dla Smithy'ego.

## Rekordy decyzji

Test z `acceptance-verdict.md` (trudne do odwrócenia, zaskakujące bez kontekstu, wynik prawdziwego kompromisu, nigdzie niezapisane jako ADR) spełniają dwie decyzje. Tryb bez nadzoru tylko je proponuje; żaden plik nie został zapisany.

- **adr-osk-panel-is-wpf-not-webview2** — panel OSK rysuje WPF zamiast WebView2, bo WebView2 w oknie `WS_EX_NOACTIVATE` aktywuje nakładkę przy kliku (spike 8.1, ran on UM760; `P8.1`, commit `4204ac7`, DW-221, `ARCH:119`). Miejsce: obok `src/MediaStation.App/Shell/OskWindow.xaml.cs`. Zatwierdzone: nie (headless). Uwaga: decyzja jest już opisana w AD-2 jako wyjątek, więc ADR może być zbędny.
- **adr-osk-text-bypasses-the-orchestrator** — znaki z OSK idą z okna prosto do `TextSink` (CDP `Input.insertText` dla `web`, `SendInput` Unicode ze znacznikiem dla `foreground`), z pominięciem kolejki Orchestratora, Intents i logów (AD-9, AD-13; `P8.4`, `P8.7`, commity `9de32d3`, `108411d`). Miejsce: obok `src/MediaStation.App/Platform/Input/ForegroundTextSink.cs`. Zatwierdzone: nie (headless). Powód z planów: prywatność (R7) i opóźnienie znaku; dwie drogi zamiast jednej przez `SendInput` z decyzji `E:83` (2026-10-18).

Pozostałe decyzje `(auto)` epiki są zapisane w AD albo w Notes i nie przechodzą testu (odwracalne albo bez kompromisu); są w sekcji „Otwarte pytania” jako lista decyzji do odbioru.

## Werdykt odbioru

**rejected** (kryteria zadeklarowane w pliku epiki; werdykt maszynowy wydany bez decyzji człowieka, nie odbiór użytkownika).

Powód jedyny: F25 stoi nierozwiązane. Tekst wpisany D-padem da się odtworzyć z logu aplikacji, co przeczy wynikowi epiki „bez wycieku wpisanego tekstu” (`E:22`) i ograniczeniu „tekst z OSK nigdy nie jest logowany” (`E:43`), choć literalne Done when 5 przechodzi. Po remediacji R1 i jej weryfikacji epika spełnia kryteria na bieżącej maszynie z pozycjami otwartymi poniżej (accepted-with-open-items). Decyzja człowieka (Orchestrator lub użytkownik) może werdykt uchylić, np. uznając F25 za odroczone.

Wszystkie 12 wpisów `done`. Kryteria Done when na bieżącej maszynie:

| Done when | Stan | Dowód | Zostaje na odbiór |
|---|---|---|---|
| 1. OSK na `textFocus`, bez kradzieży fokusu | spełnione | dziś M1, M2, 0 `oskWindowActivated` (`osk-netflix-evidence-20261114-111546`); `OrchestratorOskTests` | TV (DW-109) |
| 2. Znak od razu, wyniki się aktualizują; long OK daje wariant | spełnione | dziś M3 i krok 4b; `BrowserHostTests.Osk`, `OskPanelTests` | — |
| 3. Jeden fokus, kursor nie wychodzi poza okno | spełnione dla wstrzykniętego ruchu | dziś krok 4; `ClipCursorGateTests`, `PointerLandingTests` | mysz fizyczna, żyroskop, inna skala (DW-11, DW-245) |
| 4. Back zamyka rząd wariantów, potem OSK; Home zamyka OSK | spełnione; Back w rzędzie wariantów tylko testem | dziś kroki 5, 6, 7; `OskPanelTests` | Back w rzędzie wariantów pilotem |
| 5. Tekst nie w logach, Intents, view-modelu | literalnie spełnione (żaden napis z tekstem w logu i dowodach; strukturalnie testami, F14), ale tekst odtwarzalny z ciągu Actions w logu (F25) | dziś krok 8; testy kontraktu z F14; log `mediastation-2026-11-14.jsonl` 11:16:11–14 | po R1: sesja wyszukiwania na UM760 i grep logów dnia |
| 6. `Keyboard` według AD-8, w `shell` nic | spełnione testami; żywo tylko otwarcie nad `web` | `OrchestratorOskTests` (`Keyboard_over_native_app…`, `Keyboard_over_moonlight_app…`, `Keyboard_in_shell_mode_is_ignored…`); dziś 6d | `moonlight`/`native` (DW-248) |
| 7. `foreground` przez `SendInput` Unicode ze znacznikiem, hook nie łapie; Notatnik testu | spełnione | dziś 5 testów `ForegroundTextSinkNotepadTests` w 3559/3559 | Klawiatura nad Moonlight (DW-248, DW-247) |
| 8. Vitest dla `childList`; bramki D-pada i pauzy kod 0 | spełnione | Vitest 1983/1983; D-pad dziś kod 0; pauza kod 0 w 8.11 (`netflix-pause-evidence-20261114-090607`) na kodzie strony równym HEAD | DW-230 (krok 9b niestały) |

R1–R13: R1, R2, R3, R4, R7, R9, R11, R12, R13 spełnione z dowodem; R5, R6, R8, R10 spełnione na bieżącej maszynie z częściami przeniesionymi do odbioru (inna skala DPI, fizyczny Alt+Tab i UAC, `moonlight`/`native`, TV i reconnect). R7 (i wynik epiki) jest niespełnione w zamierzonym sensie do czasu R1 (F25). Pozostałe otwarte pozycje są śledzone w DW z właścicielem albo na liście odbioru i nie blokują; ustalenia przeglądu F26–F28 są odroczone albo idą do odbioru.

## Otwarte pytania

### Lista odbioru na UM760 (dla `fp-acceptance`)

1. J3 na TV pilotem: wyszukiwanie w Netflixie, litery D-padem, long OK na polski wariant, „Usuń”, „Spacja”, „123”, „Gotowe”, Back, Home (Done when 1–4; DW-109, DW-111: zamknięcie zaraz po ostatniej literze i ring na starej karcie).
2. Na żywo na produkcie M1–M4 i M6 (DW-222) — dziś PASS na bieżącej maszynie, w odbiorze na TV jako pokaz.
3. Prywatność (Done when 5): po sesji wyszukiwania z tekstem użytkownika grep logów dnia (i snapshotu, jeśli jest zrzucany) — tekst nie występuje.
4. Klawiatura nad prawdziwym `moonlight` z włączonym hostem `alder`: Unicode, polskie znaki i `VK_BACK` w Moonlight/SDL, szybkie klikanie (DW-248, DW-247; R8, Done when 6–7).
5. Po zimnym starcie: brak `oskShowFailed` / `notVisible`, `visibleMs` poniżej 100 (limit 200 ms, DW-257).
6. Monitor o skali innej niż systemowa, jeśli dostępny (DW-11; ryzyko przyjęte, App `SYSTEM_AWARE`).
7. Zwolnienie clipu kursora, gdy obce okno przejmie pierwszy plan przy otwartej OSK, i powrót clipu z aplikacją (DW-243).
8. Mysz fizyczna i żyroskop pilota w OSK: fokus pod kursorem, klik, drżenie (DW-245), brak długiego kliku na warianty (DW-242), brak powtarzania „Usuń” (DW-241); przytrzymanie OK ≥ 600 ms na „Usuń”, „Gotowe” albo literze bez wariantów nic nie robi (F27) — decyzja UX użytkownika: zostawić czy traktować jak OK.
8a. Klawiatura nad Moonlightem albo aplikacją `native` tylko pilotem; z padem D-pad steruje naraz OSK i aplikacją (F26, odroczone do epic-moonlight-native).
9. Pad XInput, pilot HID (Home, Back) i `ClipCursor` w `osk` po podziale `InputHub` (`P8.2:170`; DW-256 `OnRawInput` bez testu, DW-244 DPI ≠ 96).
10. Home pilotem nad obcym oknem (`edge`, `moonlight`, pulpit) (DW-187).
11. Fizyczny Alt+Tab i UAC przy otwartej OSK: OSK zostaje, po powrocie otwiera ją Klawiatura albo OK (decyzja wariant b, `ARCH:296`); aplikacja `foreground` z innym oknem najwyższego poziomu (DW-250).
12. Prawdziwy ekran `limit` (DW-86), profil z PIN-em jako wejście tekstowe (DW-88), inny profil tylko za zgodą użytkownika (DW-87).
13. **DW-230: krok 9b `check-netflix-pause.ps1` jest znanym niestałym czerwonym krokiem** (czerwony 3 razy w 8.4 i z `master` `51f7c84`, zielony w 8.9 i 8.11); w odbiorze wyłączony z werdyktu pauzy z nazwą kroku i wpisu. Właściciel: do przypisania przez Sofię przy zamknięciu (dziś „nieprzypisany”, F22); DW-255 (krok 8e) tak samo.
14. Konto Netflix: w 8.4 i 8.9 kontrola pauzy biegła wielokrotnie, pozycja jednego tytułu mogła się przesunąć (83,04 s przed przebiegiem 8.11); wcześniejsza decyzja użytkownika dla takich przesunięć to „zostaw” (DW-168).
15. **Pytanie do użytkownika: czy treść Notatnika jest nienaruszona?** Test 8.7 przed naprawą `ca0b926` wpisał 635 znaków w przywróconą kartę Notatnika użytkownika (F21); użytkownik został powiadomiony.

### Decyzje `(auto)` epiki do potwierdzenia albo uchylenia przez użytkownika

Najpierw te, które zmieniają zachowanie, przyjmują ryzyko albo wypychają pracę:

- 2026-11-06, Sofia: OSK otwiera każde `textFocus{true}` aplikacji `web`, także autofokus na świeżym `/search?q=` bez OK (`E:91`).
- 2026-11-13, Sofia i Winston: `textFocus{false}` celu zamyka OSK jak „Gotowe”; reload bez pola zostawia OSK otwartą do Back albo „Gotowe” (`E:117`, `ARCH:372`, `ARCH:377`).
- 2026-11-14, Winston: utrata aktywacji okna (Home, Alt+Tab, UAC) nie jest faktem; Alt+Tab na obce okno nie zamyka OSK, po powrocie OSK sama się nie otwiera (`ARCH:296`, `ML:274`).
- 2026-11-14, Winston: fakt pola pamiętany w `Starting` i `Background`, po powrocie OSK otwiera tylko świeże `true` w `Foreground` albo Klawiatura (`ARCH:297`, `ML:271`).
- 2026-11-14, Winston i build 8.10: zmiana `mode` kończy `repeat` i `long`; key-down po 60 s trzymania to nowe naciśnięcie; trzy asercje testów zmienione mimo „bez zmian” w `verify` (`ML:272`, `P8.10:104-138`, T:119).
- 2026-11-14, build 8.8: `CloseApp`/`RestartApp` nad aplikacją z otwartą OSK ignorowane (`P8.8:118`; F15).
- 2026-11-14, sweep 8.11: limit widoczności okna 200 ms zamyka OSK pokazaną po 200–625 ms (`P8.11:217`, DW-257; F16).
- 2026-11-13, build 8.4: okno nieprzezroczyste, bez cienia z mockupu, stała wysokość (`P8.4:164`); 2026-11-14, build 8.5: rząd wariantów w kolumnach klawisza, okno rośnie w górę o 86 px (`P8.5:146`).
- 2026-11-14, build 8.7: `info foregroundTextSent` na każdy klawisz zdradza długość i rytm wpisywania (R7; `P8.7:114`, `P8.7:213`).
- 2026-11-13/14, Sofia i build 8.6: monitor o skali innej niż systemowa niezmierzony, ryzyko przyjęte w DW-11 (`E:116`, `P8.6:112`, `ARCH:127`).
- 2026-11-14, Build lead: Klawiatura nad `moonlight` „nie dotyczy”, bo host `alder` był wyłączony (T:84; DW-248).
- 2026-11-14, Build lead: krok 9b pauzy wyłączony jako znany czerwony krok DW-230 od 8.4 (T:47, `P8.4:238`).
- 2026-11-13, Build lead: 8.12 scalone przy czerwonym kroku 11 kontroli D-pada (DW-226), naprawionym w 8.4 (T:131).
- 2026-11-13, Review 8.1: `verify` spike'a spełniony stroną lokalną z powodu bramki „Kto ogląda?”, pomiar prawdziwego pola przeniesiony do 8.4 (T:11, `P8.1:201`).
- 2026-11-14, Build lead / plan 8.11: zamknięta lista sweepu; odrzucone z nowym właścicielem DW-137, 180, 186, 211, 213, 214, 225 (część), 241, 246, 249, 251, 252; DW-167 zamknięte jako niepodjęte (`P8.11:149-179`).
- 2026-11-11, Sofia: DW-198 i DW-219 do nowej epiki 13 `epic-netflix-player` (`E:109`).
- 2026-11-06 i 2026-11-11, Sofia: bez osobnej story e2e; DW-111, część DW-40, DW-86, 87, 88, DW-187 do odbioru (`E:95`, `E:99`, `E:111`); DW-6 (reset przy ponownej rejestracji hooka) zostaje otwarty (`E:97`).

Pozostałe decyzje `(auto)`: inception i replany Sofii (`E:82-123`), bramka Winstona przed 8.5–8.10 (`ML:266-278`, w tym Backspace na liście AD-1 `ARCH:92-94`), wyjątek AD-2 (`ARCH:119`, `ML:252-257`), „Zmiany AD w budowie” 8.1–8.10 (`ML:260-287`), decyzje budów w Implementation Notes planów (`P8.2:92-122`, `P8.3:147-154`, `P8.4:113-119`, `P8.6:111-114`, `P8.8:119-143`, `P8.9:167`, `P8.11:236`).

### Pytania, których retro nie rozstrzyga

- Czy test Notatnika ma zostać w domyślnym `dotnet test` (A3) — dotyczy maszyny użytkownika, na której biegną merge checki.
- Sprzątanie: pusty folder `mediastation_worktrees\frozen-smoke` zablokowany przez proces (z handoffu Build leada); jeden test `App.Tests` raz czerwony i nieodtwarzalny w przeglądzie 8.8 — dziś 3559/3559, bez powtórki.

## Założenia

- Epika wskazana jawnie (`-H _bmad-output/initiative-mediastation-mvp/tickets/epic-osk`), rozwiązana jako folder przez `tickets.py status <folder>`; `pending_tickets` puste, żaden wpis nie jest `built`.
- Werdykt maszynowy **rejected** wydany bez decyzji człowieka, z jednego powodu (F25); nie jest odbiorem użytkownika. Uznanie F25 za blokujące to ocena retro: literalne Done when 5 przechodzi, ale wynik epiki (`E:22`) i ograniczenie `E:43` mówią o braku wycieku tekstu, a log odtwarza go mechanicznie. Gdyby Orchestrator albo użytkownik uznali F25 za odroczone, werdykt to accepted-with-open-items.
- F25 sprawdzone u źródła: `OrchestratorActionSink.cs:11-18`, `WindowOskPort.cs:425-436` i `:472-479`, `OskPanelModel.cs:175-192`, oraz na dzisiejszym logu przebiegu (`mediastation-2026-11-14.jsonl`, 11:16:11–14: ciąg `action`/`oskActionApplied` odtwarza znacznik kroku 3). Odtworzonego tekstu nie zapisano nigdzie poza tym stwierdzeniem. F26 (`GamepadPolicy.cs:200-212`) i F27 (`InputPolicy.cs:440-445`, `:262-270`, `OskPanelModel.cs:186`, `OskPanelTests.cs:533`, `P8.5:68`) sprawdzone u źródła; F28 przyjęte z raportu przeglądu ze źródłami, bez remediacji.
- Zakres żywych przebiegów i brak kontroli pauzy wynikają z decyzji Orchestratora z 2026-11-14 (auto) w briefie, nie z wyboru retro; Done when 8 dla pauzy oparte na przebiegu z 8.11.
- Zakres planu 8.11 kończy się na HEAD `efc2264` (wywnioskowany, ostatni commit epiki).
- Ustalenia subagentów sprawdzone u źródła przed użyciem w action items: F14 (`check-osk-netflix.ps1:1225-1236`, brak „snapshot”), F15 (`P8.8:118`, `:234`), F20 (`git diff a8707cc^1 a8707cc -- web/page`, czasy commitów `be48045`/`ff6ef00` wobec folderu dowodów pauzy w UTC), F22 (`status: open` DW-222, 226, 228, 230 w DW), F2 (`ARCH:119`), F4 (`ARCH:714`), F21 (`ForegroundTextSinkNotepadTests.cs:486-534`). Pozostałe ustalenia F3, F5–F13 przyjęte z raportu widoków zbiorczych ze źródłami; nie są podstawą remediacji.
- Każda pozycja „Action items” i oba rekordy decyzji są propozycjami; nic nie zostało zastosowane ani zapisane poza tym dokumentem.
