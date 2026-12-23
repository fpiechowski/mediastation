# Research brief: shell, Moonlight hosts, settings, installer

Run date: 2026-12-23. Machine: ALDER. Mode: headless, preset `standard`, validation `normal`, red team off.

## Decision

What the setup of the next initiative must decide: how the app lists Moonlight hosts and their applications and starts one; how in-app settings and a first-run wizard work in the current stack with a gamepad; which graphical installer and which code-signing path serve installs by other people; and how the update-channel switch enters the settings UI. The output is recommendations, a proposed split into epics and a list of questions for the user.

## Strands and topology

Two strands, breadth-first, each within the `normal` cap of 3 assistants at once.

- Part A, web (type `technical`; dimension A3 has the decision shape `select`). Researchers work behind the research firewall: they get their own questions and the cards below, no project files.
- Part B, codebase (rules of `references/codebase.md`). Researchers get Part B only.

## Part A: web questions

Freshness bars: versions and compatibility 1 month; pricing 3 months; ecosystem signals 6 months; landscape 12 months; patterns 2 years. Two-source classes: version and compatibility claims; pricing figures; a claim that a technology failed; a cell that decides between the top two installer candidates.

- A1 Moonlight client: command line of the PC client (commands, syntax, output, exit codes, behaviour beside a running instance); where and how it stores paired hosts, cached application lists and its identity; pairing flow and whether a gamepad alone can finish it; box art cache; stability of the command line and of the stored settings across versions.
- A2 Host side: the GameStream HTTP(S) protocol as Sunshine implements it (endpoints, ports, parameters, authentication); the pairing handshake; independent client libraries and their licences; reuse of the client's identity by another program; Sunshine's own configuration API; host discovery; ecosystem state and forks.
- A3 Windows installers (select): candidates against the requirements below.
- A4 Code signing and SmartScreen: how Windows treats unsigned and newly signed installers today; signing options for an individual open-source developer in the EU, with eligibility, price and CI use.
- A5 Licence and distribution obligations: launching, bundling or linking a GPLv3 client; redistribution terms of the WebView2 Runtime and .NET; licence choice and what free signing programs and stores require; support practice of comparable solo-maintained projects.
- A6 Settings UI and config persistence patterns: directional-focus libraries for React; 10-foot guidance for settings and first-run wizards; schema versioning, migration and atomic writes of JSON settings in desktop apps; precedents where a settings UI and a hand-edited JSON file coexist.

### Installer requirements (from the architecture, not from the web)

Hard gates:

1. Graphical wizard that a person other than the author can complete.
2. Per-user install with no administrator rights for the default path (today: files under `%LOCALAPPDATA%\Programs\<product>\<version>\`, user data under `%LOCALAPPDATA%\<product>\`, one Task Scheduler task at logon).
3. Coexists with the product's own updater: the updater unpacks each new version into a sibling version folder, repoints the scheduled task and removes old version folders. The installer must not repair, revert or block those changes, and its uninstaller must remove folders it did not write.
4. Builds unattended on a GitHub Actions Windows runner.
5. The licence permits free use for an open-source or personal project.
6. The output can be signed with Authenticode.

Weighted preferences: cost (3), maintenance health of the tool (3), custom steps (create a scheduled task, write a small JSON file, check or install the WebView2 Runtime, detect Microsoft Edge and the Moonlight client) (3), clean uninstall and repair by running the installer again (2), winget friendliness (1), localisation in Polish and English (1), learning curve (1).

## Part B: codebase questions

Repository commit: `6437203cb3292ceef0aa5bc747233e7da7f1a075` (short `6437203c`). File budget: 15 files for each question. History budget: 10 commits. Validation: `normal`.

Paths left out of every search: `_bmad-output`, `_bmad`, `.agents`, `.nimbalyst`, `nimbalyst-local`, `spike`, `TODO.md`, `session_tree.excalidraw`, `skills-lock.json`.

1. (how) How does the application load its configuration files at start, validate them, and react to a missing file, malformed JSON, an unknown field or an out-of-range value? Include what the user sees and what the process does.
2. (where) Where is each key of `settings.json` and `input.json` defined? List every key with its type, default value and allowed values or range, and one place where its value is used.
3. (how) How does the shell page (`web/shell`) decide which screen to show, move focus on directional input, and exchange state and commands with the host process? Name each message kind that crosses the bridge.
4. (how) How does the application get text from the user: how is the on-screen keyboard opened, driven and closed, and which code receives the text?
5. (how) How does the application check for an update, choose a release and apply it, and how does the value of the update channel reach that code?
6. (how) How is the product installed, repaired and removed: what does `tools/install.ps1` do step by step (files, folders, scheduled task, `install.json`, rights it needs), and what does the release workflow build and publish?
7. (how) How does the application start, adopt, bring to the foreground and stop an entry of type `moonlight`, and what does it pass to and read from the Moonlight client process?
8. (what touches) What code writes files under the data root at run time, logs left out? For each writer: the file, the trigger, and how the write is protected against a partial write.
9. (how) How are configuration validation, the shell page's focus movement and the host–page contracts tested, and which commands run those tests?
