---
id: 5
type: story
title: "Wydanie ma MediaStation-Setup.exe po pełnej próbie na runnerze GitHub"
parent: epic-instalator
covers: [E06-REQ-14, E06-REQ-15]
okrs: [OKR-3]
invariants: [INV-5, INV-8]
after: [4, '5.4']
refined: true
hitl: false
risk: medium
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-235"
remote: "nimbalyst://MED-235"
tracker_status: backlog
---

# Wydanie ma MediaStation-Setup.exe po pełnej próbie na runnerze GitHub

## Description

`release.yml` buduje instalator z biletu 6.4, przechodzi nim pełną próbę na runnerze i publikuje `MediaStation-Setup.exe` obok zip. Ręczny workflow `installer-trial` uruchamia tę samą próbę bez wydania i zostawia instalator jako artefakt.

## Requirements

- **E06-REQ-14 — Inno w workflow:** workflow shall pobrać dokładnie plik Inno z `tools/installer/inno.json` i sprawdzić jego SHA-256.
- **E06-REQ-14 — Publikacja:** WHEN tag publikuje wydanie, `publish-release.ps1` shall dodać `MediaStation-Setup.exe` do zamkniętej listy plików w każdym repo wydania.
- **E06-REQ-14 — Updater:** Updater shall dalej brać tylko zip.
- **E06-REQ-15 (OKR-3) — Próba:** WHEN próba biegnie na runnerze, skrypt shall przejść instalację, naprawę, błąd w środku, brak WebView2 z zawodzącym bootstrapperem i odinstalowanie z danymi i bez.
- **E06-REQ-15 — Bramka publikacji:** IF próba się nie uda, THEN workflow shall nie opublikować wydania.
- **E06-REQ-15 — Odmowa:** IF `GITHUB_ACTIONS` nie jest ustawione, THEN skrypt próby shall odmówić przed pierwszą zmianą.
- **E06-REQ-15 — Ręczny bieg:** WHEN użytkownik uruchomi `installer-trial`, workflow shall zbudować instalator, przejść próbę i zapisać instalator jako artefakt na najwyżej 7 dni, bez publikacji i bez sekretów.
- **E06-REQ-15 — Wersja próbna:** instalator z `installer-trial` shall mieć wersję wyższą niż każde dotychczasowe wydanie i niższą niż następne.

## Invariants & Boundaries

- Binding invariants: `INV-5` (domownicy), `INV-8` (reszta kontraktu MVP)
- Must not change: warunek tagu na `master` albo `release/*`, bramka przed paczką, publikacja do repo z wydaniami (AD-33).
- Poza biletem: push, tag, sekrety, ustawienia GitHuba i płatne CI. Robi je tylko użytkownik.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| E06-REQ-14 | wydanie z jednym i dwoma repo | Setup na liście plików | `PublishReleaseScriptTests` z zaślepką `gh` |
| E06-REQ-14 | wydanie z plikiem Setup | Updater wybiera zip | test Updatera |
| E06-REQ-15 | oba workflowy | kroki z listy dozwolonych, próba przed publikacją | `ReleaseWorkflowTests` i test nowego workflowu |
| E06-REQ-15 | skrypt próby bez `GITHUB_ACTIONS` | odmowa, zero zmian | test L1 |
| E06-REQ-15 | wersja próbna przy zerze wydań i po kilku wydaniach | według `VersionOrder` wyższa niż ostatnie, niższa niż następne | test L1 |
| E06-REQ-15 | bieg na runnerze | zielona próba | krok użytkownika 1 z Notes epiki; w buildzie biletu `not-applicable`, bo wymaga pushu |

Verify: testy workflowów i publikacji są zielone, a skrypt próby na ALDER odmawia.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-instalator/epic-instalator.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-32 „Dowód”, AD-33, AD-20)

## Notes

- Próba na runnerze potwierdza też odpowiedzi spike'a 6.1. Gdy bieg użytkownika jest czerwony, poprawka to nowy bilet przed zamknięciem epiki.
- `release.yml` i `publish-release.ps1` zmieniają też bilety 5.1 i 5.2. Buduj po scaleniu 5.2 albo scal `master` przed handoffem.
- AD-33, „Dwa joby”: próba w `release.yml` stoi w jobie `build`. Bilet epiki epic-osobne-repo-wydan o dwóch jobach najlepiej budować przed tym biletem.
- `workflow_dispatch` działa dopiero, gdy plik workflowu jest na domyślnej gałęzi na GitHubie.
