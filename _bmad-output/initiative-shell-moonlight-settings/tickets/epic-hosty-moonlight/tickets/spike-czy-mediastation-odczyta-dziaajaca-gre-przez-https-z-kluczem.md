---
id: 1
type: spike
title: "Czy MediaStation odczyta działającą grę przez HTTPS z kluczem tylko w pamięci?"
parent: epic-hosty-moonlight
covers: [E03-REQ-12]
invariants: [INV-8]
after: []
hitl: false
risk: high
refined: true
context:
  - _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md
tracker_id: "MED-205"
remote: "nimbalyst://MED-205"
tracker_status: in-progress
---

# Czy MediaStation odczyta działającą grę przez HTTPS z kluczem tylko w pamięci?

## Description

Pytanie: czy .NET na Windows (SChannel) zrobi `GET /serverinfo` przez HTTPS z certyfikatem i kluczem klienta, które są tylko w pamięci? Od odpowiedzi zależy bilet 3.3, a przez niego chip „W grze” na Vibepollo i ocena końca gry (AD-30).

## Approach

1. Wygeneruj sztuczną parę klienta i certyfikat serwera w formacie PEM.
2. Postaw w teście serwer HTTPS na loopbacku, który wymaga certyfikatu klienta.
3. Porównaj warianty: klucz efemeryczny, `PersistKeySet` wyłączony, chwilowy kontener w magazynie użytkownika.
4. Sprawdź magazyn kluczy przed, po i po zabiciu procesu w trakcie połączenia.
5. Zapisz wybrany wariant albo „nie da się” w Notes tego biletu. Czas: jedna sesja.

## Acceptance Criteria

1. **Porównanie:** tabela wariantów: działa, co zostaje po sobie, co zostaje po awarii.
   Verify: tabela w Notes tego biletu.
2. **Prototyp:** gdy któryś wariant działa, łączy się z serwerem testowym i odrzuca zły certyfikat serwera; gdy żaden, Notes mają dowód z każdej próby.
   Verify: test w repo, w projekcie testów App, bez `Desktop`, albo zapis prób w Notes.
3. **Decyzja:** Notes mówią, jak bilet 3.3 łączy się i sprząta, albo że droga HTTPS odpada.
   Verify: Notes tego biletu z datą i `(auto)`.
4. **Próba u użytkownika:** instrukcja dla użytkownika, jeśli coś da się sprawdzić tylko na prawdziwym Vibepollo.
   Verify: instrukcja w folderze epiki albo zdanie w Notes, że nie jest potrzebna.

## References

- parent — _bmad-output/initiative-shell-moonlight-settings/tickets/epic-hosty-moonlight/epic-hosty-moonlight.md, sekcja Requirements
- architecture — _bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md (AD-29 „Odczyt przez HTTPS”, AD-30, AD-18 L1)

## Notes

- Spike pracuje tylko na danych testowych. Nie czyta magazynu Moonlight i nie łączy się z komputerem w sieci. Klucz klienta, adresy i nazwy komputerów nie trafiają do logu ani do fixture'ów w repo (`E03-REQ-05`).
- Właścicielem zatwierdzenia jest sesja Epic Lead (auto). Cofnięcie czytania klucza należy do autora.
