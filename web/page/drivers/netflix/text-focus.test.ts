// @vitest-environment jsdom
// `textFocus` i `osk` na fixture'ze `search`, przez cały runtime i driver Netflixa. jsdom nie liczy układu, więc rozmiary są podstawione jak w focus-header.test.ts.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServiceDriver } from '../../runtime/driver';
import { FOCUS_RING } from '../../runtime/focus';
import { start, type PageConfig, type PageRuntime } from '../../runtime/runtime';
import { SCREEN_CHECK_MS, TICK_MS, UNRECOGNIZED_AFTER_MS } from '../../runtime/screen';
import { INPUT_ACTIVE_UNDERLINE } from '../../runtime/text-focus';
import browse from './fixtures/browse.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import search from './fixtures/search.html?raw';
import skipFixture from './fixtures/watch-skip-intro.html?raw';

const MODAL_SELECTOR = '[data-uia="modal-motion-container-DETAIL_MODAL"]';
const ICON = '[data-uia="navigation+actions+search+icon"]';
const FIELD = '[data-uia="navigation+actions+search+input"]';
const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };
const SECRET = 'tajne wyszukiwanie';

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
// Tylko token ringu: linia `input-active` to też `box-shadow`.
const probe = document.createElement('div');
probe.style.setProperty('box-shadow', FOCUS_RING);
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') === probe.style.getPropertyValue('box-shadow'));
const field = () => document.querySelector<HTMLInputElement>(FIELD)!;
const icon = () => document.querySelector<HTMLElement>(ICON)!;
const results = () => [...document.querySelectorAll<HTMLElement>('[data-uia="gallery"] a[data-uia$="-card"]')];
const stub = (element: HTMLElement, box: DOMRect) => {
  element.getBoundingClientRect = () => box;
};

function layout(): void {
  const nav = document.querySelector<HTMLElement>('[data-uia="navigation"]');
  if (nav) {
    stub(nav, rect(0, 0, 1905, 80));
    [...document.querySelectorAll<HTMLElement>('a[data-uia^="nav-"]')].forEach((link, index) => stub(link, rect(160 + index * 116, 20, 115, 41)));
  }
  if (document.querySelector(ICON)) {
    stub(icon(), rect(1579, 20, 40, 40));
    stub(field(), rect(1219, 12, 400, 56));
    icon().style.visibility = 'hidden';
    field().style.visibility = 'visible';
  }
  document.querySelectorAll<HTMLElement>('a[data-uia="search-suggestion-item-link"]').forEach((link, index) => stub(link, rect(60 + index * 120, 119, 110, 24)));
  results().forEach((card, index) => stub(card, rect(60 + (index % 6) * 305, 179 + Math.floor(index / 6) * 187, 291, 163)));
}

function load(html: string, path: string): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  for (const element of everything()) element.scrollIntoView = vi.fn();
  layout();
}

let runtime: PageRuntime;
let driver: ServiceDriver;
let sent: Array<{ v: number; type: string; id: unknown; payload: unknown }>;
let raw: string[];
let next = 0;
const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};
const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `k-${next++}`, payload: { key, repeat: false } }));
const osk = (active: unknown) => runtime.deliver(JSON.stringify({ v: 1, type: 'osk', id: `o-${next++}`, payload: active === undefined ? {} : { active } }));
const facts = () => sent.filter((message) => message.type === 'textFocus');
const factValues = () => facts().map((message) => (message.payload as { active: boolean }).active);
const types = () => sent.map((message) => message.type);

// Okno jest wspólne dla testów, więc obserwator i listenery poprzedniego runtime muszą zamilknąć.
const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};
const listeners: Array<[string, EventListenerOrEventListenerObject, boolean | AddEventListenerOptions | undefined]> = [];
const realAdd = window.addEventListener.bind(window);
window.addEventListener = ((type: string, listener: EventListenerOrEventListenerObject, options?: boolean | AddEventListenerOptions) => {
  listeners.push([type, listener, options]);
  realAdd(type, listener, options);
}) as typeof window.addEventListener;

beforeEach(async () => {
  vi.resetModules();
  driver = (await import('./driver')).netflixDriver;
  vi.useFakeTimers();
  window.innerWidth = 1920;
  sent = [];
  raw = [];
  (window as unknown as Record<string, unknown>).__msBridge = (json: string) => {
    raw.push(json);
    sent.push(JSON.parse(json));
  };
});

afterEach(() => {
  for (const observer of observers.splice(0)) observer.disconnect();
  for (const [type, listener, options] of listeners.splice(0)) window.removeEventListener(type, listener, options);
  vi.useRealTimers();
  vi.restoreAllMocks();
});

async function startOn(html: string, path: string): Promise<void> {
  load(html, path);
  runtime = start(config, window, { netflix: driver })!;
  await settle();
}

/** Na `/search` z wynikami: ring na polu przez nagłówek, bez fokusu DOM. */
function ringOnField(): void {
  if (ringed().length === 0) press('down');
  for (let i = 0; i < 6 && !ringed()[0]?.closest('nav'); i++) press('up');
  for (let i = 0; i < 12 && ringed()[0] !== field(); i++) press('right');
  expect(ringed()).toEqual([field()]);
}

async function fieldWithFocus(): Promise<void> {
  await startOn(search, '/search?q=1');
  ringOnField();
  press('ok');
  expect(document.activeElement).toBe(field());
}

function expectInputActive(element: HTMLElement): void {
  expect(element.style.getPropertyValue('caret-color')).not.toBe('');
  const line = document.createElement('div');
  line.style.setProperty('box-shadow', INPUT_ACTIVE_UNDERLINE);
  expect(element.style.getPropertyValue('box-shadow')).toBe(line.style.getPropertyValue('box-shadow'));
  expect(element.style.getPropertyValue('outline-style')).toBe('none');
}

function openModal(): HTMLElement {
  const source = new DOMParser().parseFromString(modalFixture, 'text/html').querySelector(MODAL_SELECTOR)!;
  const modal = document.importNode(source, true) as HTMLElement;
  document.body.append(modal);
  for (const element of modal.querySelectorAll<HTMLElement>('*')) element.scrollIntoView = vi.fn();
  modal.querySelectorAll<HTMLElement>('[data-uia="play-button"], [data-uia="add-to-my-list"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], [data-uia="previewModal-closebtn"]').forEach((action, index) => stub(action, rect(483 + index * 120, 506, 100)));
  return modal;
}

describe('fakt `textFocus`', () => {
  it('ring na polu nie daje faktu, a OK daje jeden `true` z `id: null` i samym `active`', async () => {
    await startOn(search, '/search?q=1');
    ringOnField();
    expect(facts()).toEqual([]);

    press('ok');

    expect(facts()).toEqual([{ v: 1, type: 'textFocus', id: null, payload: { active: true } }]);
    expect(Object.keys(facts()[0]!.payload as object)).toEqual(['active']);
  });

  it('strzałka z pola daje jeden `false`', async () => {
    await fieldWithFocus();

    press('down');

    expect(document.activeElement).toBe(document.body);
    expect(factValues()).toEqual([true, false]);
  });

  it('wpisany tekst nie trafia do komunikatu', async () => {
    await fieldWithFocus();
    field().value = SECRET;

    press('down');
    press('up');
    press('ok');
    osk(true);
    osk(false);

    expect(facts().length).toBeGreaterThan(1);
    for (const json of raw) expect(json).not.toContain(SECRET);
  });

  it('autofokus przed pierwszym `screen` `search`: `blur` z `onScreen`, więc nie idzie nic', async () => {
    load(search, '/search?q=1');
    runtime = start(config, window, { netflix: driver })!;

    field().focus();
    expect(facts()).toEqual([]);
    await settle();

    expect(document.activeElement).toBe(document.body);
    expect(types()).toEqual(['hello', 'screen']);
  });

  it('autofokus po pierwszym `screen`: `true`, a pierwsza strzałka daje `false`', async () => {
    await startOn(search, '/search?q=1');

    field().focus();
    expect(factValues()).toEqual([true]);

    press('down');
    expect(factValues()).toEqual([true, false]);
  });

  it('fokus przed pierwszym `screen` `browse`: `true` zaraz po nim', async () => {
    load(browse, '/browse');
    runtime = start(config, window, { netflix: driver })!;

    field().focus();
    expect(types()).toEqual(['hello']);
    await settle();

    expect(document.activeElement).toBe(field());
    expect(types()).toEqual(['hello', 'screen', 'textFocus']);
    expect(factValues()).toEqual([true]);
  });

  it('DW-109: a `focusin` before the first `screen` and another one after it give one `true`, sent after the `screen`', async () => {
    load(browse, '/browse');
    runtime = start(config, window, { netflix: driver })!;
    field().focus();
    expect(factValues()).toEqual([]);
    await settle();
    expect(types()).toEqual(['hello', 'screen', 'textFocus']);

    const other = document.createElement('input');
    other.type = 'text';
    document.body.append(other);
    other.focus();

    expect(factValues()).toEqual([true]);
  });

  it('DW-110: after Home and the return of the window activation the page repeats nothing, and the earlier fact stays the only one', async () => {
    await fieldWithFocus();
    expect(factValues()).toEqual([true]);
    sent.length = 0;

    // Home: the window loses its activation, the field stays `document.activeElement`. Return by the tile or by a switch from outside: the activation comes back.
    field().dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
    window.dispatchEvent(new FocusEvent('blur'));
    await vi.advanceTimersByTimeAsync(TICK_MS * 3);
    window.dispatchEvent(new FocusEvent('focus'));
    field().dispatchEvent(new FocusEvent('focusin', { bubbles: true }));
    await vi.advanceTimersByTimeAsync(TICK_MS * 3);

    expect(facts()).toEqual([]);
    expect(document.activeElement).toBe(field());

    // The host still knows the field from the fact sent earlier, and a real change of the field is still a fact.
    press('down');
    expect(factValues()).toEqual([false]);
  });

  it('bez rozpoznania: `true` po fallbacku `error`, a nie przed terminem', async () => {
    load('<!doctype html><html><body><input type="email" name="userLoginId"></body></html>', '/login');
    runtime = start(config, window, { netflix: driver })!;
    document.querySelector('input')!.focus();
    await settle();
    expect(facts()).toEqual([]);

    await vi.advanceTimersByTimeAsync(UNRECOGNIZED_AFTER_MS);

    expect(types()).toEqual(['hello', 'screen', 'textFocus']);
    expect(factValues()).toEqual([true]);
  });

  it('usługa bez drivera: `true` od razu po `hello`', () => {
    load(search, '/search?q=1');
    runtime = start({ ...config, service: 'browserhost-sample' }, window, { netflix: driver })!;

    field().focus();

    expect(types()).toEqual(['hello', 'textFocus']);
    expect(factValues()).toEqual([true]);
  });

  it('bfcache z polem z fokusem: `hello`, potem `true` jeszcze raz, a `pagehide` nic nie wysyła', async () => {
    await fieldWithFocus();
    sent.length = 0;

    window.dispatchEvent(new Event('pagehide'));
    expect(sent).toEqual([]);

    window.dispatchEvent(Object.assign(new Event('pageshow'), { persisted: true }));
    expect(types()[0]).toBe('hello');
    expect(factValues()).toEqual([true]);
    expect(types().indexOf('textFocus')).toBeGreaterThan(0);
  });
});

describe('`osk{active:true}`', () => {
  it('ring zdjęty, pole w `input-active`, fokus w polu, wynik `handled`, bez nowego `textFocus`', async () => {
    await fieldWithFocus();
    const before = facts().length;

    expect(osk(true)).toBe('handled');

    expect(ringed()).toEqual([]);
    expectInputActive(field());
    expect(document.activeElement).toBe(field());
    expect(facts()).toHaveLength(before);
  });

  it('układ strony bez zmian: bez nowego węzła i bez `border`', async () => {
    await fieldWithFocus();
    const count = everything().length;

    osk(true);

    expect(everything()).toHaveLength(count);
    expect(field().style.getPropertyValue('border-bottom')).toBe('');
  });

  it('on `search` with no field focus: the ring is suspended, and the field gets the focus and `input-active` (DW-299)', async () => {
    await startOn(search, '/search?q=1');
    press('down');
    expect(ringed()).toHaveLength(1);
    sent.length = 0;

    expect(osk(true)).toBe('handled');

    expect(ringed()).toEqual([]);
    expect(document.activeElement).toBe(field());
    expectInputActive(field());
    expect(factValues()).toEqual([true]);
  });

  it('przy otwartej OSK `onScreen` modalu nie stawia ringu', async () => {
    await fieldWithFocus();
    osk(true);

    openModal();
    await settle();

    expect(sent.at(-1)).toEqual({ v: 1, type: 'screen', id: null, payload: { name: 'modal', root: false } });
    expect(ringed()).toEqual([]);
    expect(document.activeElement).toBe(field());
  });

  it('przy otwartej OSK tik na `/watch` nie stawia ringu na przycisku, a `current()` to `null`', async () => {
    load(skipFixture, '/watch/1');
    const skip = document.querySelector<HTMLElement>('[data-uia="player-skip-intro"]')!;
    stub(skip, rect(600, 500, 150, 40));
    const onTick = vi.spyOn(driver as Required<ServiceDriver>, 'onTick');
    runtime = start(config, window, { netflix: driver })!;
    await settle();
    await vi.advanceTimersByTimeAsync(TICK_MS);
    // Bez OSK ten sam tik stawia ring, więc pusta lista niżej to skutek zawieszenia.
    expect(ringed()).toEqual([skip]);

    osk(true);
    onTick.mockClear();
    await vi.advanceTimersByTimeAsync(TICK_MS);

    expect(onTick).toHaveBeenCalled();
    expect(ringed()).toEqual([]);
    expect(onTick.mock.calls[0]![0].focus.current()).toBeNull();
  });

  it('nowe pole przy otwartej OSK: styl przechodzi, stare wraca do stylu sprzed OSK', async () => {
    await fieldWithFocus();
    const second = document.createElement('input');
    document.body.append(second);
    osk(true);

    second.focus();

    expectInputActive(second);
    expect(field().style.getPropertyValue('caret-color')).toBe('');
    expect(field().style.getPropertyValue('box-shadow')).toBe('');
  });
});

describe('`osk{active:true}` with no field: `onOskOpened` (DW-299)', () => {
  it('caret at the end of the value, one `textFocus{true}`', async () => {
    await startOn(search, '/search?q=1');
    field().value = 'abc';
    field().setSelectionRange(0, 0);
    press('down');
    sent.length = 0;

    osk(true);

    expect(document.activeElement).toBe(field());
    expect([field().selectionStart, field().selectionEnd]).toEqual([3, 3]);
    expect(factValues()).toEqual([true]);
    expect(types().filter((type) => type === 'textFocus')).toHaveLength(1);
  });

  it('a field that has the focus from the start: `onOskOpened` is not called', async () => {
    await fieldWithFocus();
    const spy = vi.spyOn(driver as Required<ServiceDriver>, 'onOskOpened');

    osk(true);

    expect(spy).not.toHaveBeenCalled();
    expectInputActive(field());
  });

  it('a repeated `osk{true}` calls `onOskOpened` once', async () => {
    await startOn(search, '/search?q=1');
    press('down');
    const spy = vi.spyOn(driver as Required<ServiceDriver>, 'onOskOpened');

    osk(true);
    osk(true);

    expect(spy).toHaveBeenCalledTimes(1);
  });

  it('invisible field (width 0): nothing happens, the keyboard stays without a field, and the close restores the ring on the same result', async () => {
    await startOn(search, '/search?q=1');
    stub(field(), rect(1219, 12, 0, 56));
    press('down');
    const card = ringed()[0]!;
    const closed = vi.spyOn(driver as Required<ServiceDriver>, 'onOskClosed');
    sent.length = 0;

    osk(true);
    expect(ringed()).toEqual([]);
    expect(document.activeElement).toBe(document.body);
    expect(facts()).toEqual([]);

    expect(osk(false)).toBe('handled');

    expect(closed).not.toHaveBeenCalled();
    expect(ringed()).toEqual([card]);
    expect(facts()).toEqual([]);
  });

  it('no field in the document: nothing leaves the handler', async () => {
    await startOn(search, '/search?q=1');
    press('down');
    field().remove();

    expect(osk(true)).toBe('handled');
    expect(document.activeElement).toBe(document.body);
    expect(osk(false)).toBe('handled');
  });

  it('an `onOskOpened` exception does not leave the handler: `handled`, the ring is suspended, and a close with no field restores the ring', async () => {
    await startOn(search, '/search?q=1');
    press('down');
    const card = ringed()[0]!;
    vi.spyOn(driver as Required<ServiceDriver>, 'onOskOpened').mockImplementation(() => {
      throw new Error('driver');
    });

    expect(osk(true)).toBe('handled');
    expect(ringed()).toEqual([]);
    expect(osk(false)).toBe('handled');

    expect(ringed()).toEqual([card]);
  });

  it('a screen other than `search` (`browse`): the DOM focus is unchanged and no `textFocus`', async () => {
    await startOn(browse, '/browse');
    sent.length = 0;
    const focus = vi.spyOn(HTMLElement.prototype, 'focus');

    expect(osk(true)).toBe('handled');

    expect(focus).not.toHaveBeenCalled();
    expect(document.activeElement).toBe(document.body);
    expect(facts()).toEqual([]);
  });

  it('modal: the ring on a modal item returns after a keyboard with no field, and after the modal closes the ring returns to the clicked card', async () => {
    const swallowClick = (event: Event) => event.preventDefault();
    document.addEventListener('click', swallowClick);
    try {
      await startOn(search, '/search?q=1');
      stub(field(), rect(1219, 12, 0, 56));
      const card = results()[1]!;
      press('down');
      press('right');
      expect(ringed()).toEqual([card]);
      press('ok');
      const modal = openModal();
      await settle();
      const action = ringed()[0]!;
      expect(modal.contains(action)).toBe(true);
      const closed = vi.spyOn(driver as Required<ServiceDriver>, 'onOskClosed');

      osk(true);
      expect(ringed()).toEqual([]);
      osk(false);

      expect(closed).not.toHaveBeenCalled();
      expect(ringed()).toEqual([action]);

      modal.remove();
      await settle();

      expect(ringed()).toEqual([card]);
    } finally {
      document.removeEventListener('click', swallowClick);
    }
  });

  it('lost `osk{false}`: an `action` with no field restores the ring and moves from it, with no `onOskClosed`', async () => {
    await startOn(search, '/search?q=1');
    stub(field(), rect(1219, 12, 0, 56));
    press('down');
    const first = ringed()[0]!;
    const closed = vi.spyOn(driver as Required<ServiceDriver>, 'onOskClosed');
    osk(true);

    press('right');

    expect(closed).not.toHaveBeenCalled();
    expect(ringed()).toHaveLength(1);
    expect(ringed()[0]).toBe(results()[results().indexOf(first) + 1]);
  });

  it('a field that got `input-active` and lost the focus still counts as a keyboard with a field: `onOskClosed`, J3', async () => {
    await startOn(search, '/search?q=1');
    press('down');
    press('right');
    const closed = vi.spyOn(driver as Required<ServiceDriver>, 'onOskClosed');
    osk(true);
    expect(document.activeElement).toBe(field());
    field().blur();
    expect(field().style.getPropertyValue('caret-color')).toBe('');

    osk(false);

    expect(closed).toHaveBeenCalledTimes(1);
    expect(ringed()).toEqual([results()[0]]);
  });

  it('keyboard with a field: `osk{false}` as before, J3 and `textFocus{false}`', async () => {
    await startOn(search, '/search?q=1');
    press('down');
    osk(true);
    sent.length = 0;

    osk(false);

    expect(factValues()).toEqual([false]);
    expect(ringed()).toEqual([results()[0]]);
    expect(document.activeElement).toBe(document.body);
  });
});

describe('`osk{active:false}`', () => {
  it('z wynikami: styl przywrócony co do wartości i priorytetu, `blur`, `false`, ring na pierwszej karcie', async () => {
    await startOn(search, '/search?q=1');
    field().style.setProperty('box-shadow', '1px 1px red', 'important');
    field().style.setProperty('caret-color', 'blue');
    ringOnField();
    press('ok');
    sent.length = 0;
    osk(true);

    expect(osk(false)).toBe('handled');

    expect(field().style.getPropertyValue('box-shadow')).toBe('1px 1px red');
    expect(field().style.getPropertyPriority('box-shadow')).toBe('important');
    expect(field().style.getPropertyValue('caret-color')).toBe('blue');
    expect(field().style.getPropertyPriority('caret-color')).toBe('');
    expect(field().style.getPropertyValue('outline-style')).toBe('');
    expect(document.activeElement).toBe(document.body);
    expect(factValues()).toEqual([false]);
    expect(ringed()).toEqual([results()[0]]);
  });

  it('pierwsza widoczna karta, nawet gdy pierwsza w DOM jest poza ekranem', async () => {
    await fieldWithFocus();
    stub(results()[0]!, rect(-300, 179, 291, 163));
    osk(true);

    osk(false);

    expect(ringed()).toEqual([results()[1]]);
  });

  it('`set`, a nie `move`: pierwszy wynik także po ringu na dalszej karcie', async () => {
    await startOn(search, '/search?q=1');
    press('down');
    press('right');
    press('right');
    expect(ringed()).toEqual([results()[2]]);
    ringOnField();
    press('ok');
    osk(true);

    osk(false);

    expect(ringed()).toEqual([results()[0]]);
  });

  it('bez wyników: ring wraca z kotwicą na pole, a OK daje `focusin` i `true`', async () => {
    await fieldWithFocus();
    for (const card of results()) card.remove();
    sent.length = 0;
    osk(true);

    osk(false);

    expect(ringed()).toEqual([field()]);
    expect(document.activeElement).toBe(document.body);
    expect(factValues()).toEqual([false]);

    press('ok');
    expect(document.activeElement).toBe(field());
    expect(factValues()).toEqual([false, true]);
  });

  it.each([
    ['`error`', 'nieoczekiwany błąd'],
    ['`limit`', 'Zbyt wiele osób korzysta teraz z Twojego konta.'],
  ])('ekran zmienił się na %s przy otwartej OSK: ring na głównej akcji, nie na wynikach', async (_name, text) => {
    await fieldWithFocus();
    osk(true);

    const error = document.createElement('div');
    error.className = 'error-page';
    error.innerHTML = `<div class="error-page--content"><h1>${text}</h1><div class="error-page--content--buttons"><button type="button">Akcja 1</button></div></div>`;
    document.body.append(error);
    const main = error.querySelector('button')!;
    main.scrollIntoView = vi.fn();
    stub(main, rect(800, 500, 200));
    await settle();
    expect(ringed()).toEqual([]);

    expect(osk(false)).toBe('handled');

    expect(ringed()).toEqual([main]);
    expect(document.activeElement).toBe(document.body);
    expect(factValues()).toEqual([true, false]);
  });

  it('z modalem: rzędy modalu, nic spod modalu', async () => {
    await fieldWithFocus();
    osk(true);
    const modal = openModal();
    await settle();

    osk(false);

    expect(ringed().map((element) => element.getAttribute('data-uia'))).toEqual(['play-button']);
    expect(modal.contains(ringed()[0]!)).toBe(true);
    expect(document.activeElement).toBe(document.body);
  });

  it('usługa bez drivera: styl przywrócony, fokus pola bez zmian', () => {
    load(search, '/search?q=1');
    runtime = start({ ...config, service: 'browserhost-sample' }, window, { netflix: driver })!;
    field().focus();
    osk(true);
    expectInputActive(field());
    sent.length = 0;

    expect(osk(false)).toBe('handled');

    expect(field().style.getPropertyValue('box-shadow')).toBe('');
    expect(document.activeElement).toBe(field());
    expect(sent).toEqual([]);
  });

  it('usługa bez drivera, zgubione: `action` zdejmuje styl, a późniejsze `osk{false}` nic nie zmienia', () => {
    vi.spyOn(window.console, 'info').mockImplementation(() => {});
    load(search, '/search?q=1');
    runtime = start({ ...config, service: 'browserhost-sample' }, window, { netflix: driver })!;
    field().focus();
    osk(true);
    expectInputActive(field());

    expect(press('up')).toBe('handled');

    for (const name of ['caret-color', 'box-shadow', 'outline-style']) expect(field().style.getPropertyValue(name)).toBe('');
    sent.length = 0;
    const style = field().getAttribute('style');

    expect(osk(false)).toBe('handled');

    expect(field().getAttribute('style')).toBe(style);
    expect(document.activeElement).toBe(field());
    expect(sent).toEqual([]);
  });

  it('powtórzenie: `osk{false}` bez `true` nie rusza fokusu pola ani ringu', async () => {
    await fieldWithFocus();
    const spy = vi.spyOn(driver as Required<ServiceDriver>, 'onOskClosed');

    expect(osk(false)).toBe('handled');

    expect(spy).not.toHaveBeenCalled();
    expect(document.activeElement).toBe(field());
    expect(ringed()).toEqual([field()]);
  });

  it('powtórzenie: drugie `osk{true}` nie zapisuje `input-active` jako stylu sprzed OSK', async () => {
    await fieldWithFocus();
    osk(true);
    osk(true);

    osk(false);

    expect(field().style.getPropertyValue('box-shadow')).toBe('');
    expect(field().style.getPropertyValue('caret-color')).toBe('');
  });

  it('zgubione: `action` przy otwartej OSK zdejmuje styl, ring działa, bez przejścia na wyniki', async () => {
    await fieldWithFocus();
    const spy = vi.spyOn(driver as Required<ServiceDriver>, 'onOskClosed');
    osk(true);

    expect(press('down')).toBe('handled');

    expect(spy).not.toHaveBeenCalled();
    expect(field().style.getPropertyValue('caret-color')).toBe('');
    expect(field().style.getPropertyValue('outline-style')).toBe('');
    expect(ringed()).toHaveLength(1);
    expect(ringed()).not.toEqual([results()[0]]);
  });

  it.each([[null], ['true'], [1]])('zły `osk`: `active` %j to `error`, stan bez zmian', async (active) => {
    await fieldWithFocus();
    osk(true);

    expect(osk(active)).toBe('error');
    expect(osk(undefined)).toBe('error');

    expectInputActive(field());
    expect(ringed()).toEqual([]);
  });

  it('wyjątek `onOskClosed`: `error`, styl przywrócony, ring działa', async () => {
    await fieldWithFocus();
    vi.spyOn(driver as Required<ServiceDriver>, 'onOskClosed').mockImplementation(() => {
      throw new Error('driver');
    });
    osk(true);

    expect(osk(false)).toBe('error');

    expect(field().style.getPropertyValue('box-shadow')).toBe('');
    expect(field().style.getPropertyValue('caret-color')).toBe('');
    press('down');
    expect(ringed()).toHaveLength(1);
  });
});
