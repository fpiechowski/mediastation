# Digest: cost baseline of the Netflix driver (repo, 2026-11-27, UM760)

Source: this repository at master 37c4012. Read-only (git log, wc, tickets.py status). This is the cost baseline for the estimate, not a research claim about the services.

- `web/page/drivers/netflix/`: production TS 1441 lines (driver.ts 822, watch-panel-controller.ts 323, watch-dom.ts 47, fixture-guard.ts, player-model fixture), tests 11289 lines, 12 sanitized DOM fixtures (browse, browse-progress-row, error, limit, login, modal, profiles, search, title, watch-audio-subtitle, watch-next-episode, watch-series-end), `manifest.json` (service, matches, startUrl, driverVersion).
- Shared runtime `web/page/runtime/` (focus, pause, playback, media, screen, text-focus, bridge, raw-keys, close, paused-reload, idle-cursor): reusable by every driver through the `ServiceDriver` contract in `web/page/runtime/driver.ts` (onAction, onBack, recognizeScreen, onScreen, onTick, playbackInfo, holdsPause, closePath, passesRawKeys, onOskClosed, onPause).
- Live checks for Netflix: `tools/check-netflix-{dpad,pause,playback,preflight,screens}.ps1`, `tools/check-osk-netflix.ps1`, `tools/netflix-dump-screens.mjs`, `tools/netflix-watch-panel-probe.mjs`, `tools/probe-slow-netflix.mjs`; 5265 lines together.
- Tickets (tickets.py status): epic-netflix-dpad 39 tickets (done), epic-netflix-stabilization 14 (done). Part of epic-netflix-dpad built the shared runtime (focus engine, PageRuntime, smoke), so it is not all driver cost.
- Commits that touch the driver folder: first 2026-10-29 (story 6.2), last 2026-11-27 (11.18): about 4 weeks of calendar time, 38 commits.
- Constraint from spec (Constraints): a new service is an `apps.json` entry plus a driver folder, with no host code change.
