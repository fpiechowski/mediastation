---
id: 26
type: story
title: "Decyzja: cache npm w release.yml"
parent: epic-mapa-pokrycia
after: [24]
hitl: false
risk: low
tracker_id: "MED-70"
remote: "nimbalyst://MED-70"
tracker_status: backlog
---

# Decyzja: cache npm w release.yml

## Description

Ticket kończy się decyzją z powodem, nie samą zmianą. `release.yml` ma `permissions: contents: write`, a README `actions/setup-node` odradza wtedy cache menedżera pakietów (zatruty cache w workflow z prawem zapisu). Plan sprawdza README akcji w przypięnej wersji i dowodzi, czy `cache: npm` jest bezpieczny w tym workflow, i zapisuje wynik w Notes epiki z datą i `(auto)`. Zmiana w `release.yml` powstaje tylko, gdy decyzja jest „tak”, razem z przypadkiem w `ReleaseWorkflowTests`; „nie” kończy ticket samym zapisem powodu. Epic Lead może odrzucić ticket bez budowy.

## Requirements

Verify: (1) Notes epiki mają wpis decyzji z powodem i odsyłaczem do README akcji. (2) Jeśli zmiana weszła: `ReleaseWorkflowTests` dopuszcza dokładnie ten klucz `cache` i pada przy innym; jeśli nie weszła: `release.yml` bez zmiany. (3) `dotnet test --filter "Category!=Desktop"` zielone.

## References

- parent — _bmad-output/initiative-headless-tests/tickets/epic-mapa-pokrycia/epic-mapa-pokrycia.md
