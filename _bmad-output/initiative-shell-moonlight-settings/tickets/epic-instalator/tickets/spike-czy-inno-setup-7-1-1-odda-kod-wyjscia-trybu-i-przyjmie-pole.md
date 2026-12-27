---
id: 1
type: spike
title: "Czy Inno Setup 7.1.1 odda kod wyjścia trybu i przyjmie pole wyboru przy odinstalowaniu?"
parent: epic-instalator
covers: [E06-REQ-12]
invariants: [INV-8]
after: []
refined: true
hitl: false
risk: high
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
  - _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md
tracker_id: "MED-231"
remote: "nimbalyst://MED-231"
tracker_status: in-progress
---

# Czy Inno Setup 7.1.1 odda kod wyjścia trybu i przyjmie pole wyboru przy odinstalowaniu?

## Description

Pytanie: czy instalator Inno Setup 7.1.1 może czytać kod wyjścia z `Exec` i pokazać w odinstalowaniu własne pole wyboru? To założenia z AD-32. Na odpowiedź czeka bilet 6.4.

## Approach

1. Pobierz dokładnie Inno Setup 7.1.1 i zapisz adres oraz SHA-256 w `tools/installer/inno.json`.
2. Rozpakuj kompilator do folderu spoza gita, bez praw administratora i bez wpisu w systemie.
3. Zbuduj próbny instalator z zaślepką, z osobnym AppId i folderem w `%TEMP%`.
4. Zaślepka kończy się zadanym kodem (0, 20, 21, 22, 23). Skrypt Inno zapisuje ten kod do pliku.
5. Uruchom instalację i odinstalowanie w trybie cichym. Nie otwieraj okna na pulpicie ALDER.
6. Sprawdź, czy okno odinstalowania z polem wyboru da się zbudować i odczytać bez jego pokazywania.
7. Zapisz wynik w Notes. Czas: jedna sesja.

## Acceptance Criteria

1. **Kod wyjścia:** instalacja i odinstalowanie odczytują każdy z kodów 0, 20, 21, 22 i 23.
   Verify: skrypt w `tools/installer/` i jego wynik w planie.
2. **Pole wyboru:** Notes mówią, czy bilet 6.4 buduje pole w oknie Inno, czy w `--unregister --ask` (AD-32), z dowodem.
   Verify: Notes tego biletu z datą i `(auto)`; to, czego nie dowiedzie tryb cichy, ma nazwany sposób sprawdzenia w próbie z biletu 6.5.
3. **Przypięta wersja:** skrypt odmawia, gdy SHA-256 pobranego pliku nie zgadza się z `inno.json`.
   Verify: test z zepsutym plikiem.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-instalator/epic-instalator.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-32)
- experience — _bmad-output/initiative-shell-moonlight-settings/ux-shell-moonlight-settings/EXPERIENCE.md#odinstalowanie

## Notes

- Decision (2026-12-27 (auto), Sofia): spike nie instaluje MediaStation i nie czeka na push. Runner potwierdza odpowiedź w próbie z biletu 6.5.
- Assumption: kompilator Inno 7.1.1 da się rozpakować w trybie przenośnym (`/PORTABLE=1`). Gdy się nie da, spike zapisuje to i wybiera inny sposób bez praw administratora.
- Kontrola ponad kryteria (ryzyko `high`): po próbie w `HKCU` i w `%TEMP%` nie zostaje nic po próbnym instalatorze.
