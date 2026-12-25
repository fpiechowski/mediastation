---
idea: "Rozszerzenie Nimbalyst: żywe biuro w natywnym stylu aplikacji, które pokazuje pracę Leadów i ich sesji"
goal: "Ustalić, jakie problemy rozwiązuje, jakie daje widoki i jak wyglądają"
status: hardened
---

## Locked

- Problem: użytkownik pyta Program Leada o status, a odpowiedź ginie w czacie pod handoffami. Widok ma stale odpowiadać na dwa równie ważne pytania: co stoi, dlaczego i czy czeka na mnie; co się teraz dzieje, ile zrobione, ile zostało.
- To rozszerzenie Nimbalyst: jeden żywy widok na większość ekranu, osobna zakładka obok Files, Agent i Trackers.
- Forma: biurowiec w przekroju jako widok HTML w natywnym stylu Nimbalyst, jasny i ciemny (`szkic-d-biurowiec-nimbalyst.mockup.html`). Układ pochodzi ze szkicu D (`szkic-d-biurowiec.png`). Biuro to program, wiersz to inicjatywa albo backlog, pokój to epika, stanowisko to ticket.
- Wiersze od góry:
  1. stały wiersz: moje biuro, biuro programu, biuro procesu;
  2. aktywne inicjatywy, po jednym wierszu: biuro inicjatywy, potem pokoje epik, aktywne od lewej, ukończone dalej w prawo, także poza ekranem;
  3. backlog: biuro backlogu i hala z boksami ticketów;
  4. zamknięte inicjatywy; ta, która czeka na odbiór, stoi wśród nich pierwsza (auto).
- Pełne stanowisko ma tylko ticket w toku, z lampkami etapów: plan, dev, przegląd, bramka, master. Kolejka to małe boksy, gotowe tickety to paczki. Powód: epika potrafi mieć 24 tickety.
- Postacie mają imię i rolę (Sofia PO, Winston Architekt). Amelia siedzi przy tickecie w planie i dev, przegląd robi Recenzent.
- Persona zostaje w pokoju, w którym miała zadania, także gdy nic nie robi. Po wybraniu pokazuje listę swoich zadań w tym pokoju.
- Linki między sesjami (rury) widać tylko na żądanie: po najechaniu na postać albo po włączeniu.
- „Moje biuro” pokazuje sprawy do użytkownika, a przy Leadzie nazwę jego zakresu. Źródłem jest książka spraw: jeden plik, do którego Program Lead wpisuje sprawę (od kogo, co zrobić, od kiedy, link) i wykreśla załatwioną. To mała zmiana w skillach `fp`. Pytania sesji, spóźnione wybudzenia i commity do `git push` widok wykrywa sam. Powód: puste biuro musi znaczyć „nic nie czeka”, a nie „nie wiem”.
- Pierwsza wersja tylko pokazuje, a klik przenosi do sesji.
- Grafika: elementy HTML i CSS ze zmiennymi motywu `--nim-*`, ikony Material Symbols i avatary. Persona ma na avatarze inicjały, Lead ma ikonę roli. Nie ma plików graficznych. Decyzja użytkownika z 2026-12-25. Raport `forge-report.html` pokazuje starą, pixelartową grafikę.
- Powstaje jako inicjatywa w mediastation. Działa z każdym projektem z Leadami `fp` (nazwa i ścieżki w ustawieniach), sprawdzane na MediaStation.

## Rejected

- Diagram hierarchii jako główna forma: to samo drzewo sesji w innym kształcie. Wraca jako rury na żądanie.
- Tor pracy jako główna forma: wchodzi do stanowisk jako lampki.
- Mapa z góry jak w jRPG: nie daje porządku wierszy, który ułatwia nawigację.
- Pixelartowa grafika, wybrana najpierw ze szkicem D (odrzucona 2026-12-25): użytkownik woli natywny styl Nimbalyst, a elementy HTML nie wymagają gromadzenia assetów. Układ szkicu D zostaje.
- Wąski panel boczny jako jedyne miejsce widoku.
- Ekran „od ostatniej wizyty” jako serce pierwszej wersji: ważniejszy jest stan na żywo.
- Sterowanie Leadami z biura (obudzenie, wiadomość, odbiór epiki): Nimbalyst nie dokumentuje wysyłania wiadomości do dowolnej sesji z dużego panelu, a przypadkowy klik może ruszyć Leada w trakcie bramki. Lekkie działania to kandydat na drugi krok.
- Wbudowane Project Graph zamiast własnego widoku: nie zna ról Leadów, ich stanu ani etapów ticketu.
- Osobne repo: użytkownik woli gotowy proces i Leady tutaj.

## Weak points

- Dane pochodzą z lokalnej bazy Nimbalyst: `ai_sessions` (`created_by_session_id` daje pełną hierarchię, `parent_session_id` pomija Ticket Leadów), `ai_session_wakeups` (powód i godzina czekania), `queued_prompts`, `tracker_items`. Odczyt wymaga uprawnienia `nimbalyst-database-read`. Tabele nie są stabilnym kontraktem, a zdarzenie `open-ai-session`, które otwiera sesję, nie jest udokumentowane: aktualizacja Nimbalyst może zepsuć widok.
- Na co czeka Lead, mówi wolny tekst powodu wybudzenia. Widok go pokaże, ale nie narysuje z niego pewnej strzałki.
- Nagłówki plików stanu Leadów bywają nieaktualne, więc stan trzeba brać z bazy.
- Książka spraw działa tylko wtedy, gdy Program Lead wpisuje i wykreśla sprawy bez wyjątku.
- Dokumentacja SDK opisuje tylko podstawowe zmienne `--nim-*` i nie opisuje komponentu ikon `MaterialSymbol` z `@nimbalyst/runtime`. Wbudowane rozszerzenia używają obu, na przykład `crew`, które ma też wzór avatara z kropką stanu. Aktualizacja Nimbalyst może je zmienić.
- Tickety rozszerzenia dzielą z innymi inicjatywami bramkę (ok. 31 min), kolejkę i limity. Architektura ma rozstrzygnąć, czy zmiana tylko w rozszerzeniu potrzebuje pełnej bramki.
