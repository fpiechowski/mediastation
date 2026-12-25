---
epic: epic-ustawienia-w-aplikacji
date: 2026-12-25
verdict: accepted-with-open-items
criteria: declared
headless: true
---

# Retrospektywa: epic-ustawienia-w-aplikacji

Bieg: `bmad-retrospective -H`, maszyna ALDER (`COMPUTERNAME` ALDER, płyta `B760 Pro RS/D4`), 2026-12-25. Worktree `subtle-lake`, gałąź `doc/epic-ustawienia-w-aplikacji-retro`, baza `master` `4325f411`. Retro czyta pliki, git, plany, metryki, handoffy i logi bramek. Retro nie uruchamia aplikacji, Edge, Moonlight, testów, bramki ani żadnego `tools/check-*`. Werdykt retro to werdykt maszyny, nie odbiór użytkownika.

Uzupełnienie 2026-12-25, ALDER, główny checkout, `master` `891f0f58`: przegląd niezależny (D5), ticket 1.9 i stan pozycji akcji. Retro nie było robione od nowa. Ustalenia F1–F19 opisują stan po 1.8, chyba że wiersz mówi inaczej.

Skróty: `briefs` to `%TEMP%\mediastation-briefs\`. „Plan 1.n” to plik `*-plan.md` ticketu w `tickets/`. ARCH to `architecture-mediastation.md`.

## Epic summary

`tickets.py status`: 9 wpisów, wszystkie `done`. Żaden nie stoi na `built`. `pending_tickets` jest puste.

| Ticket | Merge | Zmiana (bez `_bmad-output/`) | Przegląd niezależny | Czas wall | Koszt |
|---|---|---|---|---|---|
| 1.1 `preferences.json` i dom autora | `af4e6635` | 67 plików, +2391 −171 | tak: 25 uwag, 13 poprawek | 512,1 min | 27,15 USD |
| 1.2 sonda Moonlight | `fb4a837c` | 4 pliki, +1492 −5 | nie | 162,9 min | 13,62 USD |
| 1.3 sonda kafelków | `6f653f75` | 8 plików, +2248 −8 | tak: 36 uwag, 28 poprawek | 434,4 min | 22,58 USD |
| 1.4 wartości wbudowane i mapa bazowa | `9491c00b` | 26 plików, +1021 −88 | nie | 129,4 min | 16,27 USD |
| 1.5 ekran ustawień, ukrywanie | `ec88028a` | 76 plików, +4521 −224 | nie | 106,1 min | 27,00 USD |
| 1.6 kolejność kafelków | `fe9e7ddb` | 30 plików, +1338 −120 | nie | 76,4 min | 13,78 USD |
| 1.7 pole tekstowe, imię i nazwa | `dc2b5e24` | 81 plików, +4661 −189 | nie | 113,5 min | 28,92 USD |
| 1.8 język i start z Windows | `02c01a1a` | 81 plików, +2690 −171 | nie | 132,1 min | 20,60 USD |
| 1.9 format zegara 12/24 h (naprawa po przeglądzie) | `8e4228c0` | 4 pliki, +121 −16 | nie | 64,8 min | 6,47 USD |

Razem: 176,39 USD (plan 48,16; dev 101,04; review 14,84; Ticket Leady 12,35), bez kosztu przeglądu D5. Pierwszy ticket ruszył 2026-12-24 ok. 04:00, a ostatni merge (1.9) jest z 2026-12-25 05:00. Liczby są z ostatniego wiersza każdego ticketu w `build-metrics.jsonl`.

Bramka ostatniego merge (`briefs\1.9-merge-gate.log`): `GATE PASS`, `DOTNET passed=6874 failed=0 skipped=0 desktopExcluded=110`, vitest 2618, vitest-edge 144, node 394, selftest 5572, `MAP covered=33 live-only=263 gap=0`. Self-test bramki: 55 przypadków PASS w 5.1 i w pwsh 7. Czas bramki wzrósł do 1.8 o 82 s (Notes epiki), czyli mniej niż limit 2 min. Suma kroków po 1.9 to 2114,1 s, a po 1.8 było 2120,8 s.

Źródła: plik epiki i `tickets.toml`; 9 planów (wyniki, weryfikacja, przeglądy); 9 handoffów `briefs\1.<n>-ticket-handoff.md`; raport przeglądu `briefs\epic-ustawienia-w-aplikacji-review.md`; stan Epic Leada; `build-metrics.jsonl`; logi bramek; `deferred-work.md` (DW-576, DW-590 do DW-594, DW-597 do DW-599); historia git; kod na `master` w miejscach nazwanych niżej; skille `fp-*`, `_bmad/custom/`, `AGENTS.md`.

## Przegląd niezależny i ticket 1.9

**Przegląd (D5, zrobiony 2026-12-25, ALDER).** `bmad-review` z trzema soczewkami (adversarial, edge-case-hunter, verification-gap) przeczytał scalony kod 1.5, 1.7 i 1.8. Przegląd tylko czytał: nie uruchomił testów ani aplikacji. Wynik: high 0, medium 1, low 2. Żadne znalezisko nie łamie `Done when`. Raport: `briefs\epic-ustawienia-w-aplikacji-review.md`.

| # | Znalezisko | Stan |
|---|---|---|
| F20 | **M1 (medium, 1.8): zegar Shella nie zmieniał formatu 12/24 h bez restartu.** Odczyt brał wzór z kultury wątku, a WPF trzyma w operacji Dispatchera stary obiekt kultury. To łamało E01-REQ-13 i AD-26. Przegląd w etapie dev 1.8 odrzucił tę obawę na podstawie błędnego zdania „żaden kod nie ustawia kultury wątku”. | naprawione: ticket 1.9 |
| F21 | **L1 (low, 1.5 i 1.7): po przeładowaniu strony Shella stary wynik zapisu może odpowiedzieć na nową zmianę.** Zapisane wartości są dobre. | defer: DW-598 (D6) |
| F22 | **L2 (low, 1.5): po przeładowaniu strony żaden element nie ma fokusu, gdy ostatni `focusRequest` wskazuje ukryty kafelek.** Lewo, Prawo albo Góra przywraca fokus. | defer: DW-599 (D7) |

F21 i F22 wymagają awarii procesu renderera WebView2.

**Ticket 1.9 (merge `8e4228c0`).** `WindowsClockFormat` czyta krótki wzór czasu prosto z Windows (`GetLocaleInfoEx`). Start i sygnał zmiany używają tego samego odczytu.

- Dowód błędu: trzy nowe testy dały na starym kodzie czerwoną asercję (`Expected: H24`, `Actual: H12`). Jeden z nich czyta format w operacji Dispatchera.
- Dowód naprawy: testy ticketu 15/15, `GATE PASS` w etapie dev (`briefs\1.9-dev-gate-1.log`) i przy merge (`briefs\1.9-merge-gate.log`).
- Przegląd w etapie dev: 16 uwag, 1 poprawka `medium` (brak testu odczytu 12 h), 0 odroczonych. Osobnego przeglądu nie było (`followup_review_recommended: false`).
- Granica dowodu: nikt nie zmienił prawdziwego ustawienia Windows przy działającej aplikacji. To sprawdza U6.
- Ryzyko przyjęte: gdy Windows nie poda wzoru, zegar ma format 24 h, a log nie ma o tym wpisu.

Wniosek: przegląd znalazł błąd, który przeszedł testy, bramkę i przegląd `thorough` ticketu 1.8. To kolejny dowód dla F13 i P3.

## Findings

### Produkt

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| F1 | **Nikt nie uruchomił aplikacji w tej epice.** `master` ma od cięcia epiki zmianę w 255 plikach `src`, `web`, `tests`, `tools` i `docs` (razem z ticketami backlogu). Dowody to testy, headless Edge na fixtures i atrapy. Nie sprawdzono: okna WPF z WebView2, hooka klawiatury i myszy, fokusu WebView2 przy `textOpen`, prawdziwego zadania harmonogramu, telewizora. Okablowanie w `CompositionRoot` sprawdzają w dużej części testy tekstu źródła. | `git diff --stat ae7ce439 HEAD`; sekcje „Live” planów 1.1 i 1.4–1.8; plan 1.1 „Ryzyko niesprawdzone”; Notes: live run `not-applicable` | accept: `live_run` wyłącza użytkownik. Skutek: U1 stoi na początku listy odbioru |
| F2 | **Reinstalacja włącza wyłączony start z Windows.** `tools/install.ps1` rejestruje zadanie od nowa. Tekst `taskUnavailable` w ustawieniach sam radzi zainstalować ponownie. Aktualizacja w aplikacji nie rusza wyzwalacza. | DW-597; `strings.pl.json:32` | defer (D1): nie łamie `Done when` |
| F3 | **Usunięcie zepsutego pliku technicznego nie czyści listy odrzuconych wersji.** Od 1.4 usunięcie pliku naprawia config, ale znacznik folderu tego nie widzi. | DW-594; plan 1.4 „Ryzyko przyjęte” | defer (D2) |
| F4 | **Wyścig gotowości i `Kill()` supervisora.** Dziecko może zacząć zapis w `config\` w chwili, gdy supervisor już liczy nieudany start. Wyścig jest starszy niż epika, ale od 1.1 dotyka E01-REQ-04. | DW-592 | defer (D3): okno jest krótkie, a starsza wersja nie czyta nowych plików |
| F5 | **`input.json` dalej podmienia `File.Replace`.** Przerwana podmiana daje po cichu mapę bazową. AD-24 przyjmuje to ryzyko. | DW-593 | defer (D4) |
| F6 | **Luki w UX.** (a) Myszą nie da się zamknąć menu aplikacji bez wyboru pozycji. (b) Na fizycznej klawiaturze Enter po samym Backspace wpisuje literę z panelu. (c) EXPERIENCE nie ma tekstów `textTooLong` i `taskUnavailable`, wartości „Nieznane” ani zegara „9:05 PM”. (d) EXPERIENCE nie mówi, gdzie staje fokus po Wstecz w trybie przesuwania. | handoffy 1.5, 1.6, 1.7, 1.8 (`Open`); EXPERIENCE:109, :221 | defer (W1) |
| F7 | **Lista zmian w AD-26 ma `setTileTitle` i `setUserName`, a kod zapisuje je przez `commitText`.** | ARCH:1664, :1667; handoff 1.7 | defer (W2) |
| F8 | **epic-wersja-angielska ma w opisie napisy klawiatury ekranowej, które zrobił 1.8.** | `epic-wersja-angielska.md`, Description; ARCH:605 | defer (W3) |
| F9 | **Sondy nie biegły na prawdziwym sprzęcie.** Zapytanie `serverinfo`, blok `-Manual`, kolejność komend CDP i Kalkulator znają tylko atrapy. | plan 1.2 i 1.3, „Ryzyka” | accept: bieg jest krokiem użytkownika (U8). `Done when` 5 żąda tylko gotowych skryptów i instrukcji |
| F10 | **Angielski Windows pokaże mieszankę języków**: nowe ekrany po angielsku, stare po polsku. | handoff 1.5; Notes epiki | accept: zaplanowane w epic-wersja-angielska |

Zamknięte w trakcie epiki, bez dalszej pracy: DW-576, DW-590 i DW-591; kursor znika po 3 s (`web/shell/src/main.tsx:24`, ticket 1.7); AD-26 mówi „najwyżej raz” o `settingResult` (ARCH:1651); stara linia konfliktu w `.memlog.md` architektury zniknęła.

### Budowa

| # | Ustalenie | Źródło | Dyspozycja |
|---|---|---|---|
| F11 | **Konflikty w pliku `.memlog.md`, do którego sesje tylko dopisują.** Pięć z ośmiu ticketów wróciło do Ticket Leada z konfliktem scalenia. W 1.2, 1.3 i 1.6 jedynym plikiem był `.memlog.md` architektury; w 1.4 był jednym z trzech. Każdy powrót to nowa sesja dev. Retro powtórzyło te 4 scalenia przez `git merge-file --union`: wynik jest za każdym razem identyczny z ręcznym. | merge `fe110b09`, `04a161ef`, `cc67b986`, `b9a075cb`; `.gitattributes` ma `merge=union` tylko dla `build-metrics.jsonl` | fix now (P1) |
| F12 | **Polski cudzysłów ucina tekst w PowerShell.** Skrypt ticketu 1.7 uciął po cichu dwa zdania w AD-9 i AD-27. PowerShell czyta `„` i `”` jak zwykły `"`, więc tekst w cudzysłowie podwójnym kończy się na `„`. Retro potwierdziło to parserem PowerShell. Znalazł to dopiero przegląd. Poprzednia epika miała podobną szkodę przez backtick (jej X5). | plan 1.7, Implementation Notes; `briefs\1.7-arch.ps1`; commit `9a501239` | fix now (P2) |
| F13 | **Plan 1.7 ominął przegląd niezależny mimo 11 poprawek `medium`.** Reguła mówi: dwie poprawki `medium` dają `true`, chyba że nie da się nazwać niesprawdzonego ryzyka. Plany 1.5 (4), 1.7 (11) i 1.8 (5) wzięły ten wyjątek. Ich powód: poprawki to głównie nowe testy, a testy i bramka po nich przeszły. Ten powód dotyczy poprawek, nie całej zmiany: plan 1.7 w „Ryzyka i uwagi” sam nazywa niesprawdzony fokus WebView2. Dwa przeglądy, które się odbyły, znalazły prawdziwe błędy po przeglądzie `thorough` etapu dev: 1.1 gubił zapis bez wpisu w logu, wywracał start na połówce pary surrogate i przywracał stary `.bak`; 1.3 dawał PASS bez pomiaru. | `step-04-review.md` („Follow-up review recommendation”); plany 1.1 i 1.3, „Independent review”; plan 1.7, „Follow-up review” | fix now dla reguły (P3); kod: przegląd D5 zrobiony, F20–F22 |
| F14 | **Cztery czerwone bramki na jednym znanym teście.** `TestWaitTests` (DW-494) zaczerwienił bramki 1.1 (trzy razy) i 1.2 (raz). Naprawa była znana z poprzedniego retro (R2), ale weszła dopiero w południe 2026-12-24 (backlog-60, merge `7009d9dd`). Potem żadna bramka tej epiki nie była czerwona z tego powodu. | plan 1.1, Verification; stan Epic Leada, 05:51; DW-494 | accept: naprawione. Wniosek w P6 |
| F15 | **Log czerwonej bramki został nadpisany.** Plan 1.1 podaje `1.1-merge-gate.log` jako dowód `GATE FAIL`, a plik ma dziś `GATE PASS` z późniejszego biegu. Tak samo zniknął log pierwszej bramki merge 1.2. Lista `merge_checks` ma jedną nazwę pliku na ticket. | plan 1.1, „Independent review”; `briefs\1.1-merge-gate.log`; `fp-lead-core.toml:55` | fix now (P4) |
| F16 | **`dotnet build` łamie regułę bramki.** Budowa rozwiązania uruchamia test `SchemaExport` i typecheck (`MediaStation.App.csproj:87-91`). Dev 1.7 zrobił to dwa razy przy zajętym mutexie. Reguła mówi tylko o testach i self-testach. | plan 1.7, „Naruszenia reguły bramki”; `fp-ticket-lead/SKILL.md:50` | fix now (P5) |
| F17 | **Sesja etapu pod `/goal` czyta polecenie Leada dopiero po turze.** „Master wolny” dla 1.5 czekało w kolejce, a nowa reguła mutexu nie dotarła do Dev 1.7 na czas. Dev 1.5 sam znalazł obejście: `list_queued_prompts`. | handoffy dev 1.5 i ticket 1.7; `sessions.md:124` | fix now (P5) |
| F18 | **Etapy używają wycofywanego skilla.** `bmad-build-auto` ma opis „Deprecated in favor of bmad-agent-dev”. Zgłosiły to 1.4, 1.7, 1.8 i 1.9. | handoffy 1.4, 1.7, 1.8, 1.9; `fp-ticket-lead/SKILL.md:32-33` | defer (P7) |
| F19 | **Czekanie na mutex rozciągnęło 1.1 i 1.3.** Do 1.8 ruszyły w epice 23 bramki, a 1.9 dodał dwie. Od 1.5 każdy ticket miał dwie: jedną w etapie dev i jedną przy merge, po ok. 35 min. Wspólna bramka 1.3 i 1.4 oszczędziła jedną. | logi bramek; stan Epic Leada; plan 1.1 (pauza 09:03–10:42) | accept: tak każe reguła z `da0f4dc2`. Pomiar jest w P6 |

## Behavior verification

Działanie na żywo **nie było sprawdzone**. Ostatni zapis żywego biegu, po 1.9: `runId none, sha af0477d8, verdict not-applicable (live run off)` (Notes epiki). Wcześniejszy zapis, po 1.8, ma sha `6e679ab8` i ten sam wynik. Powód: przełącznik `live_run` jest wyłączony. Najmocniejszy dowód to testy w bramce merge 1.9 i headless Edge na zbudowanym Shellu.

| `Done when` | Co sprawdzono i co widać | Czego nie sprawdzono |
|---|---|---|
| 1. Pilotem ukrywa, przestawia i nazywa kafelek, bez restartu | Testy Orchestratora, np. `Hide_of_an_idle_tile_writes_first_and_changes_the_home_screen_after_the_write`, `A_new_order_writes_first_and_reaches_the_screens_after_the_write`, `A_name_of_a_tile_reaches_the_snapshot_and_the_settings`. L3 na zbudowanym Shellu: „a move of a tile…”, „walks with the remote to the name field…” | prawdziwy pilot, zamknięcie prawdziwego Edge, brak widoku pulpitu |
| 2. Imię, język, start z Windows; puste imię | L3 „changes the language and the start with Windows with the remote alone…”; `A_name_of_spaces_writes_an_empty_name`; `ScheduledTaskTriggerTests` na zaślepce harmonogramu | prawdziwe zadanie, restart Windows, zmiana formatu godziny w prawdziwym Windows (U6) |
| 3. Dom z `v0.3.0` bez zmian | `The_first_start_after_the_update_writes_the_three_values_once_and_keeps_the_technical_files`, `The_home_screen_after_the_migration_is_the_one_from_before_the_change`, `The_config_of_v030_keeps_its_tiles_and_takes_no_built_in_value` (fixture `config-v0.3.0`) | aktualizacja domu autora i logowanie do Netflixa |
| 4. Nieudany start nie zmienia `config\` | `Three_failed_starts_of_a_child_that_tries_to_write_leave_the_config_folder_byte_for_byte`, `A_child_on_probation_with_a_failed_signal_writes_nothing_and_is_rolled_back` (sztuczne dziecko) | rollback zainstalowanej aplikacji; wyścig z F4 |
| 5. Sondy i instrukcje gotowe | Self-testy w 5.1 i pwsh 7 (59 i 69 przypadków); `sonda-moonlight-um760.md`, `sonda-kafelkow-um760.md`; kroki wysłane w górę (`needs-user`, 2026-12-24) | bieg na UM760 |
| 6. Ostrość przy skali 1, 1,5 i 3 | L3 robi zrzuty przy trzech skalach (`shell-settings.edge.test.ts:21-25`), a `OskPanelImageTests` obrazy klawiatury; sesje dev obejrzały wybrane zrzuty | telewizor 4K. Zrzuty zniknęły razem z worktree ticketów; bramka tworzy je od nowa |

Wymagania E01-REQ-01 do E01-REQ-18 mają dowód w testach albo w L3. Żadne nie jest bez dowodu. Dowód dla zegara (E01-REQ-13) był po 1.8 błędny (F20). Od 1.9 daje go `WindowsClockFormatTests`, m.in. `Reread_gives_the_format_of_Windows_in_a_dispatcher_operation`. Prawdziwej zmiany formatu w Windows nikt nie sprawdził (U6).

## Previous-retro follow-through

To pierwsza epika tej inicjatywy. Ostatnie retro projektu przed nią to `epic-nocna-sonda-dryfu` (2026-12-23).

| Pozycja | Właściciel | Wylądowała? | Dowód |
|---|---|---|---|
| R1 i R3 (tickety 7.11, 7.12) | Epic Lead | tak | merge `2b083a68` i `4188ab50` (zapis tamtego retro) |
| R2 (`TestWaitTests` bez zegara ściany) | backlog | tak, po 4 czerwonych bramkach tej epiki (F14) | backlog-60, `b2ae435d`, merge `7009d9dd`; DW-494 i DW-531 `done` |
| E1, E2, E4, E5 | Epic Lead | tak | zapis tamtego retro, tabela stanu akcji |
| E3 (scalić DW-494 i DW-531) | Epic Lead | tak, inaczej: oba zamknięte | `deferred-work.md:5447`, `:5699` |
| E6 (Notes po 7.11) | Epic Lead | tak | Notes :62 („od 7.11 …”), „DW-568..570” |
| DW-NEW-retro-7-1 (DW-568) | backlog | tak | `done`, `aa16a686` |
| DW-NEW-retro-7-2 i -3 (DW-569, DW-570) | backlog | wpisane, otwarte | `status: open` |
| X1 (Leady czytają raporty sondy) | Process Lead | częściowo | reguła jest w `fp-lead-core/references/live-run.md:30`; `fp-program-lead` i `fp-backlog-lead` jej nie wymieniają |
| X2 (mniej bramek na ticket) | Process Lead | częściowo | `da0f4dc2`: jedna bramka w dev i jedna przy merge; bramka dev została |
| X3 (właściciel nowego wpisu DW) | Process Lead | tak | `da0f4dc2`, `sessions.md:58`; DW-590 do DW-597 mają ticket albo `backlog` |
| X4 (baza worktree dokumentu) | Process Lead | tak | `da0f4dc2`, `doc-merges.md`; brief tego retro ma `Base:` i `Base script:` |
| X5 (czas bramki, kroki pomiaru, Notes przez plik) | Process Lead | częściowo | czas i limit 60 min: `95706df4`; reguły o tekście w stringu PowerShell brak w `AGENTS.md` (szkoda wróciła: F12) |
| W1–W3 (AD-21, AD-23) | Winston | tak | ARCH:1285, :1286, :1466; `config-not-committed` jest w ARCH |
| ADR-1 (znacznik pomiaru) | Winston | tak | `046b0ef2`, `tools/live-run/adr-measure-marker-spends-the-one-measurement-on-any-result.md` |
| U1–U8 (odbiór użytkownika) | użytkownik | nie | plan `epic-nocna-sonda-dryfu-alder-acceptance.md`, `status: planned` |

## Action items

Retro nic nie zastosowało. Stan na 2026-12-25 po 1.9: W1–W3, D1, D2 i D4 przejął Initiative Lead i są scalone, a D5 jest zrobione. D3, D6 i D7 czekają w backlogu. P1–P8 to dalej propozycje.

### `remediation`: nowe tickety tej epiki

| # | Pozycja | Właściciel | Stan | Źródło |
|---|---|---|---|---|
| A1 | Zegar zmienia format 12/24 h bez restartu (ticket 1.9). | Epic Lead | zrobione, merge `8e4228c0` | F20 |

Innych pozycji nie ma. Każdy punkt `Done when` ma dowód w zakresie bez żywego biegu, a żaden znany defekt go nie łamie. Najpoważniejszy otwarty defekt (F2, DW-597) dotyczy skryptu instalacji, którego 1.8 celowo nie zmieniał.

### `document`: zmiany ponad epiką

| # | Zmiana | Właściciel | Skill | Źródło | Stan |
|---|---|---|---|---|---|
| W1 | EXPERIENCE: reguła kliku poza menu aplikacji; Enter po samym kasowaniu; teksty `textTooLong` i `taskUnavailable`, „Nieznane”, zegar 12 h; fokus po Wstecz w trybie przesuwania. Gdy (a) albo (b) zmieni zachowanie, trzeba też ticketu. | Sally, przez Initiative Leada | `bmad-agent-ux-designer` | F6 | scalone, merge `83bb1ca0` (UX-24 do UX-28). Zmianę zachowania (a) i (b) buduje ticket 2.9 w epic-wlasne-kafelki |
| W2 | AD-26: usunąć `setTileTitle` i `setUserName` z listy zmian albo zapisać, kto ich użyje (np. kreator). Rozstrzygnąć też regułę dla DW-594 (AD-17 i AD-24) i DW-592 (AD-17). | Winston, przez Initiative Leada | `bmad-agent-architect` | F3, F4, F7 | scalone, merge `376abbf8`: obie zmiany zniknęły z listy, a AD-17 ma reguły dla DW-592 i DW-594 |
| W3 | epic-wersja-angielska: usunąć z opisu napisy klawiatury ekranowej (zrobione w 1.8). | Sofia, przez Initiative Leada | `bmad-agent-po` | F8 | scalone, merge `b88ccc84` |

### `deferred`

| # | Pozycja | Właściciel | Źródło | Stan |
|---|---|---|---|---|
| D1 | DW-597: zmienić właściciela z `backlog` na `epic-instalator`. Jego `Done when` 3 mówi, że naprawa zachowuje ustawienia, a EXPERIENCE:352 każe pokazać obecną wartość. Gdy autor ma reinstalować skryptem wcześniej, zrobić to w backlogu. | Sofia | F2 | scalone, merge `b88ccc84` |
| D2 | DW-594: zmienić właściciela na `epic-pilot-wersja-i-naprawa`, po decyzji z W2. Ta epika buduje naprawę configu jednym przyciskiem, więc trafi na tę samą listę odrzuconych. | Sofia | F3 | scalone, merge `b88ccc84` |
| D3 | DW-592: zostaje w backlogu, po decyzji z W2. | backlog | F4 | otwarte; regułę daje AD-17 (W2) |
| D4 | DW-593: zmienić właściciela na `epic-pilot-wersja-i-naprawa`, bo nauka pilota będzie zapisywać mapę wejścia. | Sofia | F5 | scalone, merge `b88ccc84` |
| D5 | Jeden przegląd niezależny (`bmad-review`) scalonego kodu 1.5, 1.7 i 1.8, najlepiej przed odbiorem na UM760. To 11 872 dodane linie bez drugiego czytelnika, w tym oba duże tickety ekranów z ryzykiem `high`. Nie blokuje werdyktu. | Epic Lead | F13 | zrobione 2026-12-25: high 0, medium 1, low 2 |
| D6 | DW-598: losowy przedrostek strony w `changeId`. | backlog | F21 | otwarte |
| D7 | DW-599: reguła `default`, gdy celu fokusu nie ma. | backlog | F22 | otwarte |

### `process`: do Process Leada

Każda pozycja jest też w sekcji „Environment improvements”, z tekstem zmiany.

| # | Zmiana | Właściciel | Źródło |
|---|---|---|---|
| P1 | `.gitattributes`: `merge=union` dla `.memlog.md` | Process Lead | F11 |
| P2 | `AGENTS.md`: pułapka polskiego cudzysłowu w PowerShell | Process Lead | F12 |
| P3 | Wyjątek od przeglądu niezależnego: węższy | Process Lead; zmiana reguły użytkownika z 2026-11-15 wymaga jego zgody | F13 |
| P4 | Osobny log dla każdego biegu bramki merge | Process Lead | F15 |
| P5 | Reguła mutexu obejmuje `dotnet build`; etap czyta kolejkę przed ciężkim biegiem | Process Lead | F16, F17 |
| P6 | Kruchy test, który zaczerwienił bramkę, ma pierwszeństwo przed nowymi ticketami | Process Lead | F14, F19 |
| P7 | Przejście etapów z `bmad-build-auto` na `bmad-agent-dev` | Process Lead | F18 |
| P8 | Skrócić `AGENTS.md` o akapit o pomiarze pauzy | Process Lead | lens 3 |

## Environment improvements

Ranking według wartości. Status każdej pozycji: **proposed**.

1. **P1, automat zamiast ręcznego scalania.** Dodać do `.gitattributes` linię `.memlog.md merge=union`, obok takiej samej linii dla `build-metrics.jsonl`. Dowód: 4 z 4 konfliktów tej epiki dają przez union ten sam plik co ręcznie. Granica: gdy dwie gałęzie zmienią pole `updated` w nagłówku, union zostawi obie linie.
2. **P2, pułapka do `AGENTS.md` („Known pitfalls”).** Proponowany tekst: `PowerShell reads the quotation marks „ ” “ as ". In a double-quoted string they end the string, and a call can drop the rest of the text with no error (1.7 cut two sentences of the architecture). Write Polish prose with the Edit tool, or from a single-quoted here-string.` To też domyka resztę X5 poprzedniego retro.
3. **P4, dowód czerwonej bramki.** W `merge_checks` (`_bmad/custom/fp-lead-core.toml:55`) zmienić nazwę logu na `<ref>-merge-gate-<k>.log`, gdzie `<k>` liczy biegi. Etap review pisze do `<ref>-review-gate-<k>.log`.
4. **P5, reguła mutexu w `fp-ticket-lead/SKILL.md:50`.** (a) Dopisać, że `dotnet build` rozwiązania bez `-p:SkipWebBuild=true` to też bieg testów. (b) Dopisać do briefu etapu: „Before each gate and each full test run, call `list_queued_prompts` for this session and follow what waits there.” Etap pod `/goal` dostaje dziś polecenie dopiero po turze.
5. **P3, przegląd niezależny.** W `step-04` wyjątek „if none can be named, it is `false`” wygrywa z liczbą poprawek. Plan 1.7 nazwał w „Ryzykach” niesprawdzony fokus WebView2, a mimo to wpisał `false`. Propozycja do `_bmad/custom/bmad-build-auto.toml`: wyjątek nie działa, gdy sekcja ryzyk planu nazywa niesprawdzone zachowanie kodu. Liczba poprawek zostaje jedynym wyzwalaczem, więc decyzja użytkownika z 2026-11-15 (ryzyko ticketu nie włącza przeglądu) się nie zmienia.
6. **P6, kruche testy.** W `ticket-builds.md` („A red the ticket did not cause”) dopisać: gdy test z otwartym wpisem DW zaczerwieni drugą bramkę, jego naprawa idzie przed startem następnego ticketu. `TestWaitTests` zaczerwienił 7 bramek poprzedniej epiki i 4 tej. Process Lead może przy tym zmierzyć, czy bramka dev obok bramki merge coś znajduje: od 1.4 do 1.8 pierwsza pełna bramka dev każdego ticketu była zielona, a czerwona z winy kodu była tylko w 1.3.
7. **P7, wycofywany skill.** Zmienić tabelę „Stages” w `fp-ticket-lead/SKILL.md:32-33`, nadpisanie `_bmad/custom/bmad-build-auto.toml` i trasy `build-plan` i `build-dev`. Najpierw jeden ticket próbny, bo nadpisanie niesie reguły projektu.
8. **P8, odchudzenie `AGENTS.md`.** Linia 59 (1298 znaków) opisuje pomiar pauzy Netflixa, którego nikt nie planuje od 2026-11-05. Przenieść ją do nagłówka `tools/pause-measure.ps1` i zostawić jedno zdanie z odsyłaczem.

Repo nie ma `REVIEW.md`, `CONTRIBUTING.md`, `TESTING.md` ani `GLOSSARY.md`. Ta epika nie dała powodu, żeby je tworzyć.

## Acceptance list

Punkty, które sprawdza tylko użytkownik na UM760. Najpierw kandydat do instalacji według `docs/release.md`, razem z regułą P7 (`--check-config` na prawdziwym `config\`). Log: `%LOCALAPPDATA%\MediaStation\logs\mediastation-*.jsonl`.

| # | Co zrobić | Dobry wynik |
|---|---|---|
| U1 | Zrób kopię `config\`. Zaktualizuj aplikację i uruchom ją. Otwórz Netflix. | Powitanie ma imię „Eliza”, teksty są po polsku, kafelki stoją jak przedtem, Netflix jest zalogowany. `apps.json`, `input.json` i `settings.json` są równe kopii. Jest nowy `preferences.json` i folder `config\last-good\`. Log nie ma `preferencesWritesHeld` ani `preferencesWriteFailed`. |
| U2 | Pilotem wejdź w „Ustawienia” i wróć przyciskami Wstecz i Home. | Strzałki, OK, Wstecz i Home wystarczą. Zawsze widać jeden fokus. |
| U3 | Zostaw Netflix w tle i ukryj jego kafelek. Potem pokaż go. | Dialog pyta o zamknięcie. Netflix się zamyka, kafelek znika, a pulpit Windows nie miga. Kafelek wraca na swoje miejsce. |
| U4 | Przestaw kafelek i nadaj mu nazwę. | Ekran główny zmienia się od razu, bez restartu. Log nie ma nowego wpisu `start`. |
| U5 | Zmień imię klawiaturą ekranową, a potem je usuń. Powtórz zmianę fizyczną klawiaturą. | „Gotowe” zapisuje, Wstecz cofa. Puste imię daje powitanie bez imienia. Litery z fizycznej klawiatury trafiają do pola. Log ma `textCommitted` bez wpisanego tekstu. |
| U6 | Zmień język na English i z powrotem. Potem, przy działającej MediaStation, zmień w Windows format godziny z 24 h na 12 h i z powrotem. | Nowe ekrany i klawisze ekranowe zmieniają język od razu. Zegar pokazuje `AM` albo `PM` bez restartu, a potem wraca do 24 h (naprawa z 1.9). Log nie ma `regionChangeHandlerFailed`. Stare ekrany zostają po polsku (to jest plan). |
| U7 | Wyłącz start z Windows i uruchom komputer ponownie. Włącz go i powtórz. Nie uruchamiaj między tymi krokami `install.ps1` (DW-597). | Po wyłączeniu MediaStation nie startuje sama, a po włączeniu startuje. |
| U8 | Uruchom obie sondy według `sonda-moonlight-um760.md` i `sonda-kafelkow-um760.md`. | Powstają dwa raporty. Kod 0 albo 1 z raportem to dobry wynik. Oddaj tylko pliki raportów. Od nich zależą epic-hosty-moonlight i epic-wlasne-kafelki. |
| U9 | Kliknij kafelek, przełącznik i klawisz ekranowy pilotem z kursorem albo myszą. | Klik działa jak OK. Kursor znika po 3 s. Znana luka: menu aplikacji zamkniesz tylko wyborem pozycji albo przyciskiem Wstecz. |
| U10 | Obejrzyj ustawienia i klawiaturę na telewizorze 4K, z kanapy. | Tekst jest ostry i czytelny, a napisy nie są ucięte. |
| U11 | Otwórz klawiaturę ekranową nad wyszukiwarką Netflixa. | Klawiatura działa jak przed aktualizacją, bez nowego rzędu znaków. |

Decyzje `(auto)`, które użytkownik może cofnąć przy odbiorze:

- Nowy dom z choć jednym ręcznym plikiem technicznym dostaje „Eliza”, polski i zakończony kreator (E01-REQ-02, plan 1.4).
- Gdy ustawienia są zamknięte, nieudany zapis nie daje komunikatu (E01-REQ-18, węższa wersja).
- Zmiana żadnego ustawienia nie restartuje ekranu, choć INV-1 na to pozwala.
- Ekran błędu konfiguracji zostaje w tej epice bez przycisków.
- 1.1 nie wychodzi w wydaniu bez 1.4 (Notes). Odrzucenie samego 1.4 zatrzymuje więc też 1.1.

## Optional code follow-ups

- `bmad-agent-dev`: `dotnet build` dawał w 1.4 od 11 do 18 ostrzeżeń, zależnie od biegu, m.in. `NU1903` dla `YamlDotNet` 18.1.0 (znana podatność paczki). Żadne nie jest z plików ticketu 1.4, a plan oczekiwał zera (plan 1.4, linie 153, 219, 255 i 292). Retro nie budowało rozwiązania.

## Verdict

**accepted-with-open-items** (werdykt maszyny, kryteria zadeklarowane w `Done when` 1–6).

- `pending_tickets` jest puste: 9 z 9 `done`. Ostatnia bramka jest zielona na drzewie ze wszystkimi ticketami.
- `Done when` 1–6 są spełnione w zakresie testów, headless Edge i atrap. `Done when` 5 jest spełnione w całości.
- Przegląd niezależny nie znalazł błędu `high`. Jedyny błąd `medium` (F20) naprawił ticket 1.9.
- Otwarte zostaje działanie na prawdziwym sprzęcie (F1; U1–U11) i wpisy DW-592, DW-593, DW-594, DW-597, DW-598 i DW-599. Każdy wpis ma właściciela.
- Dalsza remediacja nie jest potrzebna przed odbiorem.
- Uzupełnienie po 1.9 nie zmienia werdyktu.
- Epikę zamyka dopiero „accepted” od użytkownika.

## Assumptions

- Zakres to folder epiki z briefu. Diffy merge'y mierzone są wobec pierwszego rodzica. Zakres `ae7ce439..HEAD` ma też tickety backlogu, więc liczba 255 plików w F1 nie jest liczbą samej epiki.
- Wyłączony żywy bieg nie obniża werdyktu do `rejected`. Tak samo liczyło poprzednie retro, a `AGENTS.md` każe wtedy oprzeć się na testach.
- Za poprzednie retro przyjęto `epic-nocna-sonda-dryfu`, bo ta inicjatywa nie ma wcześniejszej epiki.
- Liczba 23 bramek do 1.8 (F19) pochodzi z logów i stanu Epic Leada. Obejmuje bramkę bazową i biegi zatrzymane.
- Retro nie robiło przeglądu kodu. Ustalenia o kodzie pochodzą z planów, wpisów DW i z miejsc, które retro samo przeczytało.
- Retro zapisało pozycje akcji tylko jako propozycje. Inne sesje wykonały potem W1–W3, D1, D2, D4 i D5. Nowych wpisów `DW-NEW-retro-ustawienia-<k>` nie ma, bo każda odroczona wada ma już swój wpis, także F21 i F22.
