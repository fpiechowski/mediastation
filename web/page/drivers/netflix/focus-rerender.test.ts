// @vitest-environment jsdom
// Wpis 35 przez cały runtime na `browse.html` i `search.html`. Przerysowanie rzędu (S3, dowody 20261106-222235): Netflix podmienia
// rząd na nowe elementy z tymi samymi `href`, a ring wypada z DOM razem ze starą kartą. Silnik stawia go wtedy na karcie tego samego
// `href` w tiku albo przy klawiszu, który rusza od niej, także gdy ring postawił tam driver przez `set` (powrót z modalu). Pole
// po świeżym `/search` (AD-6, DW-129): fokus, który Netflix daje polu dopiero po pierwszym `screen`, tik zostawia do pierwszej strzałki.
// jsdom nie liczy układu, więc prostokąty idą z miejsca elementu w DOM: każda nowa karta dostaje swój bez podstawiania. Rzędy stoją.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServiceDriver } from '../../runtime/driver';
import { start, type PageConfig, type PageRuntime } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS } from '../../runtime/screen';
import browse from './fixtures/browse.html?raw';
import search from './fixtures/search.html?raw';

const VIEWPORT = 1920;
const CARD = 'a[data-uia$="-card"]';
const ROW = '[data-uia^="carousel-row-section"]';
const FIELD = 'input[data-uia="navigation+actions+search+input"]';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

const rect = (left: number, top: number, width: number, height = 140) => ({ left, right: left + width, top, bottom: top + height, width, height, x: left, y: top }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const rows = () => [...document.querySelectorAll<HTMLElement>(ROW)];
const cardsOf = (row: Element) => [...row.querySelectorAll<HTMLElement>(CARD)];
const hrefOf = (element: Element | undefined) => element?.getAttribute('href') ?? null;
const field = () => document.querySelector<HTMLInputElement>(FIELD)!;

/** Karta rzędu karuzeli co 256 px od x = 60 (7 w ekranie), rzędy co 200 px; wyniki po 6 w wierszu. Reszta bez rozmiaru. */
function layout(this: Element): DOMRect {
  if (!this.isConnected || !this.matches(CARD)) return rect(0, 0, 0, 0);
  const row = this.closest(ROW);
  if (row !== null) return rect(60 + cardsOf(row).indexOf(this as HTMLElement) * 256, 300 + rows().indexOf(row as HTMLElement) * 200, 248);
  const gallery = [...document.querySelectorAll('[data-uia="gallery"] ' + CARD)];
  const index = gallery.indexOf(this);
  return index < 0 ? rect(0, 0, 0, 0) : rect(60 + (index % 6) * 305, 179 + Math.floor(index / 6) * 187, 291, 163);
}

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  for (const element of everything()) element.scrollIntoView = vi.fn();
}

/** Rząd jak po przerysowaniu Reacta: nowe elementy z tymi samymi `href`, bez stylu inline, więc i bez ringu. */
function rerender(row: HTMLElement): HTMLElement {
  const fresh = row.cloneNode(true) as HTMLElement;
  for (const node of [fresh, ...fresh.querySelectorAll<HTMLElement>('*')]) {
    node.removeAttribute('style');
    node.scrollIntoView = vi.fn();
  }
  row.replaceWith(fresh);
  return fresh;
}

let runtime: PageRuntime;
let driver: ServiceDriver;
let next = 0;
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }> = [];
let raw: string[] = [];
const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `r-${next++}`, payload: { key, repeat: false } }));
const tick = (ms: number) => vi.advanceTimersByTimeAsync(ms);
const settle = () => tick(SCREEN_CHECK_MS + 1);

// Okno jest wspólne dla testów, więc obserwator poprzedniego runtime musi zamilknąć.
const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};

let clicks: EventTarget[] = [];
const countClick = (event: Event) => {
  event.preventDefault();
  clicks.push(event.target!);
};

beforeEach(async () => {
  // Każdy test to świeży dokument: `firstScreen`, `clicked` i okno pola drivera nie przeżywają między testami.
  vi.resetModules();
  driver = (await import('./driver')).netflixDriver;
  vi.useFakeTimers();
  window.innerWidth = VIEWPORT;
  clicks = [];
  sent = [];
  raw = [];
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => {
    raw.push(json);
    sent.push(JSON.parse(json));
  };
  document.addEventListener('click', countClick);
  vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(layout);
});

afterEach(() => {
  document.removeEventListener('click', countClick);
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

async function startOn(html: string, path: string): Promise<void> {
  load(html, path);
  runtime = start(config, window, { netflix: driver })!;
  await settle();
}

/** Ring na 4. karcie drugiego rzędu (`jbv=6`): dół do pierwszego rzędu, dół do drugiego, trzy w prawo. */
async function ringOnFourth(): Promise<HTMLElement> {
  await startOn(browse, '/browse');
  press('down');
  press('down');
  for (let i = 0; i < 3; i++) press('right');
  const row = rows()[1]!;
  expect(ringed()).toEqual([cardsOf(row)[3]]);
  expect(hrefOf(ringed()[0])).toBe('/browse?jbv=6');
  return row;
}

describe('przerysowanie rzędu: ring wraca na tytuł', () => {
  it('tik bez klawisza: jeden ring, na nowej karcie tego samego `href`', async () => {
    const row = await ringOnFourth();
    const fresh = rerender(row);
    expect(ringed()).toEqual([]);

    await tick(TICK_MS);

    expect(ringed()).toEqual([cardsOf(fresh)[3]]);
    expect(hrefOf(ringed()[0])).toBe('/browse?jbv=6');
    expect(clicks).toEqual([]);
  });

  it('klawisz przed tikiem: `right` rusza od karty tego `href`, a nie od pierwszego rzędu', async () => {
    const row = await ringOnFourth();
    const fresh = rerender(row);

    expect(press('right')).toBe('handled');

    expect(ringed()).toEqual([cardsOf(fresh)[4]]);
    expect(hrefOf(ringed()[0])).toBe('/browse?jbv=7');
  });

  it('OK przed tikiem: ring wraca na kartę tego `href`, bez kliku i bez ruchu', async () => {
    const row = await ringOnFourth();
    const fresh = rerender(row);

    expect(press('ok')).toBe('handled');

    expect(ringed()).toEqual([cardsOf(fresh)[3]]);
    expect(clicks).toEqual([]);
  });

  it('`up` przed tikiem: ring idzie rząd wyżej od karty tego `href`', async () => {
    const row = await ringOnFourth();
    rerender(row);

    press('up');

    expect(ringed()).toHaveLength(1);
    expect(ringed()[0]!.closest(ROW)).toBe(rows()[0]);
  });

  it('`left` po przerysowaniu i tiku: krok o jeden tytuł od odzyskanej karty', async () => {
    const row = await ringOnFourth();
    const fresh = rerender(row);
    await tick(TICK_MS);

    press('left');

    expect(ringed()).toEqual([cardsOf(fresh)[2]]);
  });

  it('brak tego `href` na ekranie: tik nie stawia ringu, a klawisz wchodzi jak dziś (pierwsza karta pierwszego rzędu)', async () => {
    const row = await ringOnFourth();
    const fresh = rerender(row);
    cardsOf(fresh)[3]!.setAttribute('href', '/browse?jbv=99');

    await tick(TICK_MS);
    expect(ringed()).toEqual([]);

    press('right');

    expect(ringed()).toEqual([cardsOf(rows()[0]!)[0]]);
  });

  it('karta tego `href` poza ekranem: tik nie stawia ringu', async () => {
    const row = await ringOnFourth();
    const fresh = rerender(row);
    // Siedem kart przed nią: stoi na ósmym miejscu, za prawą krawędzią.
    const lost = cardsOf(fresh)[3]!;
    for (let i = 0; i < 4; i++) lost.before(lost.cloneNode(true));
    for (const card of cardsOf(fresh).slice(3, 7)) card.setAttribute('href', `/browse?jbv=${90 + cardsOf(fresh).indexOf(card)}`);

    await tick(TICK_MS);

    expect(cardsOf(fresh).filter((card) => hrefOf(card) === '/browse?jbv=6')).toHaveLength(1);
    expect(ringed()).toEqual([]);
  });

  it('ring zdjęty przez `set(null)` (OK na karcie) przed przerysowaniem: nie wraca', async () => {
    const row = await ringOnFourth();
    press('ok');
    expect(clicks).toEqual([cardsOf(row)[3]]);
    expect(ringed()).toEqual([]);

    rerender(row);
    await tick(TICK_MS);
    await settle();

    expect(ringed()).toEqual([]);
  });

  it('otwarty modal: tik nie odzyskuje ringu pod nim', async () => {
    const row = await ringOnFourth();
    const modal = document.createElement('div');
    modal.setAttribute('data-uia', 'modal-motion-container-DETAIL_MODAL');
    rerender(row);
    document.body.append(modal);

    await tick(TICK_MS);

    expect(ringed()).toEqual([]);
  });

  it('ring postawiony przez `set` po zamknięciu modalu (karta z kliku): przerysowanie i tik stawiają go na karcie tego `href`', async () => {
    const row = await ringOnFourth();
    press('ok');
    const modal = document.createElement('div');
    modal.setAttribute('data-uia', 'modal-motion-container-DETAIL_MODAL');
    document.body.append(modal);
    await settle();
    modal.remove();
    await settle();
    expect(ringed()).toEqual([cardsOf(row)[3]]);

    const fresh = rerender(row);
    await tick(TICK_MS);

    expect(ringed()).toEqual([cardsOf(fresh)[3]]);
    expect(hrefOf(ringed()[0])).toBe('/browse?jbv=6');
  });
});

describe('pole po świeżym `/search` (AD-6, DW-129)', () => {
  it('fokus pola dopiero po pierwszym `screen`: ticki go nie zdejmują, schodzi z pierwszą strzałką', async () => {
    await startOn(search, '/search?q=1');
    field().focus();

    await tick(3000);
    expect(document.activeElement).toBe(field());

    press('down');

    expect(document.activeElement).not.toBe(field());
    expect(hrefOf(ringed()[0])).toBe('/browse?jbv=1');
  });
});

describe('`ringRecovered` fact (AD-7, DW-154)', () => {
  const recovered = () => sent.filter((message) => message.type === 'ringRecovered');

  it('tick after a redraw: one `tick` fact, in an envelope with `id: null` and only `during`', async () => {
    const row = await ringOnFourth();
    rerender(row);

    await tick(TICK_MS);

    expect(recovered()).toEqual([{ v: 1, type: 'ringRecovered', id: null, payload: { during: 'tick' } }]);
    expect(raw.filter((json) => json.includes('ringRecovered'))).toHaveLength(1);
    expect(raw.join('\n')).not.toContain('jbv');
  });

  it('a next tick with no redraw adds nothing', async () => {
    const row = await ringOnFourth();
    rerender(row);
    await tick(TICK_MS);

    await tick(3 * TICK_MS);

    expect(recovered()).toHaveLength(1);
  });

  it('key before the tick: one `action` fact, and the tick after it sends none', async () => {
    const row = await ringOnFourth();
    rerender(row);

    press('right');
    await tick(TICK_MS);

    expect(recovered().map((message) => message.payload)).toEqual([{ during: 'action' }]);
  });

  it('OK before the tick (recover in `onAction`): an `action` fact', async () => {
    const row = await ringOnFourth();
    rerender(row);

    press('ok');

    expect(recovered().map((message) => message.payload)).toEqual([{ during: 'action' }]);
  });

  it('no card with that `href`: recover finds nothing, so no fact', async () => {
    const row = await ringOnFourth();
    const fresh = rerender(row);
    cardsOf(fresh)[3]!.setAttribute('href', '/browse?jbv=99');

    await tick(TICK_MS);
    press('right');

    expect(recovered()).toEqual([]);
  });

  it('a redraw seen by the screen check after a mutation, with no tick and no key: no fact (D4)', async () => {
    const row = await ringOnFourth();
    rerender(row);

    await settle();

    expect(recovered()).toEqual([]);
  });

  it('a plain move with no redraw sends no fact', async () => {
    await ringOnFourth();

    press('left');
    press('right');
    await tick(TICK_MS);

    expect(recovered()).toEqual([]);
  });
});

describe('keyboard without a field on `browse` (DW-299)', () => {
  const osk = (active: boolean) => runtime.deliver(JSON.stringify({ v: 1, type: 'osk', id: `o-${next++}`, payload: { active } }));

  it('ring on a card: after open and close the same element, no scroll and no `onOskClosed`', async () => {
    const row = await ringOnFourth();
    const card = ringed()[0]!;
    const closed = vi.spyOn(driver as Required<ServiceDriver>, 'onOskClosed');
    const scroll = vi.mocked(card.scrollIntoView);
    scroll.mockClear();
    const before = card.style.getPropertyValue('box-shadow');

    expect(osk(true)).toBe('handled');
    expect(ringed()).toEqual([]);
    expect(document.activeElement).toBe(document.body);
    expect(osk(false)).toBe('handled');

    expect(ringed()).toEqual([card]);
    expect(cardsOf(row)[3]).toBe(card);
    expect(card.style.getPropertyValue('box-shadow')).toBe(before);
    expect(scroll).not.toHaveBeenCalled();
    expect(closed).not.toHaveBeenCalled();
    expect(sent.filter((message) => message.type === 'textFocus')).toEqual([]);
  });

  it('the card left the DOM while the keyboard was open: no ring, and the next key enters from the row anchor', async () => {
    const row = await ringOnFourth();
    osk(true);
    rerender(row);

    osk(false);
    expect(ringed()).toEqual([]);

    press('right');
    expect(ringed()).toHaveLength(1);
  });

  it('`action` instead of `osk{false}`: the ring returns and the key moves from it', async () => {
    const row = await ringOnFourth();
    osk(true);

    press('right');

    expect(ringed()).toEqual([cardsOf(row)[4]]);
  });
});
