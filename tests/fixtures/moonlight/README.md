# Replies of `serverinfo`

Made-up replies with the members and the order that `serverinfo` of two hosts gives (`src/nvhttp.cpp`, function `serverinfo`, read on 2026-12-26).
They hold no data of a real computer: the name is `TEST-PC-1`, the address is `127.0.0.1`, the hardware address and the uuids are fixed test values.
The files do not have each member of the real reply; MediaStation reads only `status_code`, `uniqueid`, `HttpsPort`, `currentgame` and whether
`currentgameuuid` is there (only Vibepollo has it; a zero over HTTPS then means "no game that this device started").

| Folder | Source |
| --- | --- |
| `sunshine/` | `LizardByte/Sunshine@76054f62452bf0a3b9f8c5ac1313248443637ad8` |
| `vibepollo/` | `Nonary/Vibepollo@227cd5ef792e80fdbaf23a281bd705a392ad67be` |

Each folder has the same five files. Over HTTP:

- `serverinfo-idle.xml`: the reply when no game runs.
- `serverinfo-running.xml`: the reply while the game with id 7 runs. Over HTTP, Sunshine gives the real id. Vibepollo always gives 0, an empty
  `currentgameuuid` and `SUNSHINE_SERVER_FREE`, so its two files say the same.

Over HTTPS, with the client certificate:

- `serverinfo-https-idle.xml`: the reply to a paired client when no game runs.
- `serverinfo-https-running.xml`: the reply while the game with id 7 runs. Sunshine gives the id to each paired client. Vibepollo gives it only to the
  client that started the game; each other paired client gets the reply of `serverinfo-https-idle.xml`.
- `serverinfo-https-refused.xml`: the reply to a client that the host does not know, after a good TLS handshake.

Over HTTP, `PairStatus` is 0 in both hosts. Over HTTPS, Sunshine gives 0 to a request without the `uniqueid` parameter, so MediaStation does not use it.
The pairing comes from the store of Moonlight, never from this reply. `uniqueid` is the uuid of the computer.

# The store of Moonlight

`store/hosts.json` is the key `HKCU\Software\Moonlight Game Streaming Project\Moonlight` as a list of keys and values (ticket 3.10). Each name and each
registry type is one of the probe report of UM760 (Moonlight 6.2.0). Each value is made up: one computer `TEST-PC-1` with six games `TEST-GAME-<n>`, the
addresses `127.0.0.1` and one of a documentation range, and a fixed test uuid. It holds no certificate and no key: a test puts a pair that it makes at run
time in place of `{{clientCertificate}}`, `{{clientKey}}` and `{{serverCertificate}}`. A `Binary` value is in Base64.

# Outputs of `list --csv`

`sunshine/list.csv`, `vibepollo/list.csv` and `vibepollo/list-denied.csv` are made-up outputs of `Moonlight.exe list <uuid> --csv` of client 6.2.0 (ticket 3.11).
The columns and the header with a space after each comma are those of the probe report of UM760. The names are `TEST-GAME-<n>`; one name of Vibepollo starts with
the invisible U+200B, which a host uses to sort. `list-denied.csv` is the one false entry of id 114514 that Vibepollo gives to a client without the right to read
the list.

The files are UTF-8 text. A test puts the folder of its covers in place of `{{boxart}}`, ends each line with `\r\n` and turns the text into bytes of the code page
1250, so a character outside that page becomes `?`, as the client writes it.
