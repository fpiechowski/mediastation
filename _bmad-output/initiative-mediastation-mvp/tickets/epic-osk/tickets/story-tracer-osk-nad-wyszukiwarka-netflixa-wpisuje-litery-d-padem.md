---
id: 4
type: story
title: "Tracer: OSK nad wyszukiwarką Netflixa wpisuje litery D-padem"
parent: epic-osk
covers: [R1, R2, R4, R6, R7, R10]
after: [1, 3, 5.6, 7.6]
hitl: false
risk: high
---

# Tracer: OSK nad wyszukiwarką Netflixa wpisuje litery D-padem

## Description

Tracer przez każdą warstwę: okno OSK drogą i techniką z wpisu 1 (albo fallback w PageRuntime, jeśli wpis 1 tak zapisał w AD-9) zastępuje adapter tylko-log z wpisu 3; WindowManager pokazuje je i chowa (AD-15), a App zgłasza uchwyt okna Orchestratorowi jako `oskHwnd` dla `SetManagedWindows` (wpis 3). Gdy wpis 1 zapisze w AD-9 fallback w PageRuntime, wpisy 4–7 idą do re-slice przed startem wpisu 4, bo `foreground` dalej potrzebuje okna nakładki (AD-9). Panel ma klawisze liter QWERTY i „Gotowe” z `focus-pill`, a resztę inwentarza dokłada wpis 5. Strzałki przesuwają fokus, OK wstawia literę przez `TextSink` `web` (CDP `Input.insertText` w BrowserHost) bez kolejki Orchestratora. Nowy Command `SendPageOsk` dostarcza stronie `osk{active}` przy pokazaniu i schowaniu (DW-112, część pierwsza), więc pole ma `input-active`, a ring PageRuntime znika. „Gotowe” i Back zamykają OSK, a fokus przechodzi na wyniki (`onOskClosed`, 7.20). Nowa kontrola `tools/check-osk-netflix.ps1` importuje `tools/MediaStation.Checks.psm1`.

## Requirements

Verify: `dotnet test` pokrywa `TextSink` `web` na fałszywym CDP (`Input.insertText` z znakiem, bez logu treści) i `SendPageOsk`; testy panelu pokrywają ruch fokusu. Na bieżącej maszynie `tools/check-osk-netflix.ps1`: OK na polu wyszukiwania otwiera OSK, foreground i fokus DOM zostają w polu, pole ma `input-active`, kilka liter zmienia `/search?q=`, „Gotowe” zamyka OSK z ringiem na wynikach, a tekst-znacznik nie występuje w logach ani w snapshocie; zrzut ekranu z OSK w dowodach. Bez sesji Netflixa, przy `limit` albo blokadzie foreground: nie dotyczy z powodem, a dowodem są testy i przebieg na lokalnej stronie z polem.

## References

- parent — _bmad-output/initiative-mediastation-mvp/tickets/epic-osk/epic-osk.md
- architecture-mediastation/architecture-mediastation.md, AD-1, AD-7 (`osk`), AD-9, AD-15
- ux-mediastation/EXPERIENCE.md, J3, Interaction Primitives → OSK
- ux-mediastation/DESIGN.md, `osk-panel`, `osk-key`, `focus-pill`, `input-active`
- ux-mediastation/mockups/key-netflix-search-osk.html
