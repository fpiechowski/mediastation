---
id: 13
type: bug
title: "Z logu aplikacji da się odtworzyć tekst wpisany D-padem w OSK"
parent: epic-osk
covers: [R7]
after: [11]
assignee: ""
refined: true
hitl: false
risk: high
severity: P1
---

# Z logu aplikacji da się odtworzyć tekst wpisany D-padem w OSK

## Description

Kto ma log aplikacji z dnia, w którym ktoś wpisywał tekst w OSK D-padem, może odczytać ten tekst litera po literze, choć żaden wpis nie zawiera go jako napisu. To przeczy wynikowi epiki („bez wycieku wpisanego tekstu”) i R7 w jego zamierzonym sensie, a dowody kontroli i fragmenty logów trafiają do publicznego repo, odbiór każe zaś wpisać prawdziwe wyszukiwanie i być może PIN. Po zmianie log z trybu `osk` mówi, co panel zrobił (wpisał, skasował, zamknął, przesunął fokus), ale nie pozwala odtworzyć, które klawisze wpisano. Źródło: retro epiki, F25 i R1 (2026-11-14).

## Reproduction

Ran on UM760 (MEDIASTATION / F7BSI / EliteMini Series), `master` `efc2264`, przebieg retro 2026-11-14.

1. Uruchom `tools/check-osk-netflix.ps1` (krok 3 wpisuje D-padem znacznik z 4 liter).
2. W logu aplikacji z tego przebiegu (`%LOCALAPPDATA%\MediaStation\logs\mediastation-<data>.jsonl`) weź wpisy od `oskOpened`: `action {kind, phase, source}` i `oskActionApplied {showId, kind, phase, focusChanged, typed, deleted, close}`.
3. Zacznij od klawisza `q` (pierwszy fokus każdego pokazania) i przesuwaj fokus po układzie panelu według kolejnych `kind`; każde `ok` z `typed:true` to wpisany klawisz.

Faktycznie: w logu z 2026-11-14 11:16:11–11:16:14 ciąg `down, down, ok(typed)`, `up, up, ok(typed)` … daje znacznik kroku 3 litera po literze (sprawdzone w retro; odtworzonego tekstu nigdzie nie zapisano). Oczekiwane: z wpisów logu nie da się ustalić wpisanych klawiszy. Kontrola przechodzi, bo krok 8 szuka znacznika tylko jako napisu.

## Cause Hypothesis

Log trybu `osk` niesie ciąg kierunków i OK, który razem z deterministycznym ruchem fokusu panelu (start na `q`) wskazuje klawisze. Dwa miejsca piszą ten ciąg: wpis `action` każdej Action z wątku Input (sprzed epiki, ta sama reguła w każdym trybie) i wpis `oskActionApplied` panelu (od 8.4, z `kind` i `phase`). Komentarz przy `oskActionApplied` zakłada, że wystarczy nie logować klawisza ani pozycji fokusu, co nie uwzględnia sekwencji `kind`. Testy prywatności sprawdzają tylko brak jednoznakowych napisów albo listę pól na dublerze `LogOskPort` z `tests/`, którego produkt nie używa, więc obie drogi przechodzą. Wpisy wskaźnika (`oskPointerApplied`) nie mają kierunku ani pozycji i tej drogi nie dotyczą.

## Acceptance Criteria

1. **Log trybu `osk` nie odtwarza wpisanych klawiszy**
   **Given** produkt z otwartą OSK nad polem
   **When** ktoś wpisuje D-padem i OK słowo z kilku liter, w tym z polskim wariantem przez long OK, „Usuń” i „Spacja”
   **Then** z wpisów logu aplikacji z tego czasu (wszystkich, nie tylko OSK) nie da się ustalić kolejności kierunków i OK, z której wynika którykolwiek wpisany klawisz; dotyczy to także Actions z pada i z klawiatury fizycznej
2. **Diagnostyka zostaje**
   **Given** ten sam przebieg
   **When** czyta się log
   **Then** każda Action przyjęta przez panel nadal zostawia ślad z `showId`, `typed`, `deleted`, `close`, `focusChanged` i czasem wpisu, a pokazanie, schowanie, odrzucenie (`oskActionDropped`) i wpisy wskaźnika są jak przed zmianą
3. **Poza trybem `osk` log wejścia bez zmian**
   **Given** tryby `shell` i `app`
   **When** przychodzą Actions
   **Then** wpis `action {kind, phase, source}` jest taki jak przed zmianą, a kontrole, które go czytają (Home, D-pad, pauza, akcje BrowserHost), dalej go znajdują
4. **Test na prawdziwych klasach pokrywa defekt**
   **Given** `dotnet test`
   **When** biegnie test z prawdziwym `WindowOskPort` i `LogActionSink`, który wpisuje D-padem słowo wieloznakowe i odtwarza z zebranych wpisów ciąg klawiszy tak jak w reprodukcji
   **Then** test pada na dzisiejszym kodzie i przechodzi po zmianie; zastępuje asercję brakującego jednoznakowego napisu w `WindowOskPortTests` i sprawdzenie listy pól na dublerze `LogOskPort` w `LogOskPortTests`, a lista dozwolonych pól sprawdza wpisy prawdziwego portu
5. **Żywa kontrola łapie ten wyciek**
   **Given** `tools/check-osk-netflix.ps1`
   **When** krok 8 sprawdza log przebiegu
   **Then** odtwarza ciąg klawiszy z wpisów tak jak w reprodukcji i zgłasza problem, gdy daje on znacznik; dotychczasowe asercje napisu znacznika i polskiej litery zostają
6. **Kontrole dalej działają**
   **Given** bieżąca maszyna
   **When** biegną raz `tools/check-osk-netflix.ps1` i `tools/check-netflix-dpad.ps1`
   **Then** obie kończą się kodem 0, a plan wymienia każdą kontrolę, która czyta `action` albo `oskActionApplied` w trybie `osk`, i co z nią zrobiono
7. **Albo: zmiana niepotrzebna, z dowodem**
   **Given** reprodukcja
   **When** biegnie na obecnym kodzie
   **Then** ciąg z logu nie daje wpisanego tekstu, z dowodem w Notes; wtedy 1–6 nie obowiązują

## Boundaries

- Tekst nadal nie przechodzi przez kolejkę Orchestratora i nie trafia do żadnego wpisu (Constraints epiki); `TextSink` `web` i `foreground` bez zmian.
- Zachowanie panelu, routing trybu `osk`, Intents i Events bez zmian; zmienia się tylko to, co trafia do logu.
- Reguła logu wejścia poza trybem `osk` się nie zmienia. Gdy wybrana droga tego wymaga, budowa kończy się `blocked` z tym pytaniem dla Winstona.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md, R7, Constraints, Outcome
- retro — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk-retrospective.md, F25, F28 (luka testów prywatności), Action items → R1
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-8 (ślad w logu), AD-9, AD-13, Consistency Conventions („Zmiana AD w budowie”)
- spec — _bmad-output/initiative-mediastation-mvp/spec-mediastation/spec-mediastation.md, Constraints (prywatność)
- logs — `%LOCALAPPDATA%\MediaStation\logs\mediastation-2026-11-14.jsonl` 11:16:11–11:16:14 i `osk-netflix-evidence-20261114-111546` na UM760 (poza repo; nie kopiować do repo)

## Notes

- Decision (2026-11-14 (auto), Sofia): wpis remediacji R1 w tej epice, nie DW, bo retro odrzuca odbiór z tego jednego powodu. Ryzyko `high`: prywatność wpisywanego tekstu (wyszukiwania, możliwy PIN profilu). Severity P1: wyciek tylko przez lokalny log i dowody, które agenci mogą skopiować do publicznego repo; produkt nie jest wydany.
- Decision (2026-11-14 (auto), Sofia): niezależny przegląd w osobnej sesji przed scaleniem (lekcja A6, `risk = high`). Poza kryteriami przegląd sprawdza: grep całego logu dnia z przebiegu kontroli pod kątem każdego wpisu z `kind` kierunku albo OK między `oskOpened` a `oskClosed` oraz że żaden inny wpis (`inputHub*`, ślad Orchestratora, `foregroundTextSent`) nie daje tego samego ciągu inną drogą.
- Decision (2026-11-14 (auto), Sofia): wpis buduje zmianę logu sam według „Zmiany AD w budowie” (wpis logu, AD-13), bez Winstona, dopóki reguła logu poza trybem `osk` się nie zmienia (retro R1).
- Decision (2026-11-14 (auto), Sofia): kontrola pauzy (`tools/check-netflix-pause.ps1`) nie biegnie w tym wpisie (DW-166, konto); zmiana nie dotyka `web/page`, więc bramka pauzy z diffu (lekcja L2 retro) i tak nie obowiązuje. Gdyby diff objął `web/page`, plan to nazywa i budowa kończy się `blocked`.
- Note: dziś `tools/check-osk-netflix.ps1` (`Send-PanelKey`) i krok 11 `tools/check-netflix-dpad.ps1` (`steps-11-search.ps1`) liczą jeden nowy `oskActionApplied` na klawisz i nie czytają jego pól; zmiana, która przestaje pisać wpis na każdy klawisz, dostosowuje te kontrole w tym wpisie. Żadna kontrola nie szuka dziś wpisu `action` w trybie `osk` (`check-home-s10`, `check-netflix-pause`, `check-browserhost-action` i kroki 3–7, 12–14 D-pada czytają go poza `osk`); budowa to potwierdza.
- Note: `refined: true` bez akceptacji użytkownika: tryb auto, delegacja Orchestratora (2026-11-14 (auto)); kryteria wzięte z R1 retro.
