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

Dokłada resztę inwentarza z EXPERIENCE i DESIGN: „Usuń” (w `web` CDP `Input.dispatchKeyEvent` Backspace), „Spacja”, „123” z cyframi i `@ . _ -` i powrotem do liter, znacznik wariantów `text-3` na a c e l n o s z. Long OK (`phase: long`) na takim klawiszu otwiera `osk-variants-row` (ą ć ę ł ń ó ś ź ż według litery) bez wstawiania litery bazowej, z fokusem na pierwszym wariancie; OK wstawia wariant i zamyka rząd, Back zamyka rząd bez wstawiania i stawia fokus na klawiszu bazowym, a drugie Back zamyka OSK. Long OK na klawiszu bez wariantów nic nie wstawia.

## Requirements

Verify: Testy panelu pokrywają inwentarz, przełączenie „123”, rząd wariantów dla każdej z liter, Back w rzędzie i bez niego oraz long OK bez wariantów; `dotnet test` pokrywa Backspace przez `Input.dispatchKeyEvent`. Na bieżącej maszynie rozszerzony `tools/check-osk-netflix.ps1` wpisuje słowo z polskim znakiem przez long OK i „Usuń”, a `/search?q=` ma oczekiwaną wartość; tekst-znacznik dalej nie występuje w logach. Bez sesji Netflixa nie dotyczy z powodem jak we wpisie 4.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- ux-mediastation/EXPERIENCE.md, Interaction Primitives → OSK (punkty 2–5), tabela Back
- ux-mediastation/DESIGN.md, `osk-key`, `osk-variants-row`, Colors `text-3`
- architecture-mediastation/architecture-mediastation.md, AD-1, AD-8 (long), AD-9
