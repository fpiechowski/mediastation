---
title: "Review: brief-headless-tests (rubric, user claims, structure and prose)"
reviewed: brief-headless-tests.md (status draft, updated 2026-12-01)
date: 2026-12-02
machine: ALDER (from .memlog.md; not re-identified in this review session)
---

# Review: brief-headless-tests

## Verdict

The brief is decision-ready and honest for a personal project: one clear thesis (free machine + known coverage, live checks once per epic), real evidence, scope stated. Its main weaknesses are two user claims stated more firmly than the memlog supports, a problem item with no solution part (DW-347), two solution parts with no success criterion, and terms that drift ("komputer"/"maszyna", "E2E"/"żywe checki"/"żywy bieg", "smoke testy adapterów"/"sonda dryfu UI").

## Rubric ratings

| Dimension | Rating | Note |
|---|---|---|
| 1. Decision-ready | strong | Thesis is clear; trade-offs in the alternatives table. |
| 2. Earned | strong | No theater; evidence from research and the user. One overclaim in "What makes it different" (H-1, M-5). |
| 3. Testable | adequate | Criteria 1–5 checkable, but parts 3 (probe), CI and the `-SelfTest` gate have no criterion; "zajęty", "bezczynność", "pozycja" undefined (M-2, M-3). |
| 4. Honest scope | adequate | Non-goals stated. Two inferences are untagged (H-2, M-4). |
| 5. Usable downstream | thin | Terms drift across sections; the PO agent will slice on these terms (M-1). |

Template "done when" lines:

- Executive summary: met. It says what, for whom, why now. One item (the probe "tylko czyta") is in the sections; nothing new is invented.
- Problem: met (user, cost: occupied machine before, unknown coverage now). DW-347 item has no answer in Solution (H-3).
- Solution: partly met. Every part answers a problem item, but problem item 4 (DW-347) gets no part.
- What makes it different: met, with one overclaim (M-5).
- Who it serves: met.
- Success criteria: partly met (M-2).
- Scope: met; boundary the user accepted (memlog l.36).

## Findings

### CRITICAL

None.

### HIGH

**H-1. User belief stated more firmly than the user said it.** `What makes it different`, table row 2: "Użytkownik uważa, że problemem był rytm „co ticket”, a nie samo E2E." Memlog l.22 records it as a guess: "Maybe the problem was running E2E per ticket instead of per epic." The section's whole argument rests on this sentence.
Fix: „Użytkownik przypuszcza, że problemem był rytm „co ticket”, a nie samo E2E.” Or confirm with the user and log the confirmation.

**H-2. Consequence of the stop signal is not in the memlog.** `Success criteria`, "Sygnał stopu": "Wtedy użytkownik wraca do decyzji, jak często biegną żywe checki." The user accepted the stop signal itself (memlog l.33), not what happens after it. The sentence assigns an action to the user that the user did not state.
Fix: tag it as an inference or confirm it: „Wtedy Initiative Lead pyta użytkownika, jak często mają biec żywe checki (auto, do potwierdzenia).” Or delete the sentence.

**H-3. A problem item has no solution part.** `Problem`, research bullet 4: "Bramka `dotnet test` może być zielona, gdy testy z pulpitem się pominęły (DW-347)." No Solution part and no Scope item fixes it. The research (epic-ci-bez-pulpitu) closes it with the CI work. The template rule "each part of the solution answers a part of the problem" also implies the reverse here: a PO agent will not know if DW-347 is in scope.
Fix: add to Scope "W zakresie": „bramka `dotnet test` liczy pominięte testy z pulpitem (DW-347);” and one clause in Solution part 2. Or move DW-347 to "Poza zakresem" with a reason.

### MEDIUM

**M-1. Terms drift; one word must have one meaning.** Found:
- "komputer" (exec summary, Solution 4, criteria 3–4, Who it serves) vs "maszyna" (Problem, Solution intro, part 2, What makes it different), plus "UM760"/"ALDER" in between.
- "E2E", "żywe E2E", "żywe checki", "live checki" (table row 1), "etap weryfikacji", "żywy bieg", "żywy bieg na koniec epiki", "checki na koniec epiki". Criterion 4 makes "żywy bieg" include the probe; criterion 5 uses "żywy bieg" for the end-of-epic checks only.
- Title and front matter "nocne smoke testy adapterów" vs body "nocna sonda dryfu UI"; "adapter" vs "driver".
- "build naprawczy" vs "naprawa" vs "remediacja" vs "nowy ticket tej samej epiki".
- "testy bez pulpitu" vs "testy, które biegną w tle" vs "szybkie testy" vs "headless".
Fix: add a short glossary after the TOC and use only these words:
> **Słownik.**
> - **Komputer**: komputer, na którym działa agent (dziś głównie ALDER). UM760 i ALDER nazywamy po nazwie.
> - **Żywy check**: skrypt `tools/check-*`, który używa foregroundu, Edge i konta Netflixa.
> - **Żywy bieg**: jedno uruchomienie wszystkich żywych checków na koniec epiki.
> - **Sonda**: nocny skrypt, który tylko czyta strony Netflixa i wykrywa zmianę UI.
> - **Test bez pulpitu**: test, który nie używa foregroundu, okien pulpitu ani konta serwisu.
> - **Build naprawczy**: ticket tej samej epiki, który naprawia regresję z żywego biegu.

Then replace "maszyna" with "komputer", "E2E" with "żywe checki" (keep "E2E" only once, for the history), "live checki" with "żywe checki", and in criterion 4 write „Żaden żywy bieg ani bieg sondy nie startuje…”. Rename the title to „Testy bez pulpitu i nocna sonda dryfu UI” (or define "smoke test adaptera" = sonda).

**M-2. Two solution parts and two scope items have no success criterion.** Part 3 (sonda), the GitHub Actions CI and the `-SelfTest` gate have none. The household benefit ("nie trafia na zepsuty driver") depends on the probe, but nothing checks the probe.
Fix: add, for example:
- „6. **Sonda wykrywa dryf.** Gdy Netflix zmieni UI, sonda zgłasza to w ciągu 1 doby, zanim zauważy to użytkownik.”
- „7. **CI chroni każdy push.** Testy bez pulpitu i `-SelfTest` każdego żywego checku biegną w GitHub Actions przy każdym pushu.”
(Exact thresholds are planning's; the brief needs only the checkable sign.)

**M-3. Key words in criteria are not defined.** Criterion 3 title "Komputer nie jest zajęty" is wider than its test ("Ticket Lead nie uruchamia żadnego żywego checku"). Criterion 4 "bezczynność" has no measure. Criterion 1 "pozycja żywych checków" has no unit (a script? a step?).
Fix: criterion 3: „**Ticket Lead nie zajmuje komputera.** Ticket Lead nie uruchamia żadnego żywego checku. Testy bez pulpitu nie zabierają foregroundu.” Criterion 1: „Każdy krok każdego żywego checku (`tools/check-*`) ma status…”. For "bezczynność", one sentence in Solution 4: „Agent uznaje komputer za bezczynny, gdy nikt go nie używa przez ustalony czas (próg ustala planowanie).”

**M-4. Fix-build route via Ticket Lead is not confirmed.** Criterion 5: "Ticket Lead buduje go jak każdy inny ticket…". Memlog l.34: Mary proposed it, "user to confirm in read-back"; no later entry confirms it. The sentence is not attributed to the user, but it is presented as settled.
Fix: get the confirmation and log it, or tag it: „…tak jak dziś remediację z retrospektywy (propozycja Mary, do potwierdzenia).”

**M-5. Overclaim in the differentiation.** `What makes it different`, last sentence: "zachowuje ochronę przed regresją, którą dało E2E". That is the hypothesis the success criteria test, not a fact.
Fix: „Zakładamy, że rytm „co epikę, gdy komputer jest bezczynny” daje taką samą ochronę przed regresją jak żywe checki przy każdym tickecie. Sprawdza to sygnał stopu.”

**M-6. Factual claim not backed by the sources.** `Problem`, "Co było": "każdy ticket hosta albo drivera przechodził etap weryfikacji (`fp-verification`) z żywymi checkami na UM760." The research (l.81) says "prawie każdy ticket" and "żywą maszynę", not UM760; AGENTS.md says verification ran on the current machine.
Fix: „Do 2026-11-29 prawie każdy ticket hosta albo drivera przechodził etap weryfikacji (`fp-verification`) z żywymi checkami na komputerze, na którym działał agent.”

**M-7. "Jedyny odbiorca" contradicts "Who it serves".** `Problem`: "Użytkownik, który jest jedynym deweloperem i odbiorcą MediaStation". `Who it serves` names the household and the wife, and says they see regressions first. The Problem section does not name them.
Fix: „**Kto ma problem.** Użytkownik, który jest jedynym deweloperem MediaStation. Domownicy, którzy pierwsi widzą regresję przed telewizorem. Ticket Leady, które budują tickety bez nadzoru.”

**M-8. Open question has the wrong deadline and scope.** "Wracamy do tego przed epiką z sondą." The per-epic live run also needs a logged-in Netflix profile on ALDER, and that run starts at the end of the first epic of this initiative, which may come before the probe epic. Only Netflix is in scope, but the question says "Profile serwisów".
Fix: „1. **Profil Netflixa na ALDER.** Żywe checki i sonda biegną tam, gdzie agent, czyli głównie na ALDER. Czy ALDER ma zalogowany profil Netflixa? Właściciel: planowanie (Sofia z użytkownikiem). Odpowiedź jest potrzebna przed pierwszym żywym biegiem albo przed epiką z sondą, co nastąpi wcześniej.”

### LOW

**L-1. Long sentences (STE: one idea per sentence).** Proposed rewrites:
- Exec l.25: "Użytkownik wyłączył je, aby szybciej zamknąć MVP, bo żywe checki przy każdym tickecie zajmowały komputer." → „Użytkownik wyłączył żywe checki, aby szybciej zamknąć MVP. Przy każdym tickecie zajmowały one komputer.”
- Exec l.27: "Żywe checki zostają, ale biegną raz na epikę, gdy komputer jest bezczynny, a każda znaleziona regresja od razu dostaje build naprawczy i nowy test." → „Żywe checki zostają. Biegną raz na epikę, gdy komputer jest bezczynny. Każda regresja, którą znajdą, od razu dostaje build naprawczy i nowy test.”
- Exec l.29: "Zyskuje użytkownik, który ma wolny komputer i wiedzę o pokryciu, oraz domownicy, którzy nie trafiają na zepsuty driver." → „Zyskuje użytkownik: ma wolny komputer i wie, co testy pokrywają. Zyskują domownicy: nie trafiają na zepsuty driver.”
- Solution part 3 (l.54): six facts and three decision dates in one paragraph. → split into a short list, decisions at the end:
  > 3. **Nocna sonda dryfu UI.** Sonda wykrywa zmianę UI Netflixa, zanim użytkownik zauważy ją przy oglądaniu.
  >    - Sonda tylko czyta strony przeglądania. Nie otwiera `/watch`. Trzyma `foreground.lock`.
  >    - Sonda biegnie na komputerze, na którym działa agent (dziś głównie ALDER). Przed startem sprawdza bezczynność, tak jak żywe checki.
  >    - Godziny biegu sondy zależą od jednego pomiaru: czy samo przeglądanie Netflixa, bez odtwarzania, zajmuje 1 z 2 ekranów planu. Pomiar biegnie tak samo jak sonda.
  >    - Decyzje użytkownika: 2026-11-28 (tylko odczyt, `foreground.lock`, pomiar); 2026-12-01 (sonda tam, gdzie agent; zmienia „tylko na UM760”); 2026-12-02 (pomiar tam, gdzie agent; zmienia „na UM760”).
- Criterion 5 (l.83) mixes the criterion with the process (Sofia, Ticket Lead). → keep the criterion: „5. **Każda regresja z żywego biegu kończy się naprawą i nowym testem.** Build naprawczy dodaje test bez pulpitu, który łapie tę regresję. Gdy to niemożliwe, mapa dostaje wpis „tylko żywy check”. Epika idzie do odbioru użytkownika dopiero po zielonym żywym biegu.” Move "Epic Lead daje ją Sofii… Ticket Lead buduje go…" to Solution part 4.
- What makes it different l.69: see M-5.

**L-2. Vague words.** "solidną część funkcji" (Problem), "między innymi" (exec, Solution 2), "szybkie testy" (Who it serves). Fix: „…pokrywają funkcje, które sprawdzały żywe checki”; „w tym”; „testy bez pulpitu”.

**L-3. "Do pracy" not in memlog.** `Problem`: "używa do pracy i do gier". Memlog l.26: "use often and play games on". Fix: „ALDER to też komputer, którego użytkownik często używa, także do gier.” (Same phrase in Who it serves: "może pracować i grać" → „może go używać i grać”.)

**L-4. Repetition.** "Teraz jest czas, aby zabezpieczyć to, co już jest." appears in the exec summary and in "Dlaczego teraz". Acceptable for a stand-alone summary; optionally shorten "Dlaczego teraz" to the user's words: „MVP zamknięte, aplikacja działa, pora zabezpieczyć to, co jest.”

**L-5. Front matter stale.** `updated: 2026-12-01`, but Solution part 3 cites a decision of 2026-12-02. Fix: `updated: 2026-12-02`.

**L-6. Sentences that start with "Ale".** Exec l.25 and Problem l.37. STE prefers a plain statement. Fix: drop "Ale": „Nikt nie wie, czy…”.

## Claims checked against the memlog (all others match)

| Claim | Source | Result |
|---|---|---|
| Switched off verification to close MVP faster; checks took the machine | l.10–11 | OK |
| App works better than expected | l.13 | OK |
| Many regressions early, without E2E; E2E started from that | l.22 | OK |
| User wants tested what can be tested; compensate loss of E2E | l.16 | OK |
| Probe read-only, no `/watch`, `foreground.lock` (2026-11-28) | initiative Notes | OK |
| Probe where the agent runs (2026-12-01) | l.30 | OK |
| Probe hours depend on screen measurement (2026-11-28) | initiative Notes | OK |
| Measurement where the agent runs (2026-12-02) | l.41 | OK |
| Live checks stay, developed, on demand; Epic Lead once per epic; idle check on agent's machine | l.17, l.20, l.23, l.27 | OK |
| `-SelfTest` gate on every ticket and in CI; CI in scope | l.35–36 | OK |
| Wife as beneficiary, "nie trafia na zepsuty driver"; MVP brief bar | l.25; MVP brief l.21 | OK |
| "Regresja pojawi się na pewno"; stop signal | l.32–33 | OK |
| "Użytkownik uważa, że problemem był rytm co ticket" | l.22 ("maybe") | Overstated, H-1 |
| "Wtedy użytkownik wraca do decyzji…" | none | Not in memlog, H-2 |
| Fix build via Ticket Lead | l.34 (to confirm) | Unconfirmed, M-4 |
| "do pracy" | l.26 | Minor drift, L-3 |
