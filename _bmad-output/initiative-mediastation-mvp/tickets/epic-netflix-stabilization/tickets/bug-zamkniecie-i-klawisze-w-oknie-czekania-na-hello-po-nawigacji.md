---
id: 12
type: bug
title: "Zamknięcie i klawisze w oknie czekania na `hello` po nawigacji adopcji logują ostrzeżenia"
parent: epic-netflix-stabilization
covers: [R4]
after: []
refined: true
hitl: false
risk: high
severity: P3
---

# Zamknięcie i klawisze w oknie czekania na `hello` po nawigacji adopcji logują ostrzeżenia

## Description

Po adopcji kiosku, którego dokument jest spoza aplikacji, host robi jedną `Page.navigate` na `startUrl` i czeka na `hello` do `cdpReconnectTimeout` (AD-10, „Dokument spoza aplikacji”, od 12.3). W tym oknie kafelek nie jest jeszcze `Failed`, więc zamknięcie albo restart z menu kafelka loguje `warn pagePrepareCloseDropped` i `warn closeResolved {dropped}`, a klawisz `warn pageActionDropped {noRuntime}`. To oczekiwana ścieżka, jak zamknięcie z `Failed`, które od 12.7 idzie na `info`; dziś daje ostrzeżenia w scenariuszu S29–S31 odbioru i łamie R4.

## Reproduction

1. `master` `6b291b9`; Netflix adoptowany z kioskiem na `edge://newtab/` (jak S30 odbioru epiki 7 albo przebieg dokumentu spoza aplikacji w `tools/check-browserhost-adopt.ps1`).
2. Przed `hello` nowej strony (w oknie `cdpReconnectTimeout`) zamknięcie albo restart z menu kafelka; osobno klawisz z pilota.
3. Actual (retro F2.3, odczyt źródła): `warn pagePrepareCloseDropped`, `warn closeResolved {outcome: dropped}`, `warn pageActionDropped {reason: noRuntime}`.
4. Expected: te same wpisy, pola i powody na `info`, z powodem mówiącym, że adopcja czeka na stronę; zamknięcie idzie dalej jak dziś (AD-14).

## Cause Hypothesis

Poziom wpisu zależy od sygnału „zamknięcie zaczęte w `Failed`”, który Orchestrator liczy ze stanu kafelka; okno adopcji nie ma swojego stanu ani sygnału, więc host i pętla Orchestratora traktują je jak zdrową aplikację, która nie odpowiedziała. Ścieżka klawiszy nie ma żadnego takiego sygnału.

## Acceptance Criteria

1. **Zamknięcie i restart w oknie adopcji bez ostrzeżeń**
   **Given** adopcja dokumentu spoza aplikacji po `Page.navigate`, przed `hello` i przed `Failed`
   **When** użytkownik zamyka albo restartuje aplikację z menu kafelka
   **Then** `pagePrepareCloseDropped` i `closeResolved {dropped}` są na `info` z nazwanym powodem, a aplikacja zamyka się albo restartuje jak dziś
2. **Klawisz w oknie adopcji bez ostrzeżenia**
   **Given** ten sam stan
   **When** przychodzi klawisz
   **Then** `pageActionDropped` jest na `info` z nazwanym powodem
3. **Zdrowa aplikacja dalej ostrzega**
   **Given** aplikacja z gotową sesją strony, która przestała odpowiadać
   **When** zamknięcie nie zostaje dostarczone albo przychodzi klawisz bez runtime
   **Then** wpisy zostają `warn` jak dziś, a `closeResolved {timeout}` jest `warn` zawsze
4. **Po `Failed` bez zmian**
   **Given** okno adopcji minęło bez `hello` i kafelek jest `Failed`
   **When** użytkownik restartuje z menu
   **Then** zachowanie i poziomy są jak po 12.7
5. **Tests cover the condition found and fixed**
   **Given** the test suite
   **When** it runs
   **Then** host and Orchestrator tests that fail on `6b291b9` and pass on the fix cover criteria 1–3, `dotnet test` is green, and `tools/check-browserhost-adopt.ps1` and `tools/check-browserhost-restart.ps1` exit 0 on the current machine
6. **Or: no change is needed, with proof**
   **Given** the reproduction
   **When** it is run on the current code
   **Then** the entries are already `info`, with the evidence in Notes — this supersedes 1–5

## Boundaries

- Reguła AD-10 (jedna `Page.navigate`, brak `hello` → `Failed`) i jej wpisy `adoptionProbed`, `pageNavigated` bez zmian.
- Zwykła adopcja grającego `/watch` i zamknięcie z `Failed` po 12.7 bez zmian.
- Nazwy wpisów i ich pola bez zmian; zmienia się tylko poziom i powód.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization.md, Requirements R4, R2
- retro — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/epic-netflix-stabilization-retrospective.md, F2.3, F2.19, Action items N2
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md, AD-10 („Adopcja” → „Dokument spoza aplikacji”), AD-14
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/tickets/bug-restart-netflixa-w-failed-z-menu-kafelka-loguje-pagepreparec-plan.md
- plan — _bmad-output/initiative-mediastation-mvp/tickets/epic-netflix-stabilization/tickets/bug-po-adopcji-kiosku-na-stronie-nowej-karty-ok-na-kafelku-pokaz-plan.md

## Notes

- Decision (2026-11-10 (auto), Sofia): ryzyko `high`, bo zmiana dotyka ścieżki zamknięcia i adopcji BrowserHost, a szew 12.3 × 12.7 wyszedł dopiero w retro. Poza kryteriami: niezależny przegląd w osobnej sesji „Review” przed scaleniem (retro, lekcja A6).
- Decision (2026-11-10 (auto), Sofia): sygnał idzie w komendzie, jak `appFailed` (AD-14: host bierze poziom wyłącznie z komendy, nie ze stanu kafelka); kształt pola wybiera budowa. Dopisek do AD-14 idzie do rejestru dla Winstona przy zamknięciu epiki, jak DW-176 (reguła zmian architektury w budowie to lekcja A5 retro, nierozstrzygnięta).
- Retro wskazuje miejsca w kodzie: `Orchestrator.Stop.cs` (`appFailed`), `BrowserHost.Transport.cs` (`DeliverPrepareCloseAsync`), `OrchestratorLoop.cs` (`LogCloseResolved`), test `BrowserHostTests.ForeignDocument.cs` (zamknięcie tylko po `Failed`). F2.19 (`AppFailed` wymagane w schemacie, domyślne `false` w C#) dotyczy tej samej ścieżki: budowa może je domknąć, jeśli i tak zmienia tę komendę; inaczej zostaje w rejestrze przy zamknięciu epiki.
