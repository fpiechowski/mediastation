# Czekanie w testach hosta kończy się na strażniku zawieszenia 30 s albo na limicie czasu sztucznego, a nie na krótkim limicie zegara ściany

Status: przyjęta 2026-12-12 (auto), Winston, po epic-luki-mapy (retro, „Decision records”; decyzja ticketu 5.2); ran on ALDER. Wiąże AD-20 („Czekanie w testach bramki”) i AD-18 (L1) w `_bmad-output/initiative-mediastation-mvp/architecture-mediastation/architecture-mediastation.md`.

Bramka (`tools/run-gates.ps1`) uruchamia testy .NET, Vitest, Edge headless i self-testy, które obciążają każdy rdzeń. Testy hosta czekały na pracę innych wątków (fakt, wpis logu, timer) z limitem 5–10 s zegara ściany. Pod obciążeniem bramki taki limit dawał czerwony test tylko dlatego, że maszyna była wolna (DW-463, DW-466, DW-434). Ticket 5.2 (plan 5.2, Design Notes i Implementation Notes; commit `4dbdaca5`, poprawki po przeglądzie `1e485bba`, merge `9f137a22`) dał jeden pomocnik `TestWait` w `tests/MediaStation.Core.Tests/TestWait.cs`. `MediaStation.App.Tests` linkuje ten plik.

Decyzja: każde czekanie w testach hosta ma jeden z dwóch limitów.

- Czekanie na pracę innych wątków (`TestWait.UntilAsync`, `TestWait.Until`) kończy się na strażniku zawieszenia `TestWait.HangGuard`, 30 s zegara ściany. To ochrona przed zawieszeniem, a nie szybkość, którą kod musi mieć. Zielony bieg na strażnik nie czeka: pętla kończy się, gdy warunek jest spełniony.
- Pętla, która sama przesuwa sztuczny zegar (`FakeTimeProvider`) o `TestWait.FakeStep` (100 ms), kończy się na limicie czasu sztucznego (`AdvanceUntilAsync`, `AdvanceUntil`; wzór `MoonlightHostTests.Rig.AdvanceUntil`, DW-420). Gdy zegar musi stanąć przed terminem kodu, `AdvanceUntilLimit` zatrzymuje go przed limitem i potem czeka tylko na strażniku zawieszenia.
- Każda pętla kończy się asercją w skończonym czasie, gdy warunek nigdy nie jest spełniony. `TestWaitTests` sprawdza to dla każdej pętli.
- Okno ciszy (czas obserwacji, w którym nic nie może się stać, np. 5 s w `SupervisorKillTests`) nie jest czekaniem na warunek. Ta reguła go nie dotyczy.
- Nowy limit zegara ściany krótszy niż `HangGuard` w teście, który biegnie w bramce, idzie przez architekturę.

Odrzucone: dłuższy limit w każdym teście osobno (wiele stałych bez jednego miejsca zmiany; DW-463 pokazał ten sam kształt w wielu klasach) i ponowny bieg czerwonego testu w bramce (ukrywa regresję; AD-20, „Bramka na wyniku scalenia”). Kompromis: test ujemny, czyli test, którego warunek nigdy nie jest spełniony, jest czerwony dopiero po 30 s. Zawieszony test wydłuża bramkę o 30 s na każde czekanie.

Zastrzeżenie (retro epic-luki-mapy D4, DW-485): `AdvanceUntil` i `AdvanceUntilAsync` przesuwają zegar o `FakeStep` co 2–5 ms także wtedy, gdy host jeszcze nie zarejestrował następnego terminu. Przy limicie 60 s czasu sztucznego to ok. 600 kroków, czyli kilka sekund zegara ściany, więc pod dużym obciążeniem host może nie zdążyć. Dokumentacja pomocnika („the speed of the machine cannot fail it”) obiecuje więc więcej, niż pomocnik daje. Bariera terminu hosta (`HasTimerDueAt`) jest dziś tylko w `BrowserHostTests.Cdp.cs` i `BrowserHostTests.Restart.cs`. Testy z limitem 5–10 s poza zakresem ticketu 5.2 są w DW-479.

Dowód: `TestWait.cs` i `TestWaitTests.cs` na `master` `0384cdfd`; pięć biegów klas ticketu pod 40 procesami pętli CPU, każdy z 1191 testami i bez czerwonego testu (plan 5.2, Implementation Notes); użycie w ticketach 5.1, 5.4 i 5.6 (`LoopbackCdpServerTests`, `BrowserHostTests.*`, `SupervisorKillTests`); każda bramka końcowa epic-luki-mapy z `GATE PASS` (`-Ref 5.8b`, 1208 s; `-Ref 5.10`, 1200 s). Wyjątek: DW-489 zapisuje jeden czerwony test `TestWaitTests.AdvanceUntilAsync_fails_after_its_fake_time_limit...` w bramce 2 ticketu 5.10, zielony przy powtórzeniu.
