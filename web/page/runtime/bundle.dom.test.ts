// Artefakt AD-6 na DOM: prawdziwy build esbuild wykonany w oknie jsdom z fixture'em Netflixa, jak robi to host
// (BrowserLaunch.BuildInitScript). Plik jest poza `tsc` (tsconfig.json: exclude), bo potrzebuje API Node i `jsdom` bez typów.
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { JSDOM } from 'jsdom';
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import { playingModel } from '../drivers/netflix/player-model.fixture';

const script = fileURLToPath(new URL('../../scripts/build-page.mjs', import.meta.url));
const fixturePath = fileURLToPath(new URL('../drivers/netflix/fixtures/browse.html', import.meta.url));
const gateFixturePath = fileURLToPath(new URL('../drivers/netflix/fixtures/profiles.html', import.meta.url));
const watchFixturePath = fileURLToPath(new URL('../drivers/netflix/fixtures/watch.html', import.meta.url));
// Wyrażenie hosta dla `id: t-1`, `key: up`; ten sam plik czyta BrowserHostTests.Transport.cs.
const expressionPath = fileURLToPath(new URL('../../../tools/fixtures/page-deliver-expression.txt', import.meta.url));

let dir = '';
let bundle = '';
let html = '';
let gateHtml = '';
let watchHtml = '';
let upExpression = '';

beforeAll(() => {
  dir = mkdtempSync(join(tmpdir(), 'ms-page-bundle-dom-'));
  const outfile = join(dir, 'runtime.js');
  execFileSync(process.execPath, [script, '--outfile', outfile], { stdio: 'pipe' });
  bundle = readFileSync(outfile, 'utf8');
  html = readFileSync(fixturePath, 'utf8');
  gateHtml = readFileSync(gateFixturePath, 'utf8');
  watchHtml = readFileSync(watchFixturePath, 'utf8');
  upExpression = readFileSync(expressionPath, 'utf8').trim();
}, 60_000);

afterAll(() => {
  if (dir) rmSync(dir, { recursive: true, force: true });
});

const config = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

function initScript(file: string, overrides: object = {}): string {
  return `(function (__msPageConfig) {\n${file}\n})(${JSON.stringify({ ...config, ...overrides })});`;
}

// Te same znaki co w pliku wyrażenia: cudzysłowy JSON jako \u0022, żeby wyrażenie było literałem JS.
function expressionFor(id: string, key: string): string {
  return upExpression.replace('t-1', id).replace('\\u0022up\\u0022', `\\u0022${key}\\u0022`);
}

// Wyrażenie hosta dla `back`: ten sam kształt, a `payload` to `null`.
function backExpressionFor(id: string): string {
  return upExpression
    .replace('t-1', id)
    .replace('\\u0022action\\u0022', '\\u0022back\\u0022')
    .replace('{\\u0022key\\u0022:\\u0022up\\u0022,\\u0022repeat\\u0022:false}', 'null');
}

// The host's expression for `osk`.
function oskExpression(id: string, active: boolean): string {
  return upExpression
    .replace('t-1', id)
    .replace('\\u0022action\\u0022', '\\u0022osk\\u0022')
    .replace('{\\u0022key\\u0022:\\u0022up\\u0022,\\u0022repeat\\u0022:false}', `{\\u0022active\\u0022:${active}}`);
}

// The measured player model for `/watch/1`: the entry and the `watch…` session that plays it (ticket 12.4).
const filmModel = () => playingModel('1', { type: 'movie', title: 'Film', id: 1 }, 1);

const windows: Array<{ close(): void }> = [];

afterEach(() => {
  // Okno jsdom trzyma własne timery obserwatora ekranów.
  for (const win of windows.splice(0)) win.close();
});

function loadPage(page: string = html, url = 'https://www.netflix.com/browse') {
  const dom = new JSDOM(page, { url, runScripts: 'outside-only' });
  const win = dom.window;
  windows.push(win);
  win.innerWidth = 1920;
  const info: string[] = [];
  win.console.info = (message: string) => info.push(message);
  const sent: Array<{ type: string; id: unknown; payload: unknown }> = [];
  win.__msBridge = (json: string) => sent.push(JSON.parse(json));

  for (const row of win.document.querySelectorAll('section')) {
    [...row.querySelectorAll('a')].forEach((card: { getBoundingClientRect: unknown; scrollIntoView: unknown }, index: number) => {
      const left = 60 + index * 256;
      card.getBoundingClientRect = () => ({ left, right: left + 248, width: 248 });
      card.scrollIntoView = () => {};
    });
  }

  const cards = [...win.document.querySelectorAll('a[data-uia$="-card"]')] as Array<HTMLElement & { clicks?: number }>;
  for (const card of cards) {
    card.addEventListener('click', (event: Event) => {
      event.preventDefault();
      card.clicks = (card.clicks ?? 0) + 1;
    });
  }

  const ringed = () => cards.filter((card) => card.style.getPropertyValue('box-shadow') !== '');
  return { win, cards, ringed, info, sent };
}

describe('page bundle na oknie jsdom z fixture’em', () => {
  it('ring po up z wyrażenia hosta, ruch po right, klik po ok, bez nowych kluczy window', () => {
    const { win, cards, ringed, info } = loadPage();

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();

    expect(win.eval(upExpression)).toBe('handled');
    expect(ringed()).toEqual([cards[0]]);

    expect(win.eval(expressionFor('t-2', 'right'))).toBe('handled');
    expect(ringed()).toEqual([cards[1]]);
    expect(cards[0]!.style.getPropertyValue('box-shadow')).toBe('');

    expect(win.eval(expressionFor('t-3', 'ok'))).toBe('handled');
    expect(cards.map((card) => card.clicks ?? 0)).toEqual(cards.map((_, index) => (index === 1 ? 1 : 0)));

    expect(info).toEqual([]);
    expect(Object.keys(win).sort()).toEqual(keys);
    expect(keys).not.toContain('__msDeliver');
  });

  it('down idzie do sąsiedniego rzędu, a surowa strzałka nie ma skutku i strona jej nie widzi, bez nowych kluczy window', () => {
    const { win, ringed, cards } = loadPage();

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();

    expect(win.eval(expressionFor('d-1', 'down'))).toBe('handled');
    expect(ringed()).toEqual([cards[0]]);
    expect(win.eval(expressionFor('d-2', 'down'))).toBe('handled');
    // Dwie karty pierwszego rzędu, a sąsiedni zaczyna się na trzeciej.
    expect(ringed()).toEqual([cards[2]]);

    const seen: string[] = [];
    win.addEventListener('keydown', () => seen.push('window'), true);
    win.document.body.addEventListener('keydown', () => seen.push('body'));
    const raw = new win.KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true });
    win.document.body.dispatchEvent(raw);

    expect(raw.defaultPrevented).toBe(true);
    expect(seen).toEqual([]);
    expect(ringed()).toEqual([cards[2]]);
    expect(Object.keys(win).sort()).toEqual(keys);
  });

  it('ring na polu wyszukiwania nie daje focusin, a OK daje jeden, bez nowych kluczy window', () => {
    const { win, ringed } = loadPage();
    const doc = win.document;
    const icon = doc.querySelector('[data-uia="navigation+actions+search+icon"]');
    const field = doc.querySelector('[data-uia="navigation+actions+search+input"]');
    const place = (element: { getBoundingClientRect: unknown; scrollIntoView: unknown }, left: number, width: number) => {
      element.getBoundingClientRect = () => ({ left, right: left + width, width, top: 20 });
      element.scrollIntoView = () => {};
    };
    [...doc.querySelectorAll('a[data-uia^="nav-"]')].forEach((link: never, index: number) => place(link, 160 + index * 116, 115));
    place(icon, 1579, 40);
    place(field, 1219, 400);
    field.style.visibility = 'hidden';
    // Netflix tu nie daje fokusu, więc jedyny `focusin` pochodzi od OK na polu.
    icon.addEventListener('click', () => {
      icon.style.visibility = 'hidden';
      field.style.visibility = 'visible';
    });
    let focusins = 0;
    doc.addEventListener('focusin', () => focusins++);
    const ring = () => ringed().concat([...doc.querySelectorAll('[data-uia^="nav"]')].filter((element: HTMLElement) => element.style.getPropertyValue('box-shadow') !== ''));

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();

    const send = (id: string, key: string) => expect(win.eval(expressionFor(id, key))).toBe('handled');
    send('f-1', 'down');
    send('f-2', 'up');
    for (let i = 0; i < 8; i++) send(`f-r${i}`, 'right');
    expect(ring()).toEqual([icon]);
    expect(focusins).toBe(0);

    send('f-3', 'ok');
    expect(ring()).toEqual([field]);
    expect(focusins).toBe(0);
    expect(doc.activeElement).toBe(doc.body);

    send('f-4', 'ok');
    expect(ring()).toEqual([field]);
    expect(focusins).toBe(1);
    expect(doc.activeElement).toBe(field);
    expect(Object.keys(win).sort()).toEqual(keys);
  });

  it('`focusin` pola daje `textFocus` bez treści, `osk` z wyrażenia hosta zawiesza ring i nadaje styl, bez nowych kluczy window', async () => {
    const { win, sent, ringed, cards } = loadPage();
    const field = win.document.querySelector('[data-uia="navigation+actions+search+input"]');
    field.value = 'tajne wyszukiwanie';

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();
    await vi.waitFor(() => expect(sent.at(-1)!.type).toBe('screen'), { timeout: 2000, interval: 20 });

    field.focus();
    expect(sent.at(-1)).toEqual({ v: 1, type: 'textFocus', id: null, payload: { active: true } });

    expect(win.eval(oskExpression('o-1', true))).toBe('handled');
    expect(win.document.activeElement).toBe(field);
    expect(field.style.getPropertyValue('caret-color')).not.toBe('');
    expect(field.style.getPropertyValue('box-shadow')).toContain('inset');
    expect(win.eval(expressionFor('o-2', 'nope'))).toBe('error');
    expect(ringed()).toEqual([]);

    field.style.visibility = 'visible';
    expect(win.eval(oskExpression('o-3', false))).toBe('handled');
    expect(field.style.getPropertyValue('caret-color')).toBe('');
    expect(win.document.activeElement).toBe(win.document.body);
    expect(sent.at(-1)).toEqual({ v: 1, type: 'textFocus', id: null, payload: { active: false } });
    // `browse` nie ma `gallery`, więc ring idzie zwykłymi rzędami na pierwszą kartę.
    expect(ringed()).toEqual([cards[0]]);

    expect(JSON.stringify(sent)).not.toContain('tajne');
    expect(Object.keys(win).sort()).toEqual(keys);
  });

  // Ticket 2.13: a website tile gets no `osk` (AD-31), so the style of a field in a shadow root is proven on PageRuntime.
  it('a service without a driver: `osk` from the host expression styles a field in a shadow root and removes the style', () => {
    const { win, sent } = loadPage();
    win.eval(initScript(bundle, { service: 'browserhost-sample' }));
    const host = win.document.createElement('div');
    win.document.body.append(host);
    const root = host.attachShadow({ mode: 'open' });
    root.innerHTML = '<input type="text" style="box-shadow: 1px 1px red"><button>b</button>';
    const field = root.querySelector('input') as HTMLInputElement;
    const textFocus = () => sent.filter((message) => message.type === 'textFocus').map((message) => (message.payload as { active: boolean }).active);
    const styles = () => ['caret-color', 'box-shadow', 'outline-style'].map((name) => field.style.getPropertyValue(name));

    field.focus();
    expect(textFocus()).toEqual([true]);
    expect(win.eval(oskExpression('s-1', true))).toBe('handled');
    expect(styles()).toEqual([expect.not.stringMatching(/^$/), expect.stringContaining('inset'), 'none']);

    root.querySelector('button')!.focus();
    expect(styles()).toEqual(['', '1px 1px red', '']);
    expect(textFocus()).toEqual([true, false]);

    field.focus();
    expect(styles()[2]).toBe('none');
    expect(win.eval(oskExpression('s-2', false))).toBe('handled');
    expect(styles()).toEqual(['', '1px 1px red', '']);
  });

  it.each(['mousemove', 'mousedown', 'click', 'wheel'])('mysz nie jest połykana: %s dochodzi do strony, defaultPrevented false', (type) => {
    const { win } = loadPage();

    win.eval(initScript(bundle));
    let seen = 0;
    win.document.body.addEventListener(type, () => seen++);
    // Karta bez `href` i bez listenera atrapy: bez nawigacji jsdom po kliku.
    const card = win.document.createElement('a');
    card.setAttribute('data-uia', 'standard-card');
    win.document.querySelector('section').append(card);
    const event = new win.MouseEvent(type, { bubbles: true, cancelable: true, screenX: 5, screenY: 5 });
    card.dispatchEvent(event);

    expect(seen).toBe(1);
    expect(event.defaultPrevented).toBe(false);
  });

  it('usługa bez drivera: surowy klawisz przechodzi, action loguje', () => {
    const { win, info } = loadPage();

    win.eval(initScript(bundle, { service: 'browserhost-sample' }));
    const seen: string[] = [];
    win.addEventListener('keydown', () => seen.push('window'), true);
    const raw = new win.KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true });
    win.document.body.dispatchEvent(raw);

    expect(raw.defaultPrevented).toBe(false);
    expect(seen).toEqual(['window']);
    expect(win.eval(upExpression)).toBe('handled');
    expect(info).toEqual(['[MediaStation] action up']);
  });

  it('start bez akcji nie dotyka strony', () => {
    const { win, ringed } = loadPage();
    const before = win.document.documentElement.outerHTML;

    win.eval(initScript(bundle));

    expect(ringed()).toEqual([]);
    expect(win.document.documentElement.outerHTML).toBe(before);
  });

  it('po starcie idzie hello i browse, a mutacja fixture’a daje screen modal przez binding, bez nowych kluczy window', async () => {
    const { win, sent } = loadPage();

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();

    await vi.waitFor(() => expect(sent).toHaveLength(2), { timeout: 2000, interval: 20 });
    expect(sent[0]!.type).toBe('hello');
    expect(sent[1]).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'browse', root: true } });

    const modal = win.document.createElement('div');
    modal.setAttribute('data-uia', 'modal-motion-container-DETAIL_MODAL');
    win.document.body.append(modal);

    await vi.waitFor(() => expect(sent).toHaveLength(3), { timeout: 2000, interval: 20 });
    expect(sent[2]).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'modal', root: false } });

    expect(Object.keys(win).sort()).toEqual(keys);
    expect(keys).not.toContain('__msDeliver');
  });

  it('usługa bez drivera na tym samym fixture’ze nie wysyła screen', async () => {
    const { win, sent } = loadPage();

    win.eval(initScript(bundle, { service: 'browserhost-sample' }));
    win.document.body.append(win.document.createElement('div'));
    await new Promise((resolve) => setTimeout(resolve, 300));

    expect(sent.map((message) => message.type)).toEqual(['hello']);
  });

  it('bramka profili: ring na zapamiętanym bez klawisza i bez kliku, OK klika i zapisuje, bez nowych węzłów i kluczy window', async () => {
    const { win, sent } = loadPage(gateHtml);
    const doc = win.document;
    const tiles = [...doc.querySelectorAll('button[data-uia^="profile-selector+tile-"]')] as HTMLElement[];
    // Fixture ma pusty sufiks, bo strażnik zakazuje identyfikatora w fixture'ach.
    tiles.forEach((tile, index) => {
      tile.setAttribute('data-uia', `profile-selector+tile-${index}`);
      tile.getBoundingClientRect = () => ({ left: 534 + index * 168, right: 694 + index * 168, width: 160, top: 660 }) as DOMRect;
      tile.scrollIntoView = () => {};
    });
    win.localStorage.setItem('ms-netflix-last-profile', 'profile-selector+tile-2');
    const clicks: unknown[] = [];
    doc.addEventListener('click', (event: Event) => clicks.push(event.target));
    const nodes = doc.querySelectorAll('*').length;

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();

    await vi.waitFor(() => expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'profiles', root: true } }), { timeout: 2000, interval: 20 });
    const ring = () => tiles.filter((tile) => tile.style.getPropertyValue('box-shadow') !== '');
    expect(ring()).toEqual([tiles[2]]);
    expect(clicks).toEqual([]);

    expect(win.eval(expressionFor('g-1', 'left'))).toBe('handled');
    expect(ring()).toEqual([tiles[1]]);
    expect(clicks).toEqual([]);

    expect(win.eval(expressionFor('g-2', 'ok'))).toBe('handled');
    expect(clicks).toEqual([tiles[1]]);
    expect(win.localStorage.getItem('ms-netflix-last-profile')).toBe('profile-selector+tile-1');
    expect(JSON.stringify(sent)).not.toContain('profile-selector+tile-');
    expect(doc.querySelectorAll('*').length).toBe(nodes);
    expect(Object.keys(win).sort()).toEqual(keys);
  });

  it('`back` z wyrażenia hosta na `browse`: `backResult {handled:false}` z tym samym `id`, bez kliku i bez nowych kluczy window', async () => {
    const { win, cards, sent } = loadPage();

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();
    await vi.waitFor(() => expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'browse', root: true } }), { timeout: 2000, interval: 20 });

    expect(win.eval(backExpressionFor('h-b1'))).toBe('handled');

    expect(sent.at(-1)).toEqual({ v: 1, type: 'backResult', id: 'h-b1', payload: { handled: false } });
    expect(cards.map((card) => card.clicks ?? 0)).toEqual(cards.map(() => 0));
    expect(Object.keys(win).sort()).toEqual(keys);
  });

  it('`back` przy otwartym modalu: klik zamknięcia i `backResult {handled:true}`', async () => {
    const { win, sent } = loadPage();
    const modal = win.document.createElement('div');
    modal.setAttribute('data-uia', 'modal-motion-container-DETAIL_MODAL');
    const close = win.document.createElement('button');
    close.setAttribute('data-uia', 'previewModal-closebtn');
    modal.append(close);
    win.document.body.append(modal);
    let closes = 0;
    close.addEventListener('click', () => closes++);

    win.eval(initScript(bundle));

    expect(win.eval(backExpressionFor('h-b2'))).toBe('handled');

    expect(closes).toBe(1);
    expect(sent.at(-1)).toEqual({ v: 1, type: 'backResult', id: 'h-b2', payload: { handled: true } });
  });

  it('`back` w usłudze bez drivera: wpis w konsoli i `backResult {handled:false}`', () => {
    const { win, info, sent } = loadPage();

    win.eval(initScript(bundle, { service: 'browserhost-sample' }));

    expect(win.eval(backExpressionFor('h-b3'))).toBe('handled');

    expect(info).toEqual(['[MediaStation] back']);
    expect(sent.at(-1)).toEqual({ v: 1, type: 'backResult', id: 'h-b3', payload: { handled: false } });
  });

  it('`action` z wyrażenia hosta na `watch`: `trustedKey` przez binding z `id: null`, góra nic, dół pokazuje pasek z ringiem bez kliku, bez nowych kluczy window', async () => {
    const { win, sent } = loadPage(watchHtml, 'https://www.netflix.com/watch/1');
    const clicks: unknown[] = [];
    win.document.addEventListener('click', (event: Event) => clicks.push(event.target));

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();
    await vi.waitFor(() => expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } }), { timeout: 2000, interval: 20 });
    const trusted = () => sent.filter((message) => message.type === 'trustedKey');
    // jsdom daje `paused: true`, a OK → `Space` dotyczy grającego wideo.
    Object.defineProperty(win.document.querySelector('video'), 'paused', { configurable: true, value: false });

    expect(win.eval(expressionFor('w-1', 'ok'))).toBe('handled');
    expect(win.eval(expressionFor('w-2', 'left'))).toBe('handled');
    expect(win.eval(expressionFor('w-3', 'right'))).toBe('handled');
    expect(win.eval(expressionFor('w-4', 'up'))).toBe('handled');
    expect(win.eval(expressionFor('w-5', 'down'))).toBe('handled');

    expect(trusted()).toEqual([
      { v: 1, type: 'trustedKey', id: null, payload: { key: 'Space' } },
      { v: 1, type: 'trustedKey', id: null, payload: { key: 'ArrowLeft' } },
      { v: 1, type: 'trustedKey', id: null, payload: { key: 'ArrowRight' } },
    ]);
    // W1 (ticket 13.6): ↓ shows the control bar with a ring on play/pause, without a click and without a trusted key.
    expect(clicks).toEqual([]);
    expect(sent.filter((message) => message.type === 'actionResult').map((message) => (message.payload as { target: string }).target)).toEqual(['player', 'player', 'player', 'none', 'ring']);
    expect(Object.keys(win).sort()).toEqual(keys);
  });

  it('`pause` i OK z wyrażenia hosta na `watch`: `pauseResult` z tym samym `id`, `play()` bez `trustedKey` i bez nowych kluczy window', async () => {
    const { win, sent } = loadPage(watchHtml, 'https://www.netflix.com/watch/1');

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();
    await vi.waitFor(() => expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'watch', root: false } }), { timeout: 2000, interval: 20 });
    const video = win.document.querySelector('video')!;
    const play = vi.fn(async () => {});
    video.play = play;
    const pause = JSON.stringify({ v: 1, type: 'pause', id: 'p-1', payload: null });
    const expression = `(()=>{const d={json:${JSON.stringify(pause)},result:null};window.dispatchEvent(new CustomEvent('__msDeliver',{detail:d}));return d.result;})()`;

    expect(win.eval(expression)).toBe('handled');
    expect(sent.filter((message) => message.type === 'pauseResult')).toEqual([{ v: 1, type: 'pauseResult', id: 'p-1', payload: { paused: true, position: 0 } }]);

    expect(win.eval(expressionFor('w-1', 'ok'))).toBe('handled');
    expect(play).toHaveBeenCalledTimes(1);
    expect(sent.filter((message) => message.type === 'trustedKey')).toEqual([]);
    expect(Object.keys(win).sort()).toEqual(keys);
  });

  it('`playback` z prawdziwego bundla: `/watch/1` bez metadanych nie daje faktu, a po pojawieniu się modelu fakt idzie przez binding, bez nowych kluczy window', async () => {
    const { win, sent } = loadPage(watchHtml, 'https://www.netflix.com/watch/1');

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();
    await new Promise((resolve) => setTimeout(resolve, 1200));
    expect(sent.filter((message) => message.type === 'playback')).toEqual([]);
    expect(sent.map((message) => message.type)).toEqual(['hello', 'screen']);

    (win as unknown as Record<string, unknown>).netflix = filmModel();
    Object.defineProperty(win.document.querySelector('video'), 'readyState', { value: 4 });

    await vi.waitFor(() => expect(sent.at(-1)!.type).toBe('playback'), { timeout: 3000, interval: 20 });
    expect(sent.at(-1)).toStrictEqual({
      v: 1,
      type: 'playback',
      id: null,
      payload: { state: 'paused', position: 0, duration: 0, title: 'Film', kind: 'film', videoId: '1', seriesId: null, season: null, episode: null, lastInSeason: null },
    });
    expect(Object.keys(win).filter((key) => key !== 'netflix').sort()).toEqual(keys);
  });

  it('`media` z prawdziwego bundla: łatka przed stroną zna system kluczy `<video>`, a fakt idzie przez binding, bez nowych kluczy window', async () => {
    const { win, sent } = loadPage(watchHtml, 'https://www.netflix.com/watch/1');
    const w = win as unknown as Record<string, unknown>;
    const mediaKeys = {};
    class FakeAccess {
      get keySystem() {
        return 'com.microsoft.playready.recommendation';
      }

      createMediaKeys() {
        return Promise.resolve(mediaKeys);
      }
    }
    w.MediaKeySystemAccess = FakeAccess;
    const original = FakeAccess.prototype.createMediaKeys;

    win.eval(initScript(bundle));
    const keys = Object.keys(win).sort();
    expect(FakeAccess.prototype.createMediaKeys).not.toBe(original);

    // Strona tworzy klucze, podpina je pod `<video>`, a driver poznaje tytuł.
    const created = await (new FakeAccess().createMediaKeys() as Promise<object>);
    expect(created).toBe(mediaKeys);
    const video = win.document.querySelector('video');
    Object.defineProperty(video, 'mediaKeys', { value: mediaKeys });
    Object.defineProperty(video, 'videoHeight', { value: 1080 });
    Object.defineProperty(video, 'videoWidth', { value: 1920 });
    w.netflix = filmModel();

    await vi.waitFor(() => expect(sent.some((message) => message.type === 'media')).toBe(true), { timeout: 3000, interval: 20 });
    expect(sent.filter((message) => message.type === 'media')).toStrictEqual([
      { v: 1, type: 'media', id: null, payload: { height: 1080, width: 1920, keySystem: 'com.microsoft.playready.recommendation' } },
    ]);
    expect(Object.keys(win).filter((key) => key !== 'netflix').sort()).toEqual(keys);
  });

  it('błąd DRM przed pierwszą klatką z prawdziwego bundla: `media {height: 0, keySystem}` idzie przed `playback{error}`', async () => {
    const { win, sent } = loadPage(watchHtml, 'https://www.netflix.com/watch/1');
    const w = win as unknown as Record<string, unknown>;
    const mediaKeys = {};
    class FakeAccess {
      get keySystem() {
        return 'com.microsoft.playready.recommendation.3000';
      }

      createMediaKeys() {
        return Promise.resolve(mediaKeys);
      }
    }
    w.MediaKeySystemAccess = FakeAccess;

    win.eval(initScript(bundle));
    await (new FakeAccess().createMediaKeys() as Promise<object>);
    const video = win.document.querySelector('video')!;
    Object.defineProperty(video, 'mediaKeys', { value: mediaKeys });
    Object.defineProperty(video, 'videoHeight', { value: 0 });
    Object.defineProperty(video, 'error', { value: { code: 3, message: 'DRM' } });
    w.netflix = filmModel();

    // To samo zdarzenie `error` budzi oba obserwatory; timer nie zdąży między przypisaniem a wysyłką.
    video.dispatchEvent(new win.Event('error'));

    const facts = sent.filter((message) => message.type === 'media' || message.type === 'playback');
    expect(facts.map((message) => message.type)).toEqual(['media', 'playback']);
    expect(facts[0]!.payload).toStrictEqual({ height: 0, width: 0, keySystem: 'com.microsoft.playready.recommendation.3000' });
    expect((facts[1]!.payload as { state: string }).state).toBe('error');
  });

  it('na `browse` klawisze nie proszą hosta o nic', () => {
    const { win, sent } = loadPage();

    win.eval(initScript(bundle));
    for (const key of ['up', 'left', 'right', 'down']) win.eval(expressionFor(`b-${key}`, key));

    expect(sent.filter((message) => message.type === 'trustedKey')).toEqual([]);
  });

  it('plik ma selektor drivera i nie ma treści fixture’a', () => {
    expect(bundle).toContain('carousel-row-section');
    expect(bundle).toContain('profile-gate-screen');
    expect(bundle).toContain('add-to-my-list');
    expect(bundle).toContain('search-suggestion-item-link');
    expect(bundle).toContain('profile-selector+tile-');
    expect(bundle).not.toContain('__msDeliver');
    expect(bundle).not.toContain('browse-page-sections');
    expect(bundle).not.toContain('Tytuł');
    expect(bundle).not.toContain('Profil 1');
    expect(bundle).not.toContain('Akcja 1');
    expect(bundle).not.toContain('findForbidden');
  });
});
