---
id: 3
type: bug
title: "Po adopcji kiosku na stronie nowej karty OK na kafelku pokazuje Edge zamiast Netflixa"
parent: epic-netflix-stabilization
covers: [R2]
after: [epic-netflix-dpad]
refined: true
hitl: false
risk: high
severity: P2
---

# Po adopcji kiosku na stronie nowej karty OK na kafelku pokazuje Edge zamiast Netflixa

## Description

Po awarii MediaStation przy grającym odcinku użytkownik wcisnął Home na pilocie; w przerwie Home trafia do przeglądarki (AD-10, „Adopcja”), więc kiosk Netflixa przeszedł na stronę nowej karty Edge. Nowa instancja zaadoptowała ten kiosk jak zdrowy, a OK na kafelku pokazał stronę startową Edge (MSN) zamiast odcinka na pauzie. Po adopcji dokumentu spoza aplikacji kafelek ma prowadzić z powrotem do aplikacji albo przejść w `Failed`, według reguły, którą dopisze architektura (DW-160). Ryzyko `high`: adopcja idzie po każdej awarii i każdej aktualizacji (AD-17).

## Reproduction

1. UM760, build z `8a33bf6`, Netflix gra odcinek (`pagePlayback playing`).
2. `Stop-Process -Id <pid MediaStation> -Force`.
3. W przerwie Home na pilocie (Edge kiosku przechodzi na `edge://newtab/`, w pierwszym podejściu odbioru na `about:blank`).
4. Start MediaStation (`A launch`), OK na kafelku Netflixa, strzałki, OK.
5. Actual (odbiór epiki 7, S29 powtórzenie – S31, 2026-11-08): `probeExisting adopted rootPid 14636`, `appAdopted`, `adoptionProbed result=noRuntime action=reload`, `pageReloaded trigger=adoption`, potem `pageScreen error root=true` (21:47:46Z); `foregroundChanged app` po OK, 3 × `pageActionDelivered`, 0 × `pagePlayback playing`; `/json/list` na porcie 9224 pokazuje `edge://newtab/`; użytkownik widzi stronę startową Edge.
6. Expected: kafelek pokazuje Netflixa (odcinek na pauzie, jeśli reguła AD-10 go odzyska) albo kafelek jest `Failed` z „Uruchom ponownie” w menu; nigdy strona przeglądarki.

## Cause Hypothesis

Pytanie adopcji rozróżnia tylko dokument z PageRuntime i bez niego; dokument spoza originu aplikacji dostaje ten sam cichy reload co podmieniony dokument Netflixa, a reload `edge://newtab/` zostaje stroną nowej karty. Strona bez drivera zgłasza `error`, a kafelek traktuje aplikację jak żywą. DW-137 (Renew w czasie pytania adopcji) leży na tej samej ścieżce.

## Acceptance Criteria

1. **Dokument spoza aplikacji nie zostaje na wierzchu**
   **Given** kiosk aplikacji `web`, którego dokument w chwili adopcji nie należy do originu aplikacji (`edge://newtab/`, `about:blank`, inny adres)
   **When** MediaStation startuje, adoptuje kiosk, a użytkownik naciska OK na kafelku
   **Then** na wierzchu jest strona aplikacji według reguły AD-10 dopisanej po DW-160, albo kafelek jest `Failed`, a „Uruchom ponownie” z menu otwiera aplikację od nowa; strona przeglądarki nie jest pokazana
2. **Log mówi, co adopcja zastała**
   **Given** ta sama adopcja
   **When** pytanie adopcji się kończy
   **Then** log ma wpis z wynikiem dla dokumentu spoza aplikacji, odróżnialnym od `noRuntime`, bez adresu strony poza nazwą schematu albo originu
3. **Zwykła adopcja się nie zmienia**
   **Given** kiosk Netflixa na grającym `/watch` z PageRuntime albo bez niego
   **When** MediaStation adoptuje go po awarii
   **Then** wynik jest taki jak w S29 (powtórzenie) i S32: `adopted`, najwyżej jeden `pageReloaded trigger=adoption`, odcinek na pauzie, OK wznawia
4. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** a test that fails on the defect and passes on the fix covers the reproduction for `edge://newtab/` and `about:blank`, and one covers each related case the fix touched (w tym DW-137, jeśli zmiana go dotyka)
5. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run on the current code
   **Then** the expected behavior already holds, with the evidence recorded in Notes — this supersedes 1–4

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R2
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, S29, S29 (rerun 1), S30, S31 i słowa użytkownika pod tabelą
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-10 („Adopcja”)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-137, DW-160
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/story-adopcja-pyta-strone-i-przeadowuje-dokument-bez-pageruntime-plan.md

## Notes

- Open question: reguła AD-10 dla dokumentu spoza aplikacji przy adopcji (DW-160, `owner: architecture`); kryterium 1 bierze ją z AD-10 po poprawce. Orchestrator puszcza `bmad-architecture` przed budową epiki („Document follow-ups”), więc wpis nie ma klucza `unknown`; gdy AD-10 nadal milczy w chwili startu, sesja budowy zatrzymuje się z `Status: blocked` i tym pytaniem.
- Decision (2026-11-09 (auto), Sofia): ryzyko `high`; check beyond the criteria: żywe powtórzenie S29–S31 z Home w przerwie w odbiorze tej epiki na UM760.
