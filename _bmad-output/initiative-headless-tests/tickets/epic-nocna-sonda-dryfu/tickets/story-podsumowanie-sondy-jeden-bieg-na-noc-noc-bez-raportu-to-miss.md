---
id: 6
type: story
title: "Podsumowanie sondy: jeden bieg na noc, noc bez raportu to missed, powiadomienie lokalne"
parent: epic-nocna-sonda-dryfu
covers: [R6, R4]
after: []
hitl: false
risk: medium
tracker_id: "MED-141"
remote: "nimbalyst://MED-141"
tracker_status: in-progress
---

# Podsumowanie sondy: jeden bieg na noc, noc bez raportu to missed, powiadomienie lokalne

## Description

AD-23 („Wyzwalacz”: odmowa drugiego biegu; „Wynik”: `missed`; „Czytelnik raportu”: powiadomienie lokalne); C1; Done when 2 i 3. Narzędzie Node (seed: `tools/drift-probe-summary.mjs`; Node, bo test biegnie w `node --test` bramki i bez problemów dat PowerShell 5.1) czytające `report.json` z `%LOCALAPPDATA%\MediaStation\live-runs\<runId>\` (AD-22: pola `trigger`, `startedAt`, `verdict`, `items[]`) tylko dla `trigger: probe`. Trzy funkcje czyste na faktach i cienki odczyt plików: (a) `alreadyRanTonight(reports, now, window)`: czy raport sondy tej nocy już jest (noc = od początku okna godzin do końca okna, także przez północ); wynik używa wpis 7 do odmowy drugiego biegu; (b) `summarize(reports, now, nights)`: lista nocy z wynikiem `pass`, `drift`, `could-not-run`, `error` albo `missed` (noc w oknie bez raportu, także gdy nic nie biegło); `missed` nie jest `pass` i nie jest `could-not-run`; zapisuje `summary.json` (UTC, pola: `nights[]` z `date`, `outcome`, `runId`) w `%LOCALAPPDATA%\MediaStation\drift-probe\`; (c) powiadomienie lokalne: kanał ustala ten wpis (decyzja (auto)): plik `last-alert.txt` obok `summary.json` (jedno zdanie, `drift` albo `error` i `runId`) oraz, gdy sesja ma pulpit, toast Windows przez `Windows.UI.Notifications` z PowerShell bez nowej biblioteki; nic nie idzie do usługi zewnętrznej (AD-23, brak decyzji użytkownika). Toast jest szwem (`-Sink` w teście); żaden test nie pokazuje prawdziwego toastu. Okno godzin to parametr (seed: `tools/drift-probe.config.json`, klucze `windowStart`, `windowEnd`, `nights`; wartości przed pomiarem puste: bez okna narzędzie odmawia z powodem `no-window`, a nie zgaduje). Wynik pomiaru ekranów (wpis 9) wypełnia okno; to krok użytkownika po decyzji (Open w handoffie). Narzędzie nie commituje i nie zmienia raportów. Czytelnik raportu (Program Lead i Backlog Lead zlecają Sofii ticket przy `drift` i `error`) to zmiana skilli `fp-*`: `process:` w handoffie, nie ten wpis.
Pliki: nowe `tools/drift-probe-summary.mjs` (+ `.d.mts`), `tools/drift-probe-summary.test.mjs`, nowe `tools/drift-probe.config.json` (okno puste).
Recheck przy epic 5: brak. Format raportu: AD-22 (epika 6, wpis 6.8) ma tę samą definicję; test czyta fałszywe raporty, nie plik skryptu.

## Requirements

Verify: (1) Przypadki na fałszywych raportach i zegarze: raport sondy z tej nocy daje `alreadyRanTonight = true` (także dla raportu sprzed północy przy oknie przez północ); raport z poprzedniej nocy nie; raport o `trigger` innym niż `probe` nie liczy się. (2) Trzy noce, w tym jedna bez raportu: wynik ma `missed` dla tej nocy, a `pass` dla pozostałych; przypadek ujemny: noc bez raportu nie jest `pass` i nie jest `could-not-run`. (3) `drift` i `error` zapisują `last-alert.txt` i wołają `-Sink`; `pass` nie wołają. (4) Bez okna godzin narzędzie odmawia z `no-window`. (5) `grep` w teście: w narzędziu nie ma żadnego wywołania sieci. (6) Wspólny `verify` epiki.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-nocna-sonda-dryfu/epic-nocna-sonda-dryfu.md
