# Digest A1 round 1: Moonlight PC client (web and upstream source, accessed 2026-12-23)

## Findings

**Scope note.** Source claims come from a partial clone of `github.com/moonlight-stream/moonlight-qt` read on 2026-12-23. HEAD was `552bc3b59a2c9afd863a13d564da19d5f2827192` (2026-12-22) and the latest tag `v6.2.0` is commit `de2467e433821664cdd2224aad8c89a625be1ad9` (2026-10-03). Nothing was built or run. Budgets were spent in full: 30 git commands, 8 web sources, 14 web calls.

### Q1. Command line

1. **[load-bearing]** The parser has four actions: `stream`, `quit`, `pair` and `list`; with no arguments Moonlight starts its normal GUI. No action lists the known or paired hosts.
   source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/commandlineparser.cpp | publisher: moonlight-stream (upstream repo) | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

2. Exact syntax: `moonlight stream <host> "<app>" [options]`, `moonlight quit <host>`, `moonlight pair <host> [--pin <4 digits>]`, `moonlight list <host> [--csv] [--verbose]`. `<host>` is "Host computer name, UUID, or IP address"; `--help` and `--version` exist per action, and single-dash long options are accepted.
   source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/commandlineparser.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

3. `stream` options are: `--720 --1080 --1440 --4K --resolution <WxH> --fps <n> --bitrate <kbps> --packet-size <n> --display-mode fullscreen|windowed|borderless --audio-config stereo|5.1-surround|7.1-surround --capture-system-keys never|fullscreen|always --video-codec auto|H.264|HEVC|AV1 --video-decoder auto|software|hardware`. Toggles, each with a `--no-` form, are: `vsync, multi-controller, quit-after, absolute-mouse, mouse-buttons-swap, touchscreen-trackpad, game-optimization, audio-on-host, frame-pacing, mute-on-focus-loss, background-gamepad, reverse-scroll-direction, swap-gamepad-buttons, keep-awake, performance-overlay, hdr, yuv444`.
   source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/commandlineparser.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

4. `stream` selects the application by name only, with a case-insensitive exact match; there is no way to pass an app id. It waits up to 30 s for the host and 10 s for the app.
   source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/startstream.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

5. First appearance: `stream` in commit `d14cfb57` (2018-09-29, first tag v0.6.0); `quit` in `0ab07303` (2018-12-05, first tag v0.7.0); `pair` with `--pin` in `aaf59c2d` (2022-08-24) and `list` with `--csv` in `de881769`/`0802609f` (2022-08-25), both first tagged in v4.2.0 (2022-09-10). The v4.2.0 release notes confirm "Added support for pairing via the command-line" and "listing installed apps on a host via the command-line".
   source: https://github.com/moonlight-stream/moonlight-qt/commit/de881769950bf34ed8af6ba8786dcfe378452f6d (`git describe --contains`: v4.2.0~19; pair v4.2.0~21; quit v0.7.0~8; stream v0.6.0~37) and https://github.com/moonlight-stream/moonlight-qt/releases | publisher: moonlight-stream | pub_date: 2022-09-10 | accessed: 2026-12-23 | confidence: high | class: version

6. **[load-bearing]** `list` prints one app name per line to stdout. With `--csv` it prints the header `Name, ID, HDR Support, App Collection Game, Hidden, Direct Launch, Boxart URL`, then rows `"<name>",<id>,true|false,true|false,true|false,true|false,"<boxart url>"`. The diff v4.2.0..v6.2.0 does not touch the header or row format.
   source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/listapps.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

7. In v6.2.0 the CSV does not escape a double quote inside an app name. The fix (`6c3dd28c`, 2026-12-20) is on master only. `--verbose` writes the progress lines "Establishing connection to PC..." and "Loading app list..." to stdout, mixed with the data.
   source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/listapps.cpp (`git diff v6.2.0 HEAD`) | publisher: moonlight-stream | pub_date: 2026-12-20 | accessed: 2026-12-23 | confidence: high | class: behaviour

8. The "Boxart URL" column is whatever `BoxArtManager::loadBoxArt` returns: a `file:` URL to the cached PNG if one exists, otherwise the placeholder `qrc:/res/no_app_image.png`. The download it starts in that case is asynchronous, while `list` exits straight after printing.
   source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/boxartmanager.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

9. `list` runs without a GUI and, since v6.2.0, asks the host for the app list live (`NvHTTP::getAppList`), so the host must be online. v4.2.0 to v6.1.0 printed the list from the polled state; the v6.2.0 notes say "Fixed stale app list being displayed when using CLI commands".
   source: https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/cli/listapps.cpp (`git diff v4.2.0 v6.2.0`) and https://github.com/moonlight-stream/moonlight-qt/releases/tag/v6.2.0 | publisher: moonlight-stream | pub_date: 2026-10-03 | accessed: 2026-12-23 | confidence: high | class: behaviour

10. Exit codes of `list`: 0 on success; 1 when the app-list request throws (text on stderr); -1 when the host is not found in 30 s ("Failed to connect to <host>") or is not paired. Parser errors exit 1 with the message and help text on stderr; `--help` and `--version` exit 0 on stdout.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/listapps.cpp and .../app/cli/commandlineparser.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

11. **[load-bearing]** `stream` and `pair` load QML views (`CliStartStreamSegue.qml`, `CliPair.qml`). Their failures ("Failed to connect to …", "Failed to find application …", "… is already paired", not paired) appear in an on-screen error dialog whose close handler calls `Qt.quit()`, so the result is not reported through stdout or a distinct exit code. `main.cpp` dispatches `quit` to a QML view the same way (`CliQuitStreamSegue.qml`, not read).
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/gui/CliStartStreamSegue.qml and .../app/gui/CliPair.qml and .../app/main.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: medium | class: behaviour

12. When another app already runs on the host, `stream` shows a Yes/No dialog ("Are you sure you want to quit %1? Any unsaved progress will be lost."); "No" quits Moonlight. A CLI-launched session is pushed with `quitAfter: true`.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/gui/CliStartStreamSegue.qml | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

13. A search of `app/` at HEAD for `QLocalServer`, `QLocalSocket`, `QSharedMemory`, `QLockFile`, `SingleApplication`, `CreateMutex` and "already running" found only unrelated `SDL_CreateMutex` calls: there is no single-instance guard. Each CLI call is therefore a separate process beside a running GUI instance, sharing the same settings store (the last step is my inference).
    source: https://github.com/moonlight-stream/moonlight-qt/tree/552bc3b59a2c9afd863a13d564da19d5f2827192/app (`git grep`) | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: medium | class: behaviour

14. On Windows, Moonlight is a `/SUBSYSTEM:WINDOWS` program that calls `AttachConsole(ATTACH_PARENT_PROCESS)` and keeps stdout/stderr handles a parent redirected. It flushes both at exit because "console redirection for the list command doesn't work reliably" otherwise. For `list` it suppresses its own log lines on the console.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/main.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

15. `ComputerSeeker` matches `<host>` case-insensitively against name, UUID, (HEAD only) server id and every stored address. It sends a wake packet to a known host, and adds an unknown host by address before polling.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/computerseeker.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

### Q2. Storage

16. **[load-bearing]** All persistent state goes through Qt `QSettings` with organization "Moonlight Game Streaming Project" and application "Moonlight" (same at v5.0.1 and v6.2.0). Qt's documented pattern for Windows `NativeFormat` is `HKEY_CURRENT_USER\Software\<org>\<app>`, which gives `HKEY_CURRENT_USER\Software\Moonlight Game Streaming Project\Moonlight` (derived, not read from a machine).
    source: https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/main.cpp and https://doc.qt.io/qt-6/qsettings.html | publisher: moonlight-stream; The Qt Company | pub_date: 2026-10-03; unknown | accessed: 2026-12-23 | confidence: medium | class: behaviour

17. Hosts are the QSettings array `hosts`. Each entry has `hostname`, `customname`, `uuid`, `mac` (6-byte array), `localaddress`/`localport`, `remoteaddress`/`remoteport`, `ipv6address`/`ipv6port`, `manualaddress`/`manualport`, `srvcert` (server certificate, PEM) and `nvidiasw`. Qt's documented array layout is `<array>/size`, `<array>/1/<key>`, `<array>/2/<key>`.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/backend/nvcomputer.cpp and https://doc.qt.io/qt-6/qsettings.html | publisher: moonlight-stream; The Qt Company | pub_date: 2026-10-03; unknown | accessed: 2026-12-23 | confidence: high | class: behaviour

18. Each host entry holds a nested array `apps` with `name`, `id`, `hdr`, `appcollector`, `hidden` and `directlaunch`. An empty app list never overwrites a stored one.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/backend/nvapp.cpp and .../blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/nvcomputer.cpp | publisher: moonlight-stream | pub_date: 2026-10-03 | accessed: 2026-12-23 | confidence: high | class: behaviour

19. The pairing state is not stored: a loaded host starts as `PS_UNKNOWN` and is checked against the live host. The `hosts` array is therefore "known hosts", not "paired hosts".
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/nvcomputer.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

20. A save writes all hosts to `hostsbackup` (without apps), removes and rewrites the whole `hosts` array, then removes `hostsbackup`. At start, a non-empty `hostsbackup` is read in place of `hosts`. The v5.0.0 notes list "Fixed paired hosts being forgotten if Moonlight terminates while writing hosts to disk".
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/computermanager.cpp and https://github.com/moonlight-stream/moonlight-qt/releases | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

21. The client identity is three top-level keys in the same store: `uniqueid` (hex string), `certificate` (PEM) and `key` (PEM private key, written as-is). Unreadable values make Moonlight generate a new identity.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/identitymanager.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

22. The key names for hosts, apps and identity are identical at tags v5.0.1, v6.1.0 and v6.2.0: no format change between 5.x and 6.x releases.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/backend/nvcomputer.cpp (`git grep "define SER_" v5.0.1 v6.1.0 v6.2.0`) | publisher: moonlight-stream | pub_date: 2026-10-03 | accessed: 2026-12-23 | confidence: high | class: compat

23. **[load-bearing]** Master changed the host identity one day before this run: commit `b9dd054b` (2026-12-22, "Migrate to new stable server identities", 11 files) adds a `serverid` key per host and migrates stored hosts at start-up. It is in no release.
    source: https://github.com/moonlight-stream/moonlight-qt/commit/b9dd054b3abefec5afa0e13d0d99a3d2b10ccf58 | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: compat

24. Portable mode is on when a file `portable.dat` exists in the current working directory of the process (`QDir::currentPath()`, not the exe folder; same at v5.0.1 and v6.2.0). Settings then use INI format under that directory, and logs, `boxart`, `cache` and `qmlcache` move there too.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/v6.2.0/app/main.cpp and .../blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/path.cpp | publisher: moonlight-stream | pub_date: 2026-10-03 | accessed: 2026-12-23 | confidence: high | class: behaviour

25. The only official text on storage found is the v6.2.0 release intro: for portable Windows, copy the `Moonlight Game Streaming Project` folder from the old version to keep settings and paired hosts. The official Setup Guide documents neither the storage nor the command line.
    source: https://github.com/moonlight-stream/moonlight-qt/releases/tag/v6.2.0 and https://github.com/moonlight-stream/moonlight-docs/wiki/Setup-Guide | publisher: moonlight-stream | pub_date: 2026-10 (release); 2025-02-27 (wiki, older than the 12-month bar) | accessed: 2026-12-23 | confidence: medium | class: ecosystem

### Q3. Pairing

26. The client makes and shows the PIN; the person types it on the host. The GUI dialog reads "Please enter %1 on your host PC…" and "If your host PC is running Sunshine, navigate to the Sunshine web UI to enter the PIN." The Setup Guide says the same for Sunshine and GeForce Experience.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/gui/PcView.qml and https://github.com/moonlight-stream/moonlight-docs/wiki/Setup-Guide | publisher: moonlight-stream | pub_date: 2026-12-22; 2025-02-27 | accessed: 2026-12-23 | confidence: high | class: behaviour

27. `pair <host> [--pin NNNN]` opens a window that shows "Pairing... Please enter '<pin>' on <host>." It uses the given PIN or a random one, waits 10 s for the host, and ends with a "Pairing completed successfully" dialog or an error dialog (for example "… is already paired").
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/pair.cpp and .../app/gui/CliPair.qml | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

28. In v6.2.0 `--pin` is checked for length 4 only; master checks for four digits (`bd405f57`, 2026-11-15).
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli/commandlineparser.cpp (`git diff v6.2.0 HEAD`) | publisher: moonlight-stream | pub_date: 2026-11-15 | accessed: 2026-12-23 | confidence: high | class: behaviour

29. At the client, pairing needs no text entry: the PIN is only shown, the result dialogs are `NavigableMessageDialog`, and `main.cpp` registers `SdlGamepadKeyNavigation`. The PIN still has to be entered at the host, and adding a host that was not found automatically means "entering its IP address" in the GUI.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/gui/CliPair.qml and https://github.com/moonlight-stream/moonlight-docs/wiki/Setup-Guide | publisher: moonlight-stream | pub_date: 2026-12-22; 2025-02-27 | accessed: 2026-12-23 | confidence: medium | class: behaviour

### Q4. Box art

30. Box art is cached as `<cache dir>/boxart/<host uuid>/<app id>.png`. It is re-encoded as PNG and written with `QSaveFile`. It is fetched only on request (4 worker threads) and deleted with the host. The cache dir is Qt `CacheLocation`, or `<cwd>/boxart` in portable mode.
    source: https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/backend/boxartmanager.cpp and .../app/path.cpp | publisher: moonlight-stream | pub_date: 2026-12-22 | accessed: 2026-12-23 | confidence: high | class: behaviour

### Q5. Releases and stability

31. **[load-bearing]** The latest release is v6.2.0 (tag commit 2026-10-03T19:02-05:00; the releases page shows "04 Oct 00:44", marked Latest; seen 2026-12-23). Earlier tags: v6.1.0 2024-09-16, v6.0.1 2024-06-29, v6.0.0 2024-06-05, v5.0.1 2023-11-01, v5.0.0 2023-10-18. So there was one release in the last two years, after a gap of about 24 months, while master is active (HEAD 2026-12-22).
    source: https://github.com/moonlight-stream/moonlight-qt/releases and `git for-each-ref refs/tags` on the clone | publisher: moonlight-stream | pub_date: 2026-10-03 | accessed: 2026-12-23 | confidence: high | class: version

32. CLI behaviour changed in each 6.x release, per the release notes:
    - v6.0.0: "Log messages on Windows will print to stderr instead of a separate log file"; "Fixed inability to redirect stdout and stderr when launching from the command line on Windows"; a CLI stream now wakes a sleeping host.
    - v6.0.1: "More time is now provided for PCs to wake up before displaying an error when starting a stream from the CLI".
    - v6.2.0: "CLI output is now displayed in the console on Windows instead of a dialog box"; "Fixed CLI stream launch causing the saved manual address to be overwritten".

    source: https://github.com/moonlight-stream/moonlight-qt/releases | publisher: moonlight-stream | pub_date: 2024-06 to 2026-10 | accessed: 2026-12-23 | confidence: high | class: compat

33. **[load-bearing]** Issue #2039 (opened 2026-10-09, closed) reports that `stream` in 6.2.0 fails at times with "Failed to connect to <host>" after 30 s for a paired, online host: 5 of 8 runs failed on 6.2.0, 0 of 6 on 6.1.0. This is one reporter on a macOS client, who traces it to a race in `ComputerSeeker`, which is shared code. No release exists after 6.2.0, so any fix is on master only.
    source: https://github.com/moonlight-stream/moonlight-qt/issues/2039 | publisher: GitHub issue (user nicojan) | pub_date: 2026-10-09 | accessed: 2026-12-23 | confidence: medium | class: compat

34. Issue #939 (opened 2023-01-25, closed): a CLI-launched Moonlight stayed running with no window after an unexpected connection loss. The maintainer cgutman confirmed on 2025-12-27: "It's specific to unexpected connection terminations." The v6.2.0 notes list "Fixed Moonlight not exiting after an abnormal stream termination when launched via the CLI", so 6.1.0 and earlier have the fault.
    source: https://github.com/moonlight-stream/moonlight-qt/issues/939 and https://github.com/moonlight-stream/moonlight-qt/releases/tag/v6.2.0 | publisher: GitHub issue; moonlight-stream | pub_date: 2025-12-27; 2026-10 | accessed: 2026-12-23 | confidence: high | class: compat

35. Issue #1270 (2024-05-02, v5.0.1, Windows 10, closed): `moonlight.exe list <ip> > output.txt` gave an empty file, and capture from C# or C++ failed too. The v6.0.0 note in claim 32 and the flush in `main.cpp` address it. The issue is older than the freshness bars and is cited as history.
    source: https://github.com/moonlight-stream/moonlight-qt/issues/1270 | publisher: GitHub issue (user Searaphim) | pub_date: 2024-05-02 | accessed: 2026-12-23 | confidence: medium | class: compat

36. Issue #728 "Command Line interface" (opened 2022-01-31, still open, label enhancement) asks for a host list, an app list and launch by number. It has no maintainer reply; only the app list exists today.
    source: https://github.com/moonlight-stream/moonlight-qt/issues/728 | publisher: GitHub issue (user klattimer) | pub_date: 2022-01-31 | accessed: 2026-12-23 | confidence: high | class: ecosystem

37. v6.2.0 fixes CVE-2026-33546, CVE-2026-33547 and CVE-2026-41210 ("could allow a malicious host to crash Moonlight when connecting"), and moves to SDL 3.4.18 through sdl2-compat. Extracting the 6.2.0 portable ZIP over 6.1.0 or earlier crashes at start unless `tls\qopensslbackend.dll` is deleted. v6.1.0 dropped Windows older than 10 1809 and all 32-bit Windows.
    source: https://github.com/moonlight-stream/moonlight-qt/releases/tag/v6.2.0 and https://github.com/moonlight-stream/moonlight-qt/releases | publisher: moonlight-stream | pub_date: 2026-10; 2024-09 | accessed: 2026-12-23 | confidence: high | class: compat

38. Master has nine CLI commits dated 2026-12-20 and 2026-12-21 that are in no release, among them "Fix CliStartStream app discovery polling and host filtering" (`673d88ba`), "Fix CliStartStream quit state machine and segue transition" (`15b61c7b`) and "Validate positive resolution and FPS options in CLI parser" (`9e203cd9`).
    source: https://github.com/moonlight-stream/moonlight-qt/commits/552bc3b59a2c9afd863a13d564da19d5f2827192/app/cli (`git log v6.1.0..HEAD -- app/cli`) | publisher: moonlight-stream | pub_date: 2026-12-21 | accessed: 2026-12-23 | confidence: high | class: ecosystem

## Contradictions

- **Windows log target.** The v6.0.0 notes say log messages on Windows "will print to stderr instead of a separate log file" (https://github.com/moonlight-stream/moonlight-qt/releases). `main.cpp` at HEAD still writes `Moonlight-<epoch>.log` to the temp folder when stderr is not redirected, under `#ifdef LOG_TO_FILE` (https://github.com/moonlight-stream/moonlight-qt/blob/552bc3b59a2c9afd863a13d564da19d5f2827192/app/main.cpp). I did not check whether Windows release builds define `LOG_TO_FILE`, so this is open.
- **Fix for #2039.** The issue page as fetched shows no comments and no linked commits (https://github.com/moonlight-stream/moonlight-qt/issues/2039). A search-engine summary of the same issue says a commit titled "Don't start polling from the GUI for a CLI launch" is linked to it. I did not confirm that commit in the repository.
- **Version of `pair` and `list`.** A Softpedia changelog seen in search results puts command-line pairing and listing under 4.3.1; the repository history and the upstream notes put them in v4.2.0 (the v4.2.1 notes repeat the v4.2.0 list). The primary source wins: v4.2.0.
- **Array index base.** The Qt page lists stored keys as `logins/1/…`, but its sample loop passes index 0 to `setArrayIndex()` (https://doc.qt.io/qt-6/qsettings.html). A reader of the raw store should expect keys that start at 1 and should test this.

## Leads

- **Host-side PIN entry.** `pair --pin` lets another program choose the PIN; whether Sunshine can accept that PIN without a person at the host was outside this dimension.
- **Exit code of `stream` and `quit`.** `StreamSegue.qml` and `CliQuitStreamSegue.qml` were not read. A search summary says a CLI session quits only when no error was recorded.
- **Registry value encoding.** The Qt page does not say how `QByteArray` values (`mac`, `srvcert`, `certificate`, `key`) are written to the registry. My unverified belief is `@ByteArray(...)` strings, or binary when the value holds NUL bytes; Qt's `qsettings_win.cpp` would settle it.
- **Windows cache path.** My unverified belief is that `CacheLocation` resolves to `%LOCALAPPDATA%\Moonlight Game Streaming Project\Moonlight\cache`, which puts box art under `…\cache\boxart`.
- **`list` text encoding.** Output goes through `qPrintable`; my unverified belief is that this is the local 8-bit code page on Windows, which matters for non-ASCII app names.
- **Server id migration.** Check whether `uuid` stays the key of the host map and of the box art folder after `b9dd054b`, and when that commit ships.
- **Concurrent writers.** With no single-instance guard (claim 13), a GUI instance and a CLI call each rewrite the whole `hosts` array. The v6.2.0 fix for "saved manual address … overwritten" shows that CLI calls do write to the store.
- **Other consumers, seen only in search results, not read:** vicinaehq/extensions PR #474 and episode6/moonlight-steam-sync PR #2 (both call `moonlight list --csv <host>`), krazyjakee/caskade issue #29 (reported to treat the exit code as meaningless and parse stderr), veldenb/plugin.program.moonlight-qt (Kodi), and the Hyla Stream fork (adds `--data-dir`).
- **Nightly builds.** The maintainer pointed a reporter to "the latest nightly builds" in #939; with one release in two years they are the only way to get master fixes.
- **Direct protocol.** The source has `NvHTTP::getAppList` and `getBoxArt`; a launcher could ask the host itself with the stored client certificate and key. Not researched here.

## Not found

- **A maintainer statement on stability of the CLI or the settings store as an interface.** Queries: `moonlight-qt cgutman "command line" stable interface "list" launcher integration`, `moonlight-qt CLI exit code stream script frontend issue`, `moonlight-qt wiki command line stream list pair` (web search, github.com). Issue #728 has no maintainer reply.
- **Official documentation of the storage location or format.** Query: `moonlight-qt paired hosts registry "Moonlight Game Streaming Project" export settings`; the Setup Guide has nothing on it.
- **Official documentation of the command line** outside `--help` and the source: the Setup Guide has none. The repository README and the rest of the wiki were not read.
- **A problem report about `list --csv`.** Query: `moonlight-qt command line "list" "--csv" issue` returned none.
- **Not read for budget:** issues #448 and #209 (the original requests for `list` and `pair`), the commit `c93f7e73` behind the "console instead of a dialog box" change, and close dates of #2039, #1270 and #939 (the fetched pages did not show them).
