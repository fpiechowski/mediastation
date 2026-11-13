---
id: 5
type: story
title: "Pełny panel OSK: „Usuń”, „Spacja”, „123” i polskie warianty z long OK"
parent: epic-osk
covers: [R2, R3, R6]
after: [4]
hitl: false
risk: medium
---

# Pełny panel OSK: „Usuń”, „Spacja”, „123” i polskie warianty z long OK

## Description

Dokłada resztę inwentarza z EXPERIENCE i DESIGN do modelu panelu i okna z wpisu 4: „Usuń” (w `web` CDP `Input.dispatchKeyEvent` Backspace; AD-1 dopuszcza dziś tylko `Space`, `ArrowLeft` i `ArrowRight` z `BrowserHost.TrustedKeys.cs`, a rozszerzenie listy to poprawka AD-1, więc przed startem tego wpisu Winston dopisuje Backspace do zamkniętej listy, wysyłany tylko przez host z OSK, nigdy na żądanie strony; bez tej poprawki budowa kończy się `blocked`), „Spacja” (`Input.insertText` ze spacją), „123” z cyframi i `@ . _ -` i powrotem do liter, znacznik wariantów `text-3` na a c e l n o s z. Rząd wariantów i warstwa „123” są częścią panelu i stanem jego modelu, bez `Popup` i innych okien potomnych (AD-9), a ich wymiary i kolory biorą się ze słownika tokenów z wpisu 4. Long OK (`SendOskAction` z `phase: long`) na klawiszu z wariantami otwiera `osk-variants-row` (ą ć ę ł ń ó ś ź ż według litery) bez wstawiania litery bazowej, z fokusem na pierwszym wariancie; OK wstawia wariant i zamyka rząd. Back w rzędzie panel obsługuje sam, bez Eventu: zamyka rząd bez wstawiania i stawia fokus na klawiszu bazowym; Back bez rzędu daje `OskCloseRequested{ back }` jak we wpisie 4. Long OK na klawiszu bez wariantów nic nie wstawia.

## Requirements

Verify: Testy modelu panelu pokrywają inwentarz, przełączenie „123”, rząd wariantów dla każdej z liter, Back w rzędzie (bez Eventu) i bez rzędu (`OskCloseRequested`) oraz long OK bez wariantów; `dotnet test` pokrywa Backspace przez `Input.dispatchKeyEvent` i spację przez `Input.insertText`, a test okna z wpisu 4 dalej nie znajduje okien potomnych. Na bieżącej maszynie rozszerzony `tools/check-osk-netflix.ps1` wpisuje słowo z polskim znakiem przez long OK i „Usuń”, a `/search?q=` ma oczekiwaną wartość; zero wpisów `oskWindowActivated`, a tekst-znacznik dalej nie występuje w logach. Nie dotyczy tylko z przyczyn spoza kodu wymienionych we wpisie 4, z tym samym dowodem zastępczym.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- ux-mediastation/EXPERIENCE.md, Interaction Primitives → OSK (punkty 2–5), tabela Back
- ux-mediastation/DESIGN.md, `osk-key`, `osk-variants-row`, Colors `text-3`
- architecture-mediastation/architecture-mediastation.md, AD-1 (lista `Input.dispatchKeyEvent`, poprawka przed startem), AD-8 (long), AD-9

## Notes

- Decyzja (2026-11-13 (auto), Sofia, replan po 8.1, 8.3 i 8.12, ran on UM760): rząd wariantów i „123” jako stan panelu bez okien potomnych, Back w rzędzie bez Eventu, a bez rzędu `OskCloseRequested` (AD-9); „nie dotyczy” zawężone jak we wpisie 4.
- Decyzja (2026-11-13 (auto), Sofia, replan po 8.1, 8.3 i 8.12, ran on UM760): „Usuń” przez `Input.dispatchKeyEvent` Backspace wymaga poprawki AD-1 (zamknięta lista klawiszy) przez Winstona przed startem; zgłoszone Orchestratorowi (sprawdzenie zestawu 2026-11-13).
