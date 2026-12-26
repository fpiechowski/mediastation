# Replies of `serverinfo`

Made-up replies with the members and the order that the HTTP `serverinfo` of two hosts gives (`src/nvhttp.cpp`, function `serverinfo`, read on 2026-12-26).
They hold no data of a real computer: the name is `TEST-PC-1`, the address is `127.0.0.1` and the uuid is a fixed test value.

| Folder | Source |
| --- | --- |
| `sunshine/` | `LizardByte/Sunshine@76054f62452bf0a3b9f8c5ac1313248443637ad8` |
| `vibepollo/` | `Nonary/Vibepollo@227cd5ef792e80fdbaf23a281bd705a392ad67be` |

Each folder has the same two files:

- `serverinfo-idle.xml`: the reply when no game runs.
- `serverinfo-running.xml`: the reply while the game with id 7 runs. Over HTTP, Sunshine gives the real id. Vibepollo always gives 0, an empty
  `currentgameuuid` and `SUNSHINE_SERVER_FREE`, so its two files say the same.

Over HTTP, `PairStatus` is 0 in both hosts. The pairing therefore comes from the store of Moonlight, never from this reply. `uniqueid` is the uuid of the
computer.
