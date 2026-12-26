---
type: initiative
tracker_id: "MED-16"
remote: "nimbalyst://MED-16"
tracker_status: done
title: "Testy bez pulpitu i nocne smoke testy adapterów"
parent: none
sources:
  - _bmad-output/initiative-headless-tests/brief-headless-tests/brief-headless-tests.md
  - _bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md
companions:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
after: [initiative-mediastation-mvp]
assignee: ""
risk: medium
status: done
---

# Testy bez pulpitu i nocne smoke testy adapterów

## Description

Od 2026-11-29 MediaStation jest budowana bez żywego E2E. Ta inicjatywa daje zestaw testów, który nie zajmuje komputera, i dowód, że rekompensuje utratę żywych checków. Składa się z mapy pokrycia, testów bez pulpitu dla luk (w tym kontraktu strony w headless Edge), CI w GitHub Actions, nocnej sondy dryfu UI Netflixa i zmiany flow: żywe checki biegną raz na epikę, po sprawdzeniu bezczynności, a nie przy każdym tickecie. Źródła: brief i badanie z `sources:`.

## Outcome

Użytkownik ma wolny komputer w czasie budowy ticketów i wie, co testy pokrywają; domownicy nie trafiają na zepsuty driver.

## Requirements

- R1 (brief SC1): Każda pozycja żywych checków ma w mapie pokrycia status „pokryte testem bez pulpitu” (z nazwą testu) albo „luka” (z powodem). Dowód: plik mapy bez pozycji bez statusu.
- R2 (brief SC2): Każda luka ma test bez pulpitu albo wpis „tylko żywy check” z powodem (np. DRM, dźwięk, Moonlight). Dowód: mapa bez luki bez rozstrzygnięcia.
- R3 (brief SC3, Notes (c)): Ticket Lead nie uruchamia żadnego żywego checku. Epic Lead uruchamia żywy bieg raz na epikę, po sprawdzeniu bezczynności. Dowód: `fp-lead-core` i `fp-epic-lead` opisują ten flow, a zapis builda ticketu nie ma żywego checku.
- R4 (brief SC4): Żaden żywy bieg (checki epiki, sonda, pomiar ekranów) nie startuje, gdy użytkownik używa komputera. Dowód: test sprawdzenia bezczynności i wpis w logu biegu.
- R5 (brief SC5): Każda regresja z żywego biegu dostaje od Epic Leada ticket naprawczy w tej samej epice. Build naprawczy dodaje test bez pulpitu albo wpis „tylko żywy check” w mapie. Epika idzie do odbioru użytkownika dopiero po zielonym żywym biegu.
- R6 (brief SC6): Nocna sonda wykrywa zmianę UI Netflixa, zanim zauważy ją użytkownik. Dowód: celowo zepsuty fixture lub driver daje czerwony raport następnego ranka.
- R7 (brief SC7): Testy bez pulpitu i `-SelfTest` żywych checków biegną w GitHub Actions przy każdym pushu. Dowód: zielony bieg workflow na `master`.
- R8 (brief scope, DW-347): Bramka `dotnet test` liczy pominięte testy z cechą `Desktop` i pokazuje ich liczbę. Dowód: raport bramki z liczbą pominięć.
- R9 (brief scope): Kontrakt strony dla drivera Netflixa biegnie w headless Edge, na nagranych fixture'ach, bez konta i bez foregroundu. Dowód: celowo zmieniony selektor w fixture'ze daje czerwony wynik.
- R10 (brief scope): `-SelfTest` każdego żywego checku biegnie przy każdym tickecie i w CI. Dowód: `merge_checks` i workflow CI wołają ten sam zestaw.
- R11 (Notes (b)): Pomiar „czy samo przeglądanie bez odtwarzania zajmuje jeden z 2 ekranów planu” biegnie tam, gdzie agent, po sprawdzeniu bezczynności. Wynik wyznacza okno godzinowe sondy.
- R12 (Notes (c)): Zmiana flow w `fp-epic-lead` i `fp-lead-core` jest pracą tej inicjatywy. Dowód: oba skille opisują żywy bieg raz na epikę i ticket naprawczy.

## Constraints

- C1 (Notes z 2026-11-28; badanie 3.2): Sonda tylko czyta strony przeglądania, nie otwiera `/watch`, trzyma `foreground.lock` i nie commituje. Ekran `limit` lub „konto w użyciu” daje wynik could-not-run, nie FAIL. Jeden bieg na noc i serwis. Sonda nie loguje się na nowo.
- C2 (Notes (a), (b)): Sonda i pomiar biegną tam, gdzie działa agent, głównie na ALDER, po sprawdzeniu bezczynności. To zastępuje „tylko na UM760” z 2026-11-28.
- C3 (badanie 3.1, ADR-B): Runner hostowany GitHub nigdy nie dotyka konta serwisu. Brak self-hosted runnera dla publicznego repo.
- C4 (badanie 2, AD-1, AD-13): AD-1 zabrania Playwrighta bez ADR. Harness headless Edge mieści się w AD-13. Fałszywki zostają po stronie testów.
- C5 (brief): Sygnał stopu: ta sama regresja (ta sama pozycja mapy) wraca po naprawie, albo epika potrzebuje więcej niż 3 buildów naprawczych po żywym biegu. Wtedy Initiative Lead pyta użytkownika, czy żywe checki mają biec częściej.
- C6 (AGENTS.md): Do czasu wdrożenia nowego flow żywe checki są wyłączone. Jedna sesja naraz napędza żywą maszynę. Każdy wpis biletu ma `hitl = false`.

## Done when

1. Mapa pokrycia jest pełna, a każda luka ma test bez pulpitu albo wpis „tylko żywy check” z powodem (R1, R2). (auto)
2. Ticket Lead nie uruchamia żywych checków, a Epic Lead uruchamia żywy bieg raz na epikę po sprawdzeniu bezczynności (po włączeniu `live_run` przez użytkownika); każda znaleziona regresja ma ticket naprawczy i test (R3, R4, R5, R12). (auto, zmiana 2026-12-02: klauzula o `live_run`)
3. Testy bez pulpitu, `-SelfTest` żywych checków i bramka z liczeniem pominięć `Desktop` biegną zielono w GitHub Actions na `master` (R7, R8, R10). (auto)
4. Kontrakt headless Edge dla drivera Netflixa czerwienieje po celowej zmianie selektora (R9). (auto)
5. Nocna sonda biegnie bez nadzoru (po decyzjach użytkownika o ustawieniach nocy i profilu Netflixa na ALDER), nie koliduje z użytkownikiem i daje czerwony raport po celowo zepsutym driverze (R6, R4, R11). (auto, zmiana 2026-12-02: warunek decyzji użytkownika)

## Boundaries

Granica: testy, CI, sonda i flow żywych checków. Poza zakresem: różnice sprzętowe między ALDER a UM760; drivery HBO Max i Disney+ (osobna inicjatywa `initiative-streaming-hbo-disney`); wybór narzędzi (np. Playwright, ADR A–C z badania) i cięcie na epiki, bo to decyzje planowania. Tracer path: mapa pokrycia → kontrakt headless dla luk Netflixa → CI → sonda → flow raz na epikę.

- Touch point: `fp-epic-lead` i `fp-lead-core` (moduł `fp`; zmiana flow) — owner: epic-granica-zywego-checku (granica L3/L4), epic-zywy-bieg-raz-na-epike (flow)
- Touch point: `tools/check-*` i `tools/run-all-check-selftests.ps1` (żywe checki i self-testy) — owner: epic-bramka-i-ci (self-testy w bramce), epic-mapa-pokrycia (kroki)
- Touch point: Netflix (strony przeglądania, tylko odczyt) — owner: epic-nocna-sonda-dryfu
- Touch point: GitHub Actions (nowy workflow CI; dziś jest tylko `release.yml`) — owner: epic-bramka-i-ci
- Must not change: lista flag hosta w produkcie (AD-1); `foreground.lock` pisze tylko runner żywego biegu

## References

- brief — `_bmad-output/initiative-headless-tests/brief-headless-tests/brief-headless-tests.md`, Success criteria i Scope
- research — `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md`, sekcje 3 (sonda), 5.2 (kandydaci na epiki), 5.3 (ADR A–C)
- architecture — `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md` (żywy dokument produktu; AD-1, AD-13, AD-18–AD-23)

## Notes

- Research: `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md` (commit 5139c79, 2026-11-28). Kandydaci na epiki (5.2) i ADR-y A–C (5.3) są do decyzji przy planowaniu tej inicjatywy.
- Decision (2026-11-28, decyzja użytkownika): nocna, nienadzorowana sonda dryfu UI na prawdziwych kontach jest dozwolona. Tylko odczyt stron przeglądania, bez `/watch`, tylko na UM760 i z `foreground.lock`. Część „tylko na UM760” zastąpiona decyzją (a) niżej.
- Decision (2026-11-28, decyzja użytkownika): jeden pomiar na UM760 jest dozwolony: czy samo przeglądanie Netflixa, bez odtwarzania, zajmuje jeden z 2 ekranów planu. Pomiar robi jedna sesja, gdy UM760 jest wolny; użytkownik nic nie robi. Wynik decyduje o oknie czasowym sondy. Miejsce pomiaru zastąpione decyzją (b) niżej.
- Idea (2026-12-01, decyzja użytkownika): ideą inicjatywy jest jej tytuł „Testy bez pulpitu i nocne smoke testy adapterów”, razem z badaniem `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md` i dwiema decyzjami z 2026-11-28 zapisanymi wyżej. Użytkownik przyjął je bez zmian. Jego słowa: „Dawaj lecimy z briefem”.
- Ścieżka setupu (2026-12-01, decyzja użytkownika): brief z Mary (`bmad-agent-analyst`), czyli ścieżka domyślna. Setup jest `coached`: użytkownik pracuje z Mary w jednej sesji. „Done when” ustala Sofia po pocięciu na epiki. Sofia pyta wtedy użytkownika (setup coached).
- Decision (a) (2026-12-01, (user)): nocna sonda dryfu biegnie tam, gdzie działa agent, głównie na ALDER, po sprawdzeniu bezczynności. To zastępuje „tylko na UM760” z decyzji z 2026-11-28.
- Decision (b) (2026-12-02, (user)): pomiar ekranów biegnie tak samo jak sonda (decyzja (a)): tam, gdzie działa agent, po sprawdzeniu bezczynności. To zastępuje „na UM760” z decyzji z 2026-11-28.
- Decision (c) (2026-12-01, (user)): żywe checki biegną raz na epikę, a nie przy każdym tickecie. Uruchamia je Epic Lead, po sprawdzeniu bezczynności. Każda regresja staje się ticketem naprawczym w tej samej epice. To zmiana flow w `fp-epic-lead` i `fp-lead-core` i jest częścią pracy tej inicjatywy.
- Decision (2026-12-02 (auto), Sofia, spec): „Done when” 1–5 wzięte z kryteriów sukcesu briefu i pokrywają R1–R12. Setup był `coached`, ale ta sesja jest `headless`, więc użytkownik może je zmienić po cięciu na epiki (zob. „Ścieżka setupu” wyżej).
- Open question: Czy ALDER ma zalogowany profil Netflixa? Żywe checki, sonda i pomiar biegną głównie na ALDER, więc potrzebują kopii zalogowanego profilu. Właściciel: planowanie (Sofia z użytkownikiem). Rozstrzygnąć przed pierwszym żywym biegiem; czeka na to sonda, pomiar ekranów i żywy bieg epiki.
- Resolved (2026-12-02 (auto), Sofia): pytanie „Wybór narzędzi (własny klient CDP czy Playwright) i ADR A–C” jest rozstrzygnięte w AD-18–AD-23 (commit c6bd7dd, Winston): własny klient CDP w Node (`tools/cdp.mjs`), Playwright zakazany, headless Edge L3 poza żywym biegiem, konto tylko na maszynie agenta, jedna bramka `tools/run-gates.ps1`, `live_run`, mapa pokrycia i sonda dryfu. Architektura jest w `companions:`.
- Decision (2026-12-02 (auto), Sofia, cięcie): 7 epik w kolejności: `epic-granica-zywego-checku` (reguła w `AGENTS.md` i `fp-lead-core`, że headless Edge L3/L4 nie jest żywym checkiem; pierwsza, bo poprzedza każdy ticket L3), `epic-bramka-i-ci` (R7, R8, R10; DW-347, DW-348), `epic-mapa-pokrycia` (R1), `epic-kontrakt-strony-headless` (R9; DW-404), `epic-luki-mapy` (R2), `epic-zywy-bieg-raz-na-epike` (R3–R5, R12: `live_run`, koniec starego `live_checks`, `MS_FOREGROUND_LOCK_OWNER`, pole `excluded`, żywy bieg raz na epikę), `epic-nocna-sonda-dryfu` (R6, R4, R11). Kandydaci z badania 5.2 cięci według AD-18–AD-23; „przycięcie żywego E2E” z 5.2 weszło w epiki 5 i 6. Każdy wpis ticketu ma `hitl = false` (C6).
- Decision (2026-12-02 (auto), Sofia): „Done when” 1–5 sprawdzone z epikami: 1 → epiki 3 i 5; 2 → epiki 1 i 6; 3 → epika 2; 4 → epika 4; 5 → epika 7. Zmiany: punkt 2 zależy od włączenia `live_run` przez użytkownika, punkt 5 od jego decyzji o nocy i profilu na ALDER. Użytkownik potwierdza je po tym cięciu.
- Decision (2026-12-02 (auto), Sofia): DW-404 (15 plików PowerShell z własnym `ClientWebSocket`, AD-19) ma właściciela `epic-kontrakt-strony-headless`; pełna migracja nie jest w „Done when”.
- Open question (użytkownik): włączenie przełącznika `live_run`. Decyzja użytkownika, nie agenta; potrzebna przed pierwszym żywym biegiem (epika 6).
- Open question (użytkownik): ustawienia nocy na ALDER (sen, wygaszacz, blokada) dla nocnej sondy i żywego biegu bez nadzoru (epiki 6 i 7).
- Decision (2026-12-02 (user)): użytkownik potwierdził „Done when” 1–5 bez zmian, po cięciu na 7 epik (commit 5a05f52). Jego słowa: „1. Ok”. Linie „Done when” z `(auto)` zachowują znaczniki; użytkownik potwierdził je tym wpisem.
- Decision (2026-12-26, decyzja użytkownika; wykonanie Sofia, ran on ALDER): inicjatywa zamknięta, `status: done`. 7 epik jest `done`; tickety 3.25 i 3.26 są porzucone. Użytkownik odebrał epiki 2–7 na UM760 (`_bmad-output/releases/acceptance-0.4.0-dev.4-um760.md`), epikę 1 wcześniej.
- Decision (2026-12-26 (auto), Sofia, sprawdzenie zamknięcia, ran on ALDER): „Done when” 1, 3 i 4 mają dowód w repo. „Done when” 2 i 5 oraz część R4, R5, R6 i R11 stoją tylko na przyjęciu bez próby (A4–A8): żaden żywy bieg nie wystartował (`live_run = false`), pomiar ekranów nie biegł, zadanie sondy nie jest zarejestrowane i nie przeszła żadna noc. Te kroki należą do użytkownika i nie blokują zamknięcia: włączenie `live_run`, ustawienia nocy i profil Netflixa na ALDER, pomiar ekranów, okno sondy i rejestracja zadania. Zastępują one pytania otwarte wyżej. Regresja z pierwszego żywego biegu dostaje ticket w `backlog`. Otwarte wpisy `deferred-work.md` z właścicielem tej inicjatywy albo jej epik mają teraz właściciela `backlog`.
