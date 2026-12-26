# Sonda kafelków na UM760: fakty z raportu

Użytkownik uruchomił `tools/probe-tiles.ps1` na UM760 i podał wynik 2026-12-26. Surowy raport leży poza repo (`%TEMP%\mediastation-briefs\tiles-probe-report.json`, `schemaVersion` 1). Ten plik zapisuje fakty, na których stoją bilety 2.7 i 2.8.

## Maszyna i wersje

- Maszyna: UM760, płyta `F7BSI`.
- Windows: 10.0.26300. Proces bez praw administratora.
- Edge: 159.0.4402.78. Port CDP odpowiedział po 292 ms.
- Monitor w pikselach: 3840×2160.

## Wyniki kroków

| Krok | Wynik |
| --- | --- |
| `edge` | PASS |
| `history` | PASS |
| `new-tab` | PASS |
| `new-window` | PASS |
| `bounds` | PASS |
| `close-window` | PASS |
| `store-app` | PASS |
| `cleanup` | PASS |

## Strona WWW (ticket 2.8)

- Po starcie okno Edge (`Chrome_WidgetWin_1`) zajmuje cały monitor.
- Historia strony po dwóch przejściach ma 3 wpisy: pusta strona, strona startowa, druga strona. Cofnięcie przechodzi z indeksu 2 na 1.
- Nowa karta zostaje w tym samym oknie, na pełnym ekranie.
- Nowe okno otwiera się jako `normal` i nie zajmuje monitora (prostokąt 2436×2001).
- `Browser.setWindowBounds` przełącza nowe okno na `fullscreen`. Okno zajmuje wtedy 3840×2160.
- Gdy nowe okno jest otwarte, okno główne ma wysokość 2159 (o 1 px mniej). Po zamknięciu nowego okna okno główne wraca do 2160 i dostaje pierwszy plan.
- Nowe cele stoją na liście celów przed starszymi (ważne dla DW-601).
- `windowId` w raporcie ma wartość `null`, bo sonda gubi liczby dłuższe niż 9 cyfr (ustalenie Sofii z 2026-12-26).

## Program ze Sklepu (ticket 2.7)

- Próbny program: Kalkulator (`Microsoft.WindowsCalculator_8wekyb3d8bbwe!App`). Aktywacja zwróciła `0x00000000`.
- Okno pojawiło się po 262 ms. Ma klasę `ApplicationFrameWindow` i należy do `ApplicationFrameHost`.
- PID okna nie jest PID aktywowanego procesu. PID okna `CoreWindow` jest nim.
- `AppUserModel.ID` okna zgadza się z żądanym.
- Okno nie zajmuje całego monitora (2436×1915).
- Po zatrzymaniu programu okno znika.

## Czego sonda nie mierzy

- Minimalizacji i przywrócenia okna programu ze Sklepu.
