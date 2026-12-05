---
id: 30
type: story
title: "Bramka krótsza: RunGatesSelfTestTests w częściach równoległych"
parent: epic-mapa-pokrycia
after: [29]
hitl: false
risk: medium
tracker_id: "MED-93"
remote: "nimbalyst://MED-93"
tracker_status: backlog
---

# Bramka krótsza: RunGatesSelfTestTests w częściach równoległych

## Description

Retro R2 (G1). Reguła czasu bramki (`fp-lead-core`, `references/ticket-builds.md`, „The gate's time”) jest przekroczona: suma kroków urosła z 17,6 do 19,8 min (+2,2 min). Prawie cały wzrost to jeden test xUnit, `RunGatesSelfTestTests.The_self_test_of_the_gate_exits_0_and_prints_SELFTEST_PASS`, który biegnie szeregowo i wyznacza czas kroku `dotnet-test` (167 s w 3.1, 301 s w 3.28). Ticket dzieli ten test na kilka przypadków xUnit (na przykład `[Theory]` po grupach przypadków, wybieranych przełącznikiem self-testu), które xUnit uruchamia równolegle. Liczba (48) i nazwy przypadków self-testu bramki zostają bez zmian; zmienia się tylko sposób ich uruchamiania w xUnit. Każda część sprawdza wyjście swojej grupy, a suma części obejmuje wszystkie przypadki dokładnie raz.
Decision (2026-12-05 (auto), Sofia, retro R2): ticket idzie po 3.29, bo oba zmieniają `tools/run-gates.ps1` albo jego testy (`RunGatesSelfTestTests`, `RunGatesScriptTests`) i tworzą łańcuch `after`. Po scaleniu Epic Lead mierzy bramkę na `master` w głównym checkoucie i zapisuje wynik w Notes epiki (retro E1).

## Requirements

Verify: (1) Suma przypadków self-testu bramki, które biegną w częściach, jest taka sama jak dziś (48), każdy przypadek biegnie raz; test pada, gdy grupa nie obejmuje któregoś przypadku albo go powtarza. (2) Krok `dotnet-test` w pełnej bramce na ALDER trwa najwyżej 200 s; gdy nie, plan podaje powód i czas zmierzony. (3) Suma kroków pełnej bramki jest najwyżej baza plus 2 min (baza 17 min, czyli najwyżej 19 min); czasy kroków z jednego biegu są w planie. (4) `dotnet test --filter "Category!=Desktop"` zielone, uruchomione raz; `tools/run-gates.ps1 -SelfTest` w 5.1 i w pwsh zielone; pełna bramka `GATE PASS`. Żywe pozycje: `not-applicable`, powód `live checks off`.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
