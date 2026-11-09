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

Po awarii MediaStation przy grającym odcinku użytkownik wcisnął Home na pilocie; w przerwie Home trafia do przeglądarki (AD-10, „Adopcja”), więc kiosk Netflixa przeszedł na stronę nowej karty Edge. Nowa instancja zaadoptowała ten kiosk jak zdrowy, a OK na kafelku pokazał stronę startową Edge (MSN) zamiast odcinka na pauzie. Po adopcji dokumentu spoza aplikacji kafelek ma prowadzić z powrotem do aplikacji według reguły AD-10, „Adopcja” → „Dokument spoza aplikacji” (DW-160, 2026-11-09): jedna nawigacja na adres startowy serwisu, a gdy strona się nie zgłosi, `Failed` z „Uruchom ponownie”. Ryzyko `high`: adopcja idzie po każdej awarii i każdej aktualizacji (AD-17).

## Reproduction

1. UM760, build z `8a33bf6`, Netflix gra odcinek (`pagePlayback playing`).
2. `Stop-Process -Id <pid MediaStation> -Force`.
3. W przerwie Home na pilocie (Edge kiosku przechodzi na `edge://newtab/`, w pierwszym podejściu odbioru na `about:blank`).
4. Start MediaStation (`A launch`), OK na kafelku Netflixa, strzałki, OK.
5. Actual (odbiór epiki 7, S29 powtórzenie – S31, 2026-11-08): `probeExisting adopted rootPid 14636`, `appAdopted`, `adoptionProbed result=noRuntime action=reload`, `pageReloaded trigger=adoption`, potem `pageScreen error root=true` (21:47:46Z); `foregroundChanged app` po OK, 3 × `pageActionDelivered`, 0 × `pagePlayback playing`; `/json/list` na porcie 9224 pokazuje `edge://newtab/`; użytkownik widzi stronę startową Edge.
6. Expected (AD-10, „Dokument spoza aplikacji”): OK na kafelku pokazuje stronę startową Netflixa (`/browse` albo bramkę profili), a odcinek wraca przez „Kontynuuj oglądanie”; gdy strona po nawigacji się nie zgłosi, kafelek jest `Failed` z „Uruchom ponownie” w menu; nigdy strona przeglądarki.

## Cause Hypothesis

Pytanie adopcji rozróżnia tylko dokument z PageRuntime i bez niego, a host nie czyta `matches` manifestu; dokument spoza originu aplikacji dostaje ten sam cichy reload co podmieniony dokument Netflixa, a reload `edge://newtab/` zostaje stroną nowej karty. Strona bez drivera zgłasza `error`, a kafelek traktuje aplikację jak żywą. DW-137 (Renew w czasie pytania adopcji) leży na tej samej ścieżce.

## Acceptance Criteria

1. **Dokument spoza aplikacji wraca na adres startowy**
   **Given** kiosk aplikacji `web`, którego główna ramka w chwili adopcji nie pasuje schematem i hostem do żadnego wzorca `matches` manifestu drivera (`edge://newtab/`, `https://ntp.msn.com/…`, `about:blank`, inny origin)
   **When** MediaStation startuje i adoptuje kiosk
   **Then** dokument nie dostaje pytania ani reloadu adopcji, tylko dokładnie jeden `Page.navigate` na `startUrl` manifestu, także w `Background`; po pierwszym przyjętym `hello` OK na kafelku pokazuje stronę startową serwisu, a krok `pause` adopcji idzie po tym `hello` (AD-10, „Dokument spoza aplikacji”)
2. **Brak `hello` albo błąd nawigacji daje `Failed`**
   **Given** ta sama adopcja, a po nawigacji strona nie zgłasza `hello` albo nawigacja kończy się wyjątkiem CDP lub niepustym `errorText`
   **When** mija `cdpReconnectTimeout` liczony od wysłania `Page.navigate`
   **Then** kafelek jest `Failed` (`CdpLost`), a „Uruchom ponownie” z menu otwiera aplikację od nowa; błąd nawigacji daje wcześniej wpis `pageNavigateFailed {appId, trigger: adoption}`; strona przeglądarki nie jest pokazana jako aplikacja
3. **Log mówi, co adopcja zastała**
   **Given** adopcja dokumentu spoza aplikacji
   **When** reguła się wykonuje
   **Then** log ma `adoptionProbed {appId, result: foreign, action: navigate, origin}` na `Info`, gdzie `origin` to origin przeglądarkowy dla `http(s)` (`https://ntp.msn.com`) albo sam schemat (`edge:`, `about:`), nigdy ścieżka ani query; wysłana nawigacja daje `pageNavigated {appId, trigger: adoption}`, a nie `pageReloaded`
4. **Reconnect i Renew przed pierwszym `hello` też sprawdzają origin**
   **Given** sesja po adopcji dokumentu spoza aplikacji, przed pierwszym przyjętym `hello` po nawigacji
   **When** przychodzi reconnect albo Renew
   **Then** po odczycie drzewa ramek origin jest sprawdzany przed porównaniem `loaderId`: dokument spoza aplikacji dostaje jedną nawigację na `startUrl` z tym samym dalszym ciągiem i logiem (`trigger: adoption`), dokument aplikacji idzie zwykłą ścieżką DW-56; po pierwszym `hello` reconnect originu nie sprawdza; nigdy więcej niż jedna nawigacja na adopcję i na każdy taki reconnect albo Renew
5. **Manifest odrzuca złe dopasowanie**
   **Given** `manifest.json` drivera z wzorcem `matches` spoza składni match pattern Chromium albo ze `startUrl`, który nie pasuje do żadnego wzorca
   **When** `DriverManifest.Parse` go czyta
   **Then** manifest jest odrzucony z powodem; dopasowanie originu to jedna czysta funkcja w Core, w której ścieżka wzorca się nie liczy (AD-6)
6. **Zwykła adopcja się nie zmienia**
   **Given** kiosk Netflixa na grającym `/watch` z PageRuntime albo bez niego, a także adopcja z `frameTreeUnread` (znane ograniczenie AD-10)
   **When** MediaStation adoptuje go po awarii
   **Then** wynik jest taki jak w S29 (powtórzenie) i S32: `adopted`, `adoptionProbed` z `result` innym niż `foreign`, najwyżej jeden `pageReloaded {trigger: adoption}` i zero `pageNavigated {trigger: adoption}`, odcinek na pauzie, OK wznawia
7. **Tests cover the condition found and fixed**
   **Given** the test suite and `tools/check-browserhost-adopt.ps1`
   **When** they run
   **Then** a test that fails on the defect and passes on the fix covers the reproduction for `edge://newtab/` and `about:blank`, and one covers each related case the fix touched (kryteria 2, 4, 5); żywa kontrola liczy `pageReloaded` i `pageNavigated` osobno, sprawdza kryterium 6 na swoich dotychczasowych przebiegach, a kryteria 1 i 3 na nowym przebiegu z dokumentem spoza aplikacji
8. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run on the current code
   **Then** the expected behavior already holds, with the evidence recorded in Notes — this supersedes 1–7

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R2
- acceptance — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/epic-netflix-dpad-um760-acceptance.md, „Wyniki: przebieg 2”, S29, S29 (rerun 1), S30, S31 i słowa użytkownika pod tabelą
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-10 („Adopcja” → „Dokument spoza aplikacji”, „Przerwa MediaStation”), AD-1 (`Page.navigate` tylko na `startUrl`), AD-6 (`matches`), AD-14 (gotowość po `hello`)
- ledger — _bmad-output/initiative-mediastation-mvp/deferred-work.md, DW-137, DW-160
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-dpad/tickets/story-adopcja-pyta-strone-i-przeadowuje-dokument-bez-pageruntime-plan.md

## Notes

- Decision (2026-11-09 (auto), Sofia, replan po `f6a4398`): reguła z AD-10, „Adopcja” → „Dokument spoza aplikacji”, i punkt „Przerwa MediaStation” (DW-160 rozstrzygnięte) dają kryteria 1–6 wprost; kryterium 5 to walidacja `DriverManifest.Parse` z AD-6, a kryterium 4 sprawdzanie originu przy reconnekcie i Renew przed pierwszym `hello`. Wcześniejszy warunek `Status: blocked` przy milczącej AD-10 usunięty. Powrót historią i samo `Failed` odrzuciła architektura; nie wracają tu.
- Poza wpisem (AD-10, „Przerwa MediaStation”): wyłączenie Home i Back Edge w przerwie (polityka `ConfigureKeyboardShortcuts` w Deferred spine'u), okno domyślnej przeglądarki otwarte przez powłokę Windows poza profilami MediaStation i skrócenie przerwy przez `--supervise` (epic-deploy-resilience).
- Open question: czy `matches` w manifeście Netflixa (dziś `https://www.netflix.com/*`) obejmuje każdy origin, na którym serwis legalnie stoi, także logowanie i bramkę profili (AD-6); bez tego adopcja w trakcie logowania nawiguje na `startUrl`. Budowa sprawdza to na fixture'ach i żywej sesji i rozszerza wzorce, jeśli trzeba.
- DW-137 (Renew w czasie pytania adopcji) zostaje otwarty; budowa ocenia go tylko wtedy, gdy zmiana ścieżki Renew z kryterium 4 go dotyka.
- Decision (2026-11-09 (auto), Sofia): ryzyko `high`; check beyond the criteria: żywe powtórzenie S29–S31 z Home w przerwie w odbiorze tej epiki na UM760.
