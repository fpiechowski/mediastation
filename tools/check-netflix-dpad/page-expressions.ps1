# The JS templates and expressions that tools/check-netflix-dpad.ps1 evaluates on the page; it dot-sources this file at the top level.
if ($MyInvocation.InvocationName -ne '.') { throw 'page-expressions.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

# Facts of the screen; the same selectors and rules as tools/pause-measure.ps1 (Get-ScreenFromFacts). Only the verdict leaves this script.
$ScreenFactsExpression = @'
(function () {
  var path = location.pathname.replace(/^\/[a-z]{2}(-[a-z]{2})?(?=\/|$)/i, '') || '/';
  var gate = ['[data-uia="profile-gate-screen"]', '[data-uia="profile-selector"]', '.profiles-gate-container', '[data-uia="profile-choices-page"]', '.list-profiles', '[data-uia="profile-link"]', 'button[data-uia^="profile-selector+tile-"]'].some(function (s) { return !!document.querySelector(s); });
  var err = '';
  var errs = document.querySelectorAll('.nfp-fatal-error-view, .error-page, [data-uia*="error"], [class*="ErrorView"]');
  for (var i = 0; i < errs.length && !err; i++) { err = (errs[i].innerText || '').trim().slice(0, 400); }
  return JSON.stringify({
    path: path,
    hasProfileGate: gate,
    profileButtons: document.querySelectorAll('button[data-uia^="profile-selector+tile-"]').length,
    limitText: err,
    hasError: err.length > 0,
    hasLoginForm: !!document.querySelector('input[name="userLoginId"], [data-uia="login-page-container"], [data-uia="header-login-link"]'),
    cards: document.querySelectorAll('a[data-uia$="-card"]').length
  });
})()
'@

# State of the ring: numbers and data-uia, no title and no identifier of a profile: `bare` cuts it off, and the key is compared on
# the page, so only an index leaves it. The token goes through a detached element, because the browser serializes
# the value itself. `rects` holds the visible cards of the row with the ring, or of the first row with cards when there is no ring.
# Indexes in the DOM shift when the carousel adds cards on both sides, so `fromLast` and `fromMark` are distances counted in the
# DOM of this moment, from the ring of the previous state and from the marked card. They stay in the evidence, and steps 11 and 13
# still use `isMark`, but steps 5 and 6 count by title (story 7.35, DW-128): Netflix re-draws a row with new elements and the same
# `href`, so an element is no title. The state first runs one step of the title walk of $MarkTemplate, then gives `titleStep` (titles
# since the previous state with the ring in the marked row; null without such a ring or when the previous title left the row
# meanwhile), `titleWalk` (titles since the mark), `titleCount` (titles of the row with the ring), `onMarkTitle`, `inMarkedTitles`
# (the title of the ring among those of the marked page) and `walkBroken`. Hrefs stay on the page; only numbers and booleans leave.
$StateTemplate = @'
(() => {
  if (typeof console.info.msWalkStep === 'function') console.info.msWalkStep();
  const CARD = 'a[data-uia$="-card"]', ROW = '[data-uia^="carousel-row-section"]';
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const ringed = [...document.querySelectorAll('[style*="box-shadow"]')].filter((c) => c.style.getPropertyValue('box-shadow') === want && c.style.getPropertyPriority('box-shadow') === 'important');
  const foreign = [...document.querySelectorAll(CARD)].filter((c) => c.style.getPropertyValue('box-shadow') !== '' && !ringed.includes(c)).length;
  const visible = (row) => [...row.querySelectorAll(CARD)].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; });
  const rows = [...document.querySelectorAll(ROW)];
  const el = ringed[0] || null;
  const modal = document.querySelector('[data-uia="modal-motion-container-DETAIL_MODAL"]');
  const row = el ? el.closest(ROW) : rows.find((r) => visible(r).length > 0) || null;
  const list = row ? visible(row) : [];
  const all = row ? [...row.querySelectorAll(CARD)] : [];
  const at = el ? all.indexOf(el) : -1;
  const rec = console.info;
  const tiles = [...document.querySelectorAll('button[data-uia^="profile-selector+tile-"]')];
  const bare = (element) => { const value = element ? element.getAttribute('data-uia') : null; return value && value.startsWith('profile-selector+tile-') ? 'profile-selector+tile-' : value; };
  const key = localStorage.getItem('__KEY__');
  const active = document.activeElement;
  const distance = (from) => { const i = from ? all.indexOf(from) : -1; return at < 0 || i < 0 ? null : at - i; };
  const fromLast = distance(rec.msRing);
  const fromMark = distance(rec.msMark);
  const inMarkedPage = !!el && (rec.msPage || []).includes(el);
  const isMark = !!el && el === rec.msMark;
  const markConnected = !!rec.msMark && rec.msMark.isConnected;
  rec.msRing = el;
  const walking = typeof rec.msMarkHref === 'string';
  const elHref = el ? el.getAttribute('href') : null;
  const inWalkRow = walking && !!el && !!row && row.getAttribute('data-uia') === rec.msWalkRow;
  const titleStep = inWalkRow && elHref !== null && elHref === rec.msWalkHref && !rec.msWalkBrokenRead ? rec.msWalk - rec.msWalkRead : null;
  if (inWalkRow && elHref !== null) { rec.msWalkRead = rec.msWalk; rec.msWalkBrokenRead = false; }
  const titleCount = el && row ? new Set(all.map((c) => c.getAttribute('href')).filter((h) => h !== null)).size : 0;
  const box = el ? el.getBoundingClientRect() : null;
  const side = (name) => { const b = row ? row.querySelector('[data-uia="carousel-hawkins-' + name + '-button"]') : null; return b ? b.getBoundingClientRect().width : null; };
  const nav = document.querySelector('[data-uia="navigation"]');
  const navBox = nav ? nav.getBoundingClientRect() : null;
  const field = document.querySelector('input[data-uia="navigation+actions+search+input"]');
  const icon = document.querySelector('[data-uia="navigation+actions+search+icon"]');
  const shown = (e) => !!e && getComputedStyle(e).visibility !== 'hidden';
  const gallery = [...document.querySelectorAll('[data-uia="gallery"] ' + CARD)];
  const lines = [];
  for (const card of gallery) {
    const top = card.getBoundingClientRect().top;
    const line = lines.find((l) => Math.abs(l.top - top) <= 8);
    if (line) line.cards.push(card); else lines.push({ top: top, cards: [card] });
  }
  lines.sort((a, b) => a.top - b.top);
  const lineIndex = el ? lines.findIndex((l) => l.cards.includes(el)) : -1;
  // Ticket 8.23: while the cursor is hidden the page holds a constructed sheet with `pointer-events: none` on everything but the root, so a hit test lands on
  // `html`. The probe turns those sheets off for this one synchronous hit test and back on in `finally` (nothing renders in between), which is a fix of the
  // measurement, not of the assertion: the ring is still asked to be the top element at its own center.
  const hitAt = (x, y) => {
    const held = [...(document.adoptedStyleSheets || [])].filter((s) => { try { return !s.disabled && [...s.cssRules].some((r) => r.cssText.includes('pointer-events')); } catch (e) { return false; } });
    try {
      held.forEach((s) => { s.disabled = true; });
      return document.elementFromPoint(x, y);
    } finally {
      held.forEach((s) => { s.disabled = false; });
    }
  };
  const hit = box ? hitAt((box.left + box.right) / 2, (box.top + box.bottom) / 2) : null;
  return JSON.stringify({
    ringCount: ringed.length,
    foreignShadow: foreign,
    modal: !!modal,
    inModal: !!(el && modal && modal.contains(el)),
    uia: bare(el),
    tileIndex: el ? tiles.indexOf(el) : -1,
    tileCount: tiles.length,
    tileClicks: rec.msTileClicks === undefined ? null : rec.msTileClicks,
    keyStored: key !== null,
    keyIndex: tiles.findIndex((t) => t.getAttribute('data-uia') === key),
    activeUia: bare(active),
    activeInField: !!active && active.matches('input, textarea, select'),
    cards: document.querySelectorAll(CARD).length,
    primaryAction: !!el && el.matches('.error-page--content--buttons button.color-primary'),
    recorder: Array.isArray(rec.msEntries),
    jbv: new URLSearchParams(location.search).has('jbv'),
    watch: /\/watch(\/|$)/i.test(location.pathname),
    row: row ? row.getAttribute('data-uia') : null,
    rowIndex: row ? rows.indexOf(row) : -1,
    visible: list.length,
    index: el ? list.indexOf(el) : -1,
    fromLast: fromLast,
    fromMark: fromMark,
    isMark: isMark,
    markConnected: markConnected,
    inMarkedPage: inMarkedPage,
    titleStep: titleStep,
    titleWalk: walking ? rec.msWalk : null,
    titleCount: titleCount,
    onMarkTitle: walking && elHref !== null && elHref === rec.msMarkHref,
    inMarkedTitles: walking && elHref !== null && (rec.msPageHrefs || []).includes(elHref),
    walkBroken: walking ? rec.msWalkBroken === true : null,
    leftWidth: side('left'),
    rightWidth: side('right'),
    middleX: box ? (box.left + box.right) / 2 : null,
    onScreen: !!box && box.width > 0 && box.left >= 0 && box.right <= innerWidth && box.bottom > 0 && box.top < innerHeight,
    scrollY: scrollY,
    scrollWidth: document.documentElement.scrollWidth,
    active: document.activeElement ? document.activeElement.localName : null,
    activeIsField: !!field && document.activeElement === field,
    focusin: rec.msFocusin,
    fieldVisible: shown(field),
    iconVisible: shown(icon),
    inNav: !!(el && nav && nav.contains(el)),
    ringInsideNav: !!(box && navBox && box.top - 8 >= navBox.top && box.bottom + 8 <= navBox.bottom && box.left - 8 >= 0 && box.right + 8 <= innerWidth),
    ringOnTop: !!(el && hit && (el === hit || el.contains(hit))),
    inSuggestions: !!el && el.matches('a[data-uia="search-suggestion-item-link"]'),
    suggestions: [...document.querySelectorAll('a[data-uia="search-suggestion-item-link"]')].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; }).length,
    inGallery: lineIndex >= 0,
    line: lineIndex,
    column: lineIndex < 0 ? -1 : lines[lineIndex].cards.indexOf(el),
    lineLength: lineIndex < 0 ? 0 : lines[lineIndex].cards.length,
    galleryCards: gallery.length,
    galleryLines: lines.length,
    onSearch: /^(\/[a-z]{2}(-[a-z]{2})?)?\/search(\/|$)/i.test(location.pathname),
    transform: el ? getComputedStyle(el).transform : null,
    radius: el ? getComputedStyle(el).borderRadius : null,
    rects: list.map((c) => { const b = c.getBoundingClientRect(); return { x: b.x, w: b.width, h: b.height }; })
  });
})()
'@

# Marks the ringed card and the visible cards of its row for later comparing, in the recorder only, and starts the title walk of
# steps 5 and 6 (story 7.35, DW-152): a step of the walk moves `msWalk` by the change of the ring's position among the cards of the
# marked row (`msWalkEl`, `msWalkPos`), so a title that stands twice outside the clone cycle counts its elements. Only a row with a
# cycle (period = the number of its distinct titles) takes the change modulo that period, in (-p/2, p/2]; so a circular row re-based
# by a cycle keeps the walk. A ring outside the marked row, or none, is no step. A previous title missing from the row breaks the walk
# (`msWalkBroken`). A step runs every 50 ms and at each read of $StateTemplate; a new mark replaces the timer of before, which stops after 30 s.
$MarkTemplate = @'
(() => {
  const CARD = 'a[data-uia$="-card"]', ROW = '[data-uia^="carousel-row-section"]';
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const f = console.info;
  const ringedCard = () => [...document.querySelectorAll(CARD)].find((c) => c.style.getPropertyValue('box-shadow') === want) || null;
  const el = ringedCard();
  const row = el ? el.closest(ROW) : null;
  f.msMark = el;
  f.msPage = row ? [...row.querySelectorAll(CARD)].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; }) : [];
  f.msMarkHref = el ? el.getAttribute('href') : null;
  f.msPageHrefs = f.msPage.map((c) => c.getAttribute('href'));
  f.msWalk = 0;
  f.msWalkRead = 0;
  f.msWalkHref = f.msMarkHref;
  f.msWalkRow = row ? row.getAttribute('data-uia') : null;
  f.msWalkBroken = false;
  f.msWalkBrokenRead = false;
  if (f.msWalkTimer) clearInterval(f.msWalkTimer);
  if (f.msWalkStop) clearTimeout(f.msWalkStop);
  f.msWalkEl = el;
  f.msWalkPos = el && row ? [...row.querySelectorAll(CARD)].indexOf(el) : -1;
  f.msWalkStep = () => {
    if (typeof f.msWalkHref !== 'string') return;
    const ring = ringedCard();
    const ringRow = ring ? ring.closest(ROW) : null;
    if (!ringRow || ringRow.getAttribute('data-uia') !== f.msWalkRow) return;
    const now = ring.getAttribute('href');
    if (now === null || ring === f.msWalkEl) return;
    const all = [...ringRow.querySelectorAll(CARD)];
    const hrefs = all.map((c) => c.getAttribute('href'));
    const at = all.indexOf(ring);
    let from = f.msWalkEl && f.msWalkEl.isConnected ? all.indexOf(f.msWalkEl) : -1;
    if (from < 0) for (let i = 0; i < hrefs.length; i++) if (hrefs[i] === f.msWalkHref && (from < 0 || Math.abs(i - f.msWalkPos) < Math.abs(from - f.msWalkPos))) from = i;
    f.msWalkHref = now;
    f.msWalkEl = ring;
    f.msWalkPos = at;
    if (from < 0) { f.msWalkBroken = true; f.msWalkBrokenRead = true; return; }
    let d = at - from;
    let p = 1;
    while (p < hrefs.length && hrefs.some((h, i) => i + p < hrefs.length && h !== hrefs[i + p])) p++;
    if (p < hrefs.length && p === new Set(hrefs).size) { d = ((d % p) + p) % p; if (d > p / 2) d -= p; }
    f.msWalk += d;
  };
  f.msWalkTimer = setInterval(f.msWalkStep, 50);
  const timer = f.msWalkTimer;
  f.msWalkStop = setTimeout(() => clearInterval(timer), 30000);
  return !!el;
})()
'@

# Where the arrows go: the first row whose right button has a width.
$TargetRowExpression = @'
(() => {
  const rows = [...document.querySelectorAll('[data-uia^="carousel-row-section"]')];
  const index = rows.findIndex((r) => { const b = r.querySelector('[data-uia="carousel-hawkins-right-button"]'); return !!b && b.getBoundingClientRect().width > 0; });
  return JSON.stringify({ index: index, row: index < 0 ? null : rows[index].getAttribute('data-uia'), rows: rows.length });
})()
'@

# Size and x of the visible cards of one row, ring or no ring.
$RowRectsTemplate = @'
(() => {
  const row = document.querySelector('[data-uia="__ROW__"]');
  if (!row) return '[]';
  const list = [...row.querySelectorAll('a[data-uia$="-card"]')].filter((c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth; });
  return JSON.stringify(list.map((c) => { const b = c.getBoundingClientRect(); return { x: b.x, w: b.width, h: b.height }; }));
})()
'@

# The expected order of the modal's actions, read from the DOM, because a title can lack the rating or the list button.
$ActionsExpression = @'
(() => {
  const modal = document.querySelector('[data-uia="modal-motion-container-DETAIL_MODAL"]');
  if (!modal) return '[]';
  const actions = [...modal.querySelectorAll('[data-uia="play-button"], [data-uia="add-to-my-list"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], [data-uia="previewModal-closebtn"]')];
  return JSON.stringify(actions.filter((a) => { const b = a.getBoundingClientRect(); return !a.closest('[data-uia="titleCard--container"]') && b.width > 0 && b.left >= 0 && b.right <= innerWidth; }).map((a) => a.getAttribute('data-uia')));
})()
'@

$HasToggleExpression = "!!document.querySelector('[data-uia=""modal-motion-container-DETAIL_MODAL""] [data-uia=""dropdown-toggle""]')"
$MenuFactsExpression = "JSON.stringify({expanded:!!document.querySelector('[data-uia=""dropdown-toggle""][aria-expanded=""true""]'),items:document.querySelectorAll('ul[data-uia=""dropdown-menu""] li[data-uia=""dropdown-menu-item""]').length})"

$HeaderFactsExpression = "JSON.stringify({links:document.querySelectorAll('[data-uia=""navigation""] a[data-uia^=""nav-""]').length,icon:!!document.querySelector('[data-uia=""navigation+actions+search+icon""]'),field:!!document.querySelector('input[data-uia=""navigation+actions+search+input""]')})"
# Built on the page, so the address stays out of this script's output.
$SearchUrlExpression = "location.origin+'/search?q=$ProbeLetter'"
$BrowseUrlExpression = "location.origin+'/browse'"

$CloseModalExpression = "(()=>{const b=document.querySelector('[data-uia=""previewModal-closebtn""]');if(b)b.click();return !!b;})()"

# Raw keys compare the very same active element and address on the page; only the verdict leaves it.
$PageSnapshotExpression = "(()=>{console.info.msActive=document.activeElement;console.info.msHref=location.href;return scrollY;})()"
$PageSnapshotSameExpression = "JSON.stringify({scrollY:scrollY,sameActive:document.activeElement===console.info.msActive,sameHref:location.href===console.info.msHref})"

# The middle of the ringed card, or of the first visible card of the first row that has one, in CSS pixels.
$MouseTargetTemplate = @'
(() => {
  const CARD = 'a[data-uia$="-card"]', ROW = '[data-uia^="carousel-row-section"]';
  const inX = (c) => { const b = c.getBoundingClientRect(); return b.width > 0 && b.left >= 0 && b.right <= innerWidth && b.top >= 0 && b.bottom <= innerHeight; };
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const ringed = [...document.querySelectorAll(CARD)].find((c) => c.style.getPropertyValue('box-shadow') === want);
  let card = ringed && inX(ringed) ? ringed : null;
  if (!card) { for (const row of document.querySelectorAll(ROW)) { card = [...row.querySelectorAll(CARD)].find(inX) || null; if (card) break; } }
  if (!card) return 'null';
  const b = card.getBoundingClientRect();
  return JSON.stringify({ x: (b.left + b.right) / 2, y: (b.top + b.bottom) / 2, dpr: devicePixelRatio });
})()
'@

# Step 11g2: only the computed style of the field, no value.
$FieldStyleExpression = "(()=>{const f=document.querySelector('input[data-uia=`"navigation+actions+search+input`"]');if(!f)return 'null';const c=getComputedStyle(f);return JSON.stringify({caret:c.caretColor,shadow:c.boxShadow,outline:c.outlineStyle});})()"

# The player for step 14: numbers and booleans only, so no title leaves the page. `rings` counts the outer ring, `insetRings` the
# inset one of the audio and subtitle panel (ticket 12.9), `panel` says whether the panel is in the DOM, and `panelRing` names the
# column of the inset ring, whether its item is the selected one and whether it is the last of its column (the walk of 14c turns there),
# never the language in its `data-uia`. `ringUia` is the `data-uia` of the one outer ring when it stands on a button of the control bar
# (`control-*`), and `barShown` says whether a control of the bar is shown (ticket 13.6). Ticket 13.7 adds the speed and the episode panel:
# `panelKind` names the panel in the DOM (`audio-subtitle`, `speed`, `episodes` or `null`), `panelRing` gets its `kind` and, for the speed
# panel, `active` (the ring is on the speed that is on) and, for the episode panel, `uia` (`episode-pane-back`, `episode-pane-item` or
# `season-pane-item-*`, never the id of a season) and `nowPlaying`; `seasonShown` and `episodeShown` say which of the two lists of the episode
# panel passes the driver's test (its middle in the rectangle of the root and not `visibility: hidden`), and `rate` is `video.playbackRate`.
# Ticket 13.8 adds the volume panel and the timeline: `panelKind` `volume` with `panelRing` `{ kind: 'volume', uia: 'scrubber' }`, `ringUia` `timeline`
# for the outer ring on the whole timeline, and `volume` and `muted` read from the video (numbers and booleans).
$WatchProbeTemplate = @'
(() => {
  const video = document.querySelector('video');
  const styled = [...document.querySelectorAll('[style*="box-shadow"]')];
  const ringsOf = (css) => {
    const probe = document.createElement('div');
    probe.style.setProperty('box-shadow', css);
    const want = probe.style.getPropertyValue('box-shadow');
    return styled.filter((c) => c.style.getPropertyValue('box-shadow') === want && c.style.getPropertyPriority('box-shadow') === 'important');
  };
  const outer = ringsOf('__RING__');
  const rings = outer.length;
  // The control bar of Netflix (ticket 13.6): the ring on one of its buttons names it (only a `control-*` data-uia, or the `timeline` of 13.8), and the bar is shown when a control of it is.
  const ringUia = outer.length === 1 && /^(control-|timeline$)/.test(outer[0].getAttribute('data-uia') || '') ? outer[0].getAttribute('data-uia') : null;
  const view = document.querySelector('[data-uia="watch-video"]');
  const barShown = !!view && [...view.querySelectorAll('[data-uia^="control-"]')].some((c) => { const r = c.getBoundingClientRect(); return c.isConnected && r.width > 0 && getComputedStyle(c).visibility !== 'hidden'; });
  const inset = ringsOf('__RING_INSET__');
  const item = inset.length === 1 ? inset[0] : null;
  const uia = item ? item.getAttribute('data-uia') || '' : '';
  const column = /^audio-item-/.test(uia) ? 'audio' : /^subtitle-item-/.test(uia) ? 'subtitle' : item ? 'other' : null;
  const items = column === 'audio' || column === 'subtitle' ? [...document.querySelectorAll(`[data-uia="selector-audio-subtitle"] li[data-uia^="${column}-item-"]`)] : [];
  const kindOf = (e) => e.closest('[data-uia="selector-audio-subtitle"]') ? 'audio-subtitle' : e.closest('[data-uia="watch-video-speed-controls"]') ? 'speed' : e.closest('[data-uia="selector-episode"]') ? 'episodes' : e.closest('[data-uia="watch-video-volume-content"]') ? 'volume' : null;
  const kind = item ? kindOf(item) : null;
  const panelRing = column === null ? null : {
    kind: kind,
    column: column,
    selected: /^(audio|subtitle)-item-selected-/.test(uia),
    last: items.length > 0 && items[items.length - 1] === item,
    active: kind === 'speed' ? uia === 'playback-speed-item-active' : null,
    uia: kind === 'episodes' ? uia.replace(/^season-pane-item-.*/, 'season-pane-item-*') : kind === 'volume' ? uia : null,
    nowPlaying: kind === 'episodes' ? !!item.querySelector('[data-uia="episode-pane-item-now-playing"]') : null
  };
  const panelKind = !view ? null : view.querySelector('[data-uia="selector-audio-subtitle"]') ? 'audio-subtitle' : view.querySelector('[data-uia="watch-video-speed-controls"]') ? 'speed' : view.querySelector('[data-uia="selector-episode"]') ? 'episodes' : view.querySelector('[data-uia="watch-video-volume-content"]') ? 'volume' : null;
  const episodeRoot = view ? view.querySelector('[data-uia="selector-episode"]') : null;
  const paneShown = (name) => {
    const pane = episodeRoot ? episodeRoot.querySelector(`[data-uia="${name}"]`) : null;
    if (!pane) return null;
    const box = episodeRoot.getBoundingClientRect();
    const r = pane.getBoundingClientRect();
    const x = (r.left + r.right) / 2;
    const y = (r.top + r.bottom) / 2;
    return x >= box.left && x <= box.right && y >= box.top && y <= box.bottom && getComputedStyle(pane).visibility !== 'hidden';
  };
  // DW-146: the state of the guard of $WatchPromptGuardTemplate rides on every read: `promptSeen` is the `data-uia` of the first button it saw, `nextSeen` and `nextMs` tell the next-episode button and the time since it showed.
  const g = console.info.msWatchPrompt || null;
  const nextAt = g && g.nextAt !== null ? g.nextAt : null;
  return JSON.stringify({ promptSeen: g && g.seenAt !== null ? g.uia : null, nextSeen: nextAt !== null, nextMs: nextAt !== null ? Math.round(performance.now() - nextAt) : null, seeking: video ? video.seeking : null, paused: video ? video.paused : null, t: video ? video.currentTime : null, rate: video ? video.playbackRate : null, volume: video ? video.volume : null, muted: video ? video.muted : null, readyState: video ? video.readyState : null, rings: rings, ringUia: ringUia, barShown: barShown, insetRings: inset.length, panel: !!document.querySelector('[data-uia="watch-video"] [data-uia="selector-audio-subtitle"]'), panelKind: panelKind, panelRing: panelRing, seasonShown: paneShown('season-pane'), episodeShown: paneShown('episode-pane'), keydown: console.info.msKeydown });
})()
'@

# Step 14, at each press: what the driver sees on /watch, with its rule for shown (in view and not `visibility: hidden`) and its
# selectors (`PROMPTS`, `CHROME` in web/page/drivers/netflix/watch-dom.ts): the player's buttons, the overlay outside `CHROME`, the
# shown controls inside it and the ring. `data-uia` of the buttons and numbers only, no text. `controlsInDom` is the driver's own test
# for hidden controls (no `control-*` in the view at all), which sends down through the wake of the player (ticket 12.9).
$WatchDomTemplate = @'
(() => {
  const PROMPTS = '[data-uia^="player-skip-"], [data-uia^="next-episode-seamless-button"]';
  const PANEL = '[data-uia="selector-audio-subtitle"]';
  // `PANELS` of the driver (tickets 13.7 and 13.8): the roots of the four panels of the bar, so their buttons are no overlay here either.
  const PANELS = `${PANEL}, [data-uia="selector-episode"], [data-uia="watch-video-speed-controls"], [data-uia="watch-video-volume-content"]`;
  const CHROME = `[data-uia^="control-"], [data-uia^="controls-"], [data-uia="timeline"], [data-uia="nfplayer-exit"], ${PROMPTS}, [data-uia="watch-credits-seamless-button"], ${PANELS}`;
  const wanted = ['__RING__', '__RING_INSET__'].map((css) => {
    const probe = document.createElement('div');
    probe.style.setProperty('box-shadow', css);
    return probe.style.getPropertyValue('box-shadow');
  });
  const ringed = [...document.querySelectorAll('[style*="box-shadow"]')].find((c) => wanted.includes(c.style.getPropertyValue('box-shadow')) && c.style.getPropertyPriority('box-shadow') === 'important');
  // A panel item's `data-uia` names its language, so the record keeps only its column and whether it is the selected one.
  const ringName = (e) => { const m = /^(audio|subtitle)-item(-selected)?-/.exec(e.getAttribute('data-uia') || ''); return m ? m[0] + '*' : uia(e); };
  const shown = (e) => { const r = e.getBoundingClientRect(); return e.isConnected && r.width > 0 && r.left >= 0 && r.right <= innerWidth && getComputedStyle(e).visibility !== 'hidden'; };
  const uia = (e) => e.getAttribute('data-uia') || e.localName;
  const view = document.querySelector('[data-uia="watch-video"]');
  const inView = view ? [...view.querySelectorAll(PROMPTS)] : [];
  const buttons = view ? [...view.querySelectorAll('button, [role="button"]')] : [];
  const video = document.querySelector('video');
  return JSON.stringify({
    t: video ? video.currentTime : null,
    paused: video ? video.paused : null,
    prompts: inView.map((e) => ({ uia: uia(e), shown: shown(e) })),
    overlay: buttons.filter((b) => b.closest(CHROME) === null && shown(b)).map(uia),
    controls: buttons.filter((b) => b.closest(CHROME) !== null && shown(b)).map(uia),
    controlsInDom: !!(view && view.querySelector('[data-uia^="control-"]')),
    panel: !!(view && view.querySelector(PANEL)),
    panels: view ? [...view.querySelectorAll(PANELS)].map(uia) : [],
    ring: ringed ? ringName(ringed) : null,
  });
})()
'@

# Step 14 (story 7.34): the guard of the player's buttons. A skip or next-episode button (`PROMPTS` of the driver) that shows in
# `watch-video` takes the ring and OK clicks it (R5), so the keys of step 14 no longer measure the pause and the skips; step 15
# checks that branch. The interval notes the first button shown, with the rule for shown of $WatchDomTemplate, and the capture on
# `window` stops every click on such a button and notes a shown one, so the account does not skip its intro: a press can show the button and
# click it between two reads of this script (S3, run 1: 0.4 s). The state lives on the wrapper of console.info and holds a time, a
# position, a count and the data-uia of the button. Evaluating it again replaces the guard of before, with a fresh state.
# The same capture stops every click on an item of the audio and subtitle panel and counts it in `panelStopped` (ticket 12.9): a
# live run never changes the account's audio or subtitles, so step 14 only opens and closes the panel. A click on `control-next` is stopped and counted in `nextStopped` too (ticket 13.6).
# Ticket 13.7: a click on a speed (`playback-speed-item*`) and the `pointerdown`, `mousedown` and `click` on an item of the episode panel
# (`episode-pane-back`, `episode-pane-item`, `season-pane-item-*`) are stopped and counted in `panelStopped` too: the speed of the account would
# change, and an episode would start. The step never presses OK in either panel; the guard is the second lock.
# Ticket 13.8: a click on `control-volume-*` (it toggles the mute: `volumeStopped`) and the `pointerdown`, `mousedown` and `click` in the `timeline`
# (the timeline takes keys only: `timelineStopped`) are stopped and counted too. The press on the slider of the volume panel is the product's own
# step and is not stopped: the step restores the volume of the account itself.
$WatchPromptGuardTemplate = @'
(() => {
  const f = console.info;
  const PROMPTS = '[data-uia^="player-skip-"], [data-uia^="next-episode-seamless-button"]';
  if (f.msWatchPromptTimer) clearInterval(f.msWatchPromptTimer);
  if (f.msWatchPromptClick) window.removeEventListener('click', f.msWatchPromptClick, true);
  if (f.msWatchPromptDown) for (const type of ['pointerdown', 'mousedown']) window.removeEventListener(type, f.msWatchPromptDown, true);
  const s = { seenAt: null, uia: null, t: null, nextAt: null, nextT: null, stopped: 0, panelStopped: 0, nextStopped: 0, volumeStopped: 0, timelineStopped: 0 };
  f.msWatchPrompt = s;
  const shown = (e) => { const r = e.getBoundingClientRect(); return e.isConnected && r.width > 0 && r.left >= 0 && r.right <= innerWidth && getComputedStyle(e).visibility !== 'hidden'; };
  // `nextAt` and `nextT` note the first next-episode button, also after a skip button took `seenAt` (DW-146): its countdown is 5-10 s.
  const note = (button) => {
    const video = document.querySelector('video');
    if (s.nextAt === null && button.getAttribute('data-uia').startsWith('next-episode-seamless-button')) { s.nextAt = performance.now(); s.nextT = video ? video.currentTime : null; }
    if (s.seenAt !== null) return;
    s.seenAt = performance.now();
    s.uia = button.getAttribute('data-uia');
    s.t = video ? video.currentTime : null;
  };
  f.msWatchPromptTimer = setInterval(() => {
    const view = document.querySelector('[data-uia="watch-video"]');
    if (view) for (const button of view.querySelectorAll(PROMPTS)) if (shown(button)) note(button);
  }, 50);
  f.msWatchPromptClick = (e) => {
    // Ticket 12.9: a click on an item of the audio and subtitle panel would change the real account's choice, so it is stopped and counted.
    const item = e.target && e.target.closest ? e.target.closest('[data-uia="selector-audio-subtitle"] li, [data-uia^="playback-speed-item"], [data-uia="selector-episode"] [data-uia="episode-pane-back"], [data-uia="selector-episode"] [data-uia="episode-pane-item"], [data-uia="selector-episode"] [data-uia^="season-pane-item-"]') : null;
    if (item) {
      e.preventDefault();
      e.stopImmediatePropagation();
      s.panelStopped++;
      return;
    }
    // Ticket 13.6: OK on the next-episode control of the bar would start another episode on the real account, so a click on it is stopped and counted.
    const next = e.target && e.target.closest ? e.target.closest('[data-uia="control-next"]') : null;
    if (next) {
      e.preventDefault();
      e.stopImmediatePropagation();
      s.nextStopped++;
      return;
    }
    // Ticket 13.8: a click on the volume button would toggle the mute, and one in the timeline would seek by the pointer; neither is the driver's way.
    const volume = e.target && e.target.closest ? e.target.closest('[data-uia^="control-volume-"]') : null;
    if (volume) {
      e.preventDefault();
      e.stopImmediatePropagation();
      s.volumeStopped++;
      return;
    }
    const timeline = e.target && e.target.closest ? e.target.closest('[data-uia="timeline"]') : null;
    if (timeline) {
      e.preventDefault();
      e.stopImmediatePropagation();
      s.timelineStopped++;
      return;
    }
    const hit = e.target && e.target.closest ? e.target.closest(PROMPTS) : null;
    if (!hit) return;
    e.preventDefault();
    e.stopImmediatePropagation();
    // A click on a button the product may not ring (out of view, hidden) is stopped but not noted: the press then misses its
    // trusted key, a problem of the product rather than "not applicable".
    if (shown(hit)) note(hit);
    s.stopped++;
  };
  window.addEventListener('click', f.msWatchPromptClick, true);
  // Ticket 13.7: the items of the episode panel only know the pointer going down, so that is stopped too, before the page reads it.
  f.msWatchPromptDown = (e) => {
    const timeline = e.target && e.target.closest ? e.target.closest('[data-uia="timeline"]') : null;
    if (timeline) {
      e.preventDefault();
      e.stopImmediatePropagation();
      s.timelineStopped++;
      return;
    }
    const item = e.target && e.target.closest ? e.target.closest('[data-uia="selector-episode"] [data-uia="episode-pane-back"], [data-uia="selector-episode"] [data-uia="episode-pane-item"], [data-uia="selector-episode"] [data-uia^="season-pane-item-"]') : null;
    if (!item) return;
    e.preventDefault();
    e.stopImmediatePropagation();
    s.panelStopped++;
  };
  for (const type of ['pointerdown', 'mousedown']) window.addEventListener(type, f.msWatchPromptDown, true);
  return true;
})()
'@
# null on a document without the guard: a new one came after it went in.
$WatchPromptStateExpression = @'
JSON.stringify(console.info.msWatchPrompt || null)
'@

# Step 15, on the page, because a key press, a log read and a screenshot of this script can take a large part of the 4 s of the
# next-episode button. The state lives on the wrapper of console.info, so the check adds no key to window, and it holds numbers,
# booleans and the data-uia of the buttons. It uses the product's rule for visible, so it sees the moment the product can. `before`
# is the last box with no ring, also of the button still hidden: a tick of the product can come between two ticks of this one.
# `clicks` counts every click on the group, so an automatic click shows up. Only with __GUARDED__ true: the capture stops the click,
# and the timer ends the button at 3.5 s through the credits or, without them, with a seek back to __SEEK_MS__.
$PromptWatchTemplate = @'
(() => {
  const f = console.info;
  if (f.msPromptTimer) clearInterval(f.msPromptTimer);
  const selector = '__SELECTOR__';
  const guarded = __GUARDED__;
  const deadlineMs = 3500;
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const ringed = (e) => e.style.getPropertyValue('box-shadow') === want && e.style.getPropertyPriority('box-shadow') === 'important';
  const box = (e) => { const r = e.getBoundingClientRect(); return { x: r.left, y: r.top, w: r.width, h: r.height }; };
  const shown = (e) => { const r = e.getBoundingClientRect(); return r.width > 0 && r.left >= 0 && r.right <= innerWidth && getComputedStyle(e).visibility !== 'hidden'; };
  const buttons = () => { const view = document.querySelector('[data-uia="watch-video"]'); return view ? [...view.querySelectorAll(selector)] : []; };
  const s = { seenAt: null, uia: null, ringAt: null, ringMs: null, before: null, after: null, clicks: 0, intercepted: 0, interceptedUia: null, creditsAt: null, creditsMs: null, creditsAuto: false, seekAuto: false };
  f.msPrompt = s;
  let since = null;
  let lastCredits = -1000;
  f.msCredits = (auto) => {
    const now = performance.now();
    if (now - lastCredits < 1000) return true;
    const credits = document.querySelector('[data-uia="watch-credits-seamless-button"]');
    if (!credits) return false;
    lastCredits = now;
    if (s.creditsAt === null) { s.creditsAt = now; s.creditsMs = s.seenAt === null ? null : now - s.seenAt; s.creditsAuto = !!auto; }
    credits.click();
    return true;
  };
  const seekBack = () => {
    const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer;
    const ids = v.getAllPlayerSessionIds();
    v.getVideoPlayerBySessionId(ids.find((i) => i.indexOf('watch') === 0) || ids[0]).seek(__SEEK_MS__);
  };
  f.msPromptTimer = setInterval(() => {
    const all = buttons();
    const button = all.find(shown);
    const now = performance.now();
    if (!button) {
      since = null;
      if (s.ringAt === null && all[0] && all[0].getBoundingClientRect().width > 0) s.before = box(all[0]);
      return;
    }
    if (since === null) since = now;
    if (s.seenAt === null) { s.seenAt = now; s.uia = button.getAttribute('data-uia'); }
    if (s.ringAt === null) {
      if (ringed(button)) { s.ringAt = now; s.ringMs = now - s.seenAt; s.after = box(button); } else s.before = box(button);
    }
    if (guarded && now - since >= deadlineMs && !f.msCredits(true)) {
      try { seekBack(); s.seekAuto = true; since = now; } catch (e) { s.seekAuto = false; }
    }
  }, 40);
  f.msPromptNow = () => {
    const rings = [...document.querySelectorAll('[style*="box-shadow"]')].filter(ringed);
    return { now: performance.now(), visible: buttons().some(shown), inDom: buttons().length, rings: rings.length, ringUia: rings.length === 1 ? rings[0].getAttribute('data-uia') : null };
  };
  if (!f.msPromptClicks) {
    f.msPromptClicks = (e) => {
      const hit = e.target && e.target.closest ? e.target.closest(f.msPromptSelector) : null;
      if (!hit) return;
      f.msPrompt.clicks++;
      if (!f.msPromptGuarded) return;
      e.preventDefault();
      e.stopImmediatePropagation();
      f.msPrompt.intercepted++;
      f.msPrompt.interceptedUia = hit.getAttribute('data-uia');
    };
    window.addEventListener('click', f.msPromptClicks, true);
  }
  f.msPromptSelector = selector;
  f.msPromptGuarded = guarded;
  return true;
})()
'@
$PromptStateExpression = 'JSON.stringify(console.info.msPrompt?Object.assign({},console.info.msPrompt,console.info.msPromptNow()):null)'
$SeriesControlsExpression = @'
[...document.querySelectorAll('[data-uia="control-episodes"], [data-uia="control-next"]')].some((e) => { const r = e.getBoundingClientRect(); return r.width > 0 && getComputedStyle(e).visibility !== 'hidden'; })
'@
$PlayerApiExpression = @'
(() => { try { const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer; return v.getAllPlayerSessionIds().length > 0; } catch (e) { return false; } })()
'@
# The probe's own, never the product's: the undocumented player API, as in tools/pause-measure.ps1, in milliseconds.
$PlayerSeekTemplate = @'
(() => { try { const v = window.netflix.appContext.state.playerApp.getAPI().videoPlayer; const ids = v.getAllPlayerSessionIds(); v.getVideoPlayerBySessionId(ids.find((i) => i.indexOf('watch') === 0) || ids[0]).seek(__MS__); return true; } catch (e) { return false; } })()
'@
$EpisodeNumberExpression = "(location.pathname.match(/\/watch\/(\d+)/)||[])[1]||''"
$VideoDurationExpression = "(()=>{const v=document.querySelector('video');return v?v.duration:null;})()"
$ProgressCardJbvExpression = "(()=>{const a=document.querySelector('a[data-uia=""progress-card""]');return a?new URL(a.href).searchParams.get('jbv'):null;})()"

# The ringed card's jbv, apart from the state, because the state goes to the evidence and this number names a title: compare only.
$RingedJbvTemplate = @'
(() => {
  const probe = document.createElement('div');
  probe.style.setProperty('box-shadow', '__RING__');
  const want = probe.style.getPropertyValue('box-shadow');
  const el = [...document.querySelectorAll('a[data-uia$="-card"]')].find((c) => c.style.getPropertyValue('box-shadow') === want);
  return el ? new URL(el.href).searchParams.get('jbv') : null;
})()
'@
$OpenedJbvExpression = "new URLSearchParams(location.search).get('jbv')"
