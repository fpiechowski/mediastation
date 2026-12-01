---
type: initiative
title: "Testy bez pulpitu i nocne smoke testy adapterów"
parent: none
after: [initiative-mediastation-mvp]
---

## Notes

- Research: `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md` (commit 5139c79, 2026-11-28). Kandydaci na epiki (5.2) i ADR-y A–C (5.3) są do decyzji przy planowaniu tej inicjatywy.
- Decision (2026-11-28, decyzja użytkownika): nocna, nienadzorowana sonda dryfu UI na prawdziwych kontach jest dozwolona. Tylko odczyt stron przeglądania, bez `/watch`, tylko na UM760 i z `foreground.lock`.
- Decision (2026-11-28, decyzja użytkownika): jeden pomiar na UM760 jest dozwolony: czy samo przeglądanie Netflixa, bez odtwarzania, zajmuje jeden z 2 ekranów planu. Pomiar robi jedna sesja, gdy UM760 jest wolny; użytkownik nic nie robi. Wynik decyduje o oknie czasowym sondy.
- Idea (2026-12-01, decyzja użytkownika): ideą inicjatywy jest jej tytuł „Testy bez pulpitu i nocne smoke testy adapterów”, razem z badaniem `_bmad-output/research-headless-tests-nightly-smoke/research-headless-tests-nightly-smoke.md` i dwiema decyzjami z 2026-11-28 zapisanymi wyżej. Użytkownik przyjął je bez zmian. Jego słowa: „Dawaj lecimy z briefem”.
- Ścieżka setupu (2026-12-01, decyzja użytkownika): brief z Mary (`bmad-agent-analyst`), czyli ścieżka domyślna. Setup jest `coached`: użytkownik pracuje z Mary w jednej sesji. „Done when” ustala Sofia po pocięciu na epiki. Sofia pyta wtedy użytkownika (setup coached).