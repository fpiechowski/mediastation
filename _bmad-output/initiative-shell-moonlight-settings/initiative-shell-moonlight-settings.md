---
type: initiative
title: "Hosty Moonlight i ustawienia w aplikacji"
parent: none
after: [initiative-headless-tests]
---

## Notes

- Pomysł użytkownika (TODO.md, 2026-11-27): „Showing Moonlight hosts and applications on these hosts in MediaStation” oraz „Settings and configuration inside application instead of manual editing of config files”.
- Pomysł użytkownika (2026-11-29): „Lepszy instalator, graficzny.”
- Pomysł użytkownika (2026-12-01): przełączanie kanału dystrybucji z release na prerelease w aplikacji. Dziś updater odrzuca każdy prerelease (AD-17, `src/MediaStation.Core/Update/UpdateOffer.cs`), więc to zmienia AD-17. Decision (2026-12-03, decyzja użytkownika): kanał jako klucz `update.channel` w `settings.json` idzie wcześniej, jako bilet `backlog/31`. Tu zostaje przełącznik kanału w UI ustawień.
- Decision (2026-12-03, decyzja użytkownika): przed tą inicjatywą kafelek „PC” otwiera aplikację Moonlight zamiast streamu na stałym hoście (bilet `backlog/30`). Lista hostów i aplikacji w MediaStation buduje na tym.
- Decision (2026-11-29, decyzja użytkownika): graficzny instalator należy do tej inicjatywy. Kreator pierwszego uruchomienia używa tych samych ekranów co ustawienia w aplikacji.
- Decision (2026-11-29, decyzja użytkownika): instalatorem instalują też inne osoby, nie tylko autor.
- Do rozstrzygnięcia w setupie: ta inicjatywa zmienia spec MVP (`spec-mediastation`, od 2026-12-21 złożony w `initiative-mediastation-mvp/initiative-mediastation-mvp.md`). Dotyczy to linii „Non-goal” w jego Boundaries („Kafelki Moonlight per host i per gra”, „Wydanie open source (licencja, społeczność, wsparcie)”) i linii Constraints „Konfiguracja to ręcznie edytowany JSON, bez UI ustawień”. Instalacja przez inne osoby otwiera też podpis kodu, licencję, wsparcie i dokumentację dla użytkownika oraz zmianę AD-17 (katalog instalacji, data root, aktualizacje z rollbackiem).
- Decision (2026-12-23, decyzja użytkownika): setup zaczyna się teraz, przed akceptacją initiative-headless-tests. Ścieżka setupu: brief z Mary (coached). Idea: tytuł inicjatywy i pomysły zapisane wyżej. Użytkownik wybrał tę opcję pytaniem Program Leada („Teraz, brief z Mary”).
