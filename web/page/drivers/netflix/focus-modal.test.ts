// @vitest-environment jsdom
// Fokus w modalu na fixture'ach `modal.html` i `title.html`, przez cały runtime: `screen` budzi `onScreen`, a klawisze idą przez
// `deliver`. jsdom nie liczy układu, więc rozmiary są podstawione na podstawie pozycji, jak w pomiarze z planu.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime } from '../../runtime/runtime';
import { SCREEN_CHECK_MS } from '../../runtime/screen';
import { netflixDriver } from './driver';
import browse from './fixtures/browse.html?raw';
import modalFixture from './fixtures/modal.html?raw';
import titleFixture from './fixtures/title.html?raw';

const VIEWPORT = 1920;
const CARD_X = 60;
const CARD_STEP = 256;
const CARD_WIDTH = 248;
const MODAL_SELECTOR = '[data-uia="modal-motion-container-DETAIL_MODAL"]';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

const rect = (left: number, top: number, width: number, height = 100) => ({ left, right: left + width, top, bottom: top + height, width, height }) as DOMRect;
const uia = (name: string) => document.querySelector<HTMLElement>(`${MODAL_SELECTOR} [data-uia="${name}"]`)!;
const modalEl = () => document.querySelector<HTMLElement>(MODAL_SELECTOR)!;
const everything = () => [...document.querySelectorAll<HTMLElement>('*')];
const ringed = () => everything().filter((element) => element.style.getPropertyValue('box-shadow') !== '');
const nameOf = (element: HTMLElement | undefined) => element?.getAttribute('data-uia');
const contentCards = () => [...modalEl().querySelectorAll<HTMLElement>('[data-uia="titleCard--container"]')];
const rowOf = (index: number) => [...document.querySelectorAll('section')][index]!;
const cardsOf = (row: Element) => [...row.querySelectorAll<HTMLElement>('a[data-uia$="-card"]')];

/** Strona z pomiaru: akcje w wierszu y = 506 (zamknięcie wyżej, y = 68), treść po 3 w wierszu pod spodem; `tabindex=-1` też ma rozmiar. */
function layout(): void {
  for (const section of document.querySelectorAll('section')) {
    cardsOf(section).forEach((card, index) => {
      const left = CARD_X + index * CARD_STEP;
      card.getBoundingClientRect = () => rect(left, 100, CARD_WIDTH);
    });
  }
  const modal = document.querySelector(MODAL_SELECTOR);
  if (modal === null) return;

  const actions = [...modal.querySelectorAll<HTMLElement>('[data-uia="play-button"], [data-uia="thumbs-rate-button"], [data-uia^="audio-toggle"], [data-uia="previewModal-closebtn"]')];
  const plusButtons = [...modal.querySelectorAll<HTMLElement>('[data-uia="add-to-my-list"]')];
  [actions[0], plusButtons[0], ...actions.slice(1)].forEach((action, index) => {
    const name = action!.getAttribute('data-uia');
    action!.getBoundingClientRect = () => rect(483 + index * 120, name === 'previewModal-closebtn' ? 68 : 506, 100);
  });
  contentCards().forEach((card, index) => {
    const column = index % 3;
    const line = Math.floor(index / 3);
    // Mała różnica `top` w wierszu nie może go rozbić: tolerancja 8 px.
    card.getBoundingClientRect = () => rect(483 + column * 320, 900 + line * 300 + column * 3, 300);
    const plus = card.querySelector<HTMLElement>('[data-uia="add-to-my-list"]');
    if (plus) plus.getBoundingClientRect = () => rect(483 + column * 320 + 200, 910 + line * 300, 40);
  });
  const expand = modal.querySelector<HTMLElement>('[data-uia="section-expand"]');
  if (expand) expand.getBoundingClientRect = () => rect(900, 2000, 100);
}

function load(html: string, path = '/browse'): void {
  document.documentElement.innerHTML = new DOMParser().parseFromString(html, 'text/html').documentElement.innerHTML;
  window.history.replaceState(null, '', path);
  for (const element of document.querySelectorAll<HTMLElement>('*')) element.scrollIntoView = vi.fn();
  layout();
}

let runtime: PageRuntime;
let next = 0;
const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `m-${next++}`, payload: { key, repeat: false } }));
/** `screen` odzywa się najwyżej `SCREEN_CHECK_MS` po mutacji; timery są udawane. */
const settle = async () => {
  await vi.advanceTimersByTimeAsync(SCREEN_CHECK_MS + 1);
};

function countClicks(elements: HTMLElement[]): () => HTMLElement[] {
  const clicked: HTMLElement[] = [];
  for (const element of elements) {
    element.addEventListener('click', (event) => {
      event.preventDefault();
      if (event.target === element) clicked.push(element);
    });
  }
  return () => clicked;
}

/** Dopina modal z fixture'a do strony `/browse` i rysuje go, jak Netflix po OK. */
function openModal(html: string = modalFixture): HTMLElement {
  const source = new DOMParser().parseFromString(html, 'text/html').querySelector(MODAL_SELECTOR)!;
  const modal = document.importNode(source, true) as HTMLElement;
  document.body.append(modal);
  for (const element of modal.querySelectorAll<HTMLElement>('*')) element.scrollIntoView = vi.fn();
  layout();
  return modal;
}

// Okno jest wspólne dla testów, więc obserwator poprzedniego runtime musi zamilknąć, bo inaczej jego silnik rysuje drugi ring.
const observers: MutationObserver[] = [];
const RealObserver = window.MutationObserver;
window.MutationObserver = class extends RealObserver {
  constructor(callback: MutationCallback) {
    super(callback);
    observers.push(this);
  }
};

beforeEach(() => {
  vi.useFakeTimers();
  window.innerWidth = VIEWPORT;
});

afterEach(() => {
  for (const observer of observers.splice(0)) observer.disconnect();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

async function startOn(html: string, path = '/browse'): Promise<void> {
  load(html, path);
  runtime = start(config, window, { netflix: netflixDriver })!;
  await settle();
}

describe.each([
  ['modal.html', modalFixture, '/browse'],
  ['title.html', titleFixture, '/title/1'],
])('otwarty modal na %s', (_name, html, path) => {
  beforeEach(() => startOn(html, path));

  it('zmiana ekranu stawia ring na play-button, bez klawisza', () => {
    expect(ringed()).toEqual([uia('play-button')]);
  });

  it('prawo: akcje kolejno, krawędź stoi, wynik zawsze handled', () => {
    const order = ['add-to-my-list', 'thumbs-rate-button', 'audio-toggle-unmuted', 'previewModal-closebtn', 'previewModal-closebtn'];

    for (const name of order) {
      expect(press('right')).toBe('handled');
      expect(ringed().map(nameOf)).toEqual([name]);
      expect(modalEl().contains(ringed()[0]!)).toBe(true);
    }
  });

  it('lewo: z powrotem do play-button, krawędź stoi', () => {
    for (let i = 0; i < 4; i++) press('right');
    const order = ['audio-toggle-unmuted', 'thumbs-rate-button', 'add-to-my-list', 'play-button', 'play-button'];

    for (const name of order) {
      press('left');
      expect(ringed().map(nameOf)).toEqual([name]);
    }
  });

  it('dół z akcji: pierwszy rząd treści, najbliższy x; góra wraca na akcje', () => {
    const cards = contentCards();

    press('down');
    expect(ringed()).toEqual([cards[0]]);
    expect(cards[0]!.scrollIntoView).toHaveBeenCalledExactlyOnceWith({ block: 'center', inline: 'nearest' });

    // Środek pierwszej karty (x = 633) jest bliżej drugiej akcji (653) niż pierwszej (533).
    press('up');
    expect(ringed().map(nameOf)).toEqual(['add-to-my-list']);
  });

  it('góra w akcjach: stoi', () => {
    expect(press('up')).toBe('handled');

    expect(ringed().map(nameOf)).toEqual(['play-button']);
  });

  it('treść: wiersze po top z tolerancją 8 px, lewo i prawo w wierszu, dół do section-expand, potem stoi', () => {
    const cards = contentCards();
    press('down');
    press('right');
    expect(ringed()).toEqual([cards[1]]);
    press('right');
    expect(ringed()).toEqual([cards[2]]);
    press('right');
    expect(ringed()).toEqual([cards[2]]);

    press('down');
    expect(ringed()).toEqual([cards[5]]);

    press('down');
    expect(ringed().map(nameOf)).toEqual(['section-expand']);
    press('down');
    expect(ringed().map(nameOf)).toEqual(['section-expand']);
  });

  it('zakres: przez wszystkie kierunki ring tylko w modalu, nigdy na cudzym, na plusie karty ani na tabindex=-1', () => {
    const modal = modalEl();
    const forbidden = [...modal.querySelectorAll<HTMLElement>('[data-uia="titleCard--container"] [data-uia="add-to-my-list"], [data-uia="titleCard--container"][tabindex="-1"]')];
    expect(forbidden.length).toBeGreaterThan(0);

    const keys = ['right', 'down', 'right', 'down', 'right', 'down', 'left', 'down', 'down', 'up', 'left', 'up', 'right', 'up', 'up', 'right', 'right', 'down', 'right', 'down'];
    for (const key of keys) {
      press(key);
      const [one, ...rest] = ringed();
      expect(rest).toEqual([]);
      expect(modal.contains(one!)).toBe(true);
      expect(forbidden).not.toContain(one);
    }
  });

  it('OK na akcji: dokładnie jeden klik, ring zostaje', () => {
    const clicks = countClicks(everything());
    const add = uia('add-to-my-list');
    press('right');

    expect(press('ok')).toBe('handled');

    expect(clicks()).toEqual([add]);
    expect(ringed()).toEqual([add]);
  });

  it('OK na karcie treści: dokładnie jeden klik, ring zostaje', () => {
    const [card] = contentCards();
    const clicks = countClicks(everything());
    press('down');
    expect(ringed()).toEqual([card]);

    expect(press('ok')).toBe('handled');

    expect(clicks()).toEqual([card]);
    expect(ringed()).toEqual([card]);
  });

  it('OK na section-expand, który znika po kliku: bez ringu do klawisza, a strzałka stawia go w ostatnim wierszu treści', () => {
    const cards = contentCards();
    const expand = uia('section-expand');
    const clicks = countClicks([expand]);
    expand.addEventListener('click', () => expand.remove());
    press('down');
    press('down');
    press('down');
    expect(ringed()).toEqual([expand]);

    expect(press('ok')).toBe('handled');
    expect(clicks()).toEqual([expand]);
    expect(ringed()).toEqual([]);

    press('down');

    expect(ringed()).toEqual([cards[3]]);
  });

  it('ponowne `onScreen` z ringiem w modalu nie rusza ringu ani strony', async () => {
    const card = contentCards()[0]!;
    press('down');
    expect(ringed()).toEqual([card]);
    const scrolls = vi.mocked(card.scrollIntoView).mock.calls.length;

    // Ta sama para nie budzi `onScreen`, więc zmienia się `modal` na `title` albo odwrotnie, przy tym samym modalu w DOM.
    const nextPath = window.location.pathname.startsWith('/title') ? '/browse?jbv=1' : '/title/1';
    window.history.replaceState(null, '', nextPath);
    document.body.append(document.createElement('div'));
    await settle();

    expect(ringed()).toEqual([card]);
    expect(card.scrollIntoView).toHaveBeenCalledTimes(scrolls);
  });

  it('OK, gdy element zniknął: bez kliku, a strzałka stawia ring od nowa', () => {
    const clicks = countClicks(everything());
    const play = uia('play-button');
    play.remove();

    expect(ringed()).toEqual([]);
    press('ok');
    expect(clicks()).toEqual([]);
    expect(ringed().map(nameOf)).toEqual(['add-to-my-list']);
  });

  it('element z ringiem zniknął: następna strzałka stawia ring najbliżej w jego rzędzie', () => {
    press('right');
    uia('add-to-my-list').remove();
    // Stare miejsce ma środek x = 653; następna akcja zsuwa się bliżej niż `play-button` (533).
    uia('thumbs-rate-button').getBoundingClientRect = () => rect(640, 506, 100);

    press('right');

    expect(ringed()).toEqual([uia('thumbs-rate-button')]);
  });
});

describe('modal i strona', () => {
  beforeEach(() => startOn(browse));

  it('bez modalu `screen` nie stawia ringu', () => {
    expect(ringed()).toEqual([]);
  });

  it('OK na karcie: modal stawia ring na play-button, a zamknięcie przywraca kartę bez klawisza', async () => {
    const card = cardsOf(rowOf(1))[2]!;
    const clicks = countClicks([card]);
    press('down');
    press('down');
    press('right');
    press('right');
    expect(ringed()).toEqual([card]);

    press('ok');
    expect(clicks()).toEqual([card]);
    expect(ringed()).toEqual([]);

    const modal = openModal();
    await settle();
    expect(ringed().map(nameOf)).toEqual(['play-button']);
    expect(card.style.getPropertyValue('box-shadow')).toBe('');

    modal.remove();
    await settle();
    expect(ringed()).toEqual([card]);
  });

  it('OK na karcie, a potem OK na zamknięciu modalu pilotem: ring wraca na kartę bez klawisza', async () => {
    const card = cardsOf(rowOf(1))[2]!;
    countClicks([card]);
    press('down');
    press('down');
    press('right');
    press('right');
    press('ok');
    const modal = openModal();
    await settle();
    uia('previewModal-closebtn').addEventListener('click', () => modal.remove());
    for (let i = 0; i < 4; i++) press('right');
    expect(ringed().map(nameOf)).toEqual(['previewModal-closebtn']);

    expect(press('ok')).toBe('handled');
    await settle();

    expect(ringed()).toEqual([card]);
  });

  it('modal przed kartą: po zamknięciu i klawiszu nie wraca drugi raz', async () => {
    const card = cardsOf(rowOf(1))[2]!;
    countClicks([card]);
    press('down');
    press('down');
    press('right');
    press('right');
    press('ok');
    const modal = openModal();
    await settle();
    modal.remove();
    await settle();

    press('right');

    expect(ringed()).toEqual([cardsOf(rowOf(1))[3]]);
  });

  it('po przywróceniu ringu pamięć karty jest pusta: kolejny modal bez klawisza nie wraca na kartę', async () => {
    const card = cardsOf(rowOf(1))[2]!;
    countClicks([card]);
    press('down');
    press('down');
    press('right');
    press('right');
    press('ok');
    const first = openModal();
    await settle();
    first.remove();
    await settle();
    expect(ringed()).toEqual([card]);

    const second = openModal();
    await settle();
    second.remove();
    await settle();

    expect(ringed()).toEqual([]);
  });

  it('wypełniony modal bez OK: po zamknięciu strzałka wraca na tę kartę w jej rzędzie, nie na początek strony', async () => {
    const card = cardsOf(rowOf(1))[2]!;
    press('down');
    press('down');
    press('right');
    press('right');
    expect(ringed()).toEqual([card]);

    const modal = openModal();
    await settle();
    expect(ringed().map(nameOf)).toEqual(['play-button']);
    modal.remove();
    await settle();
    expect(ringed()).toEqual([]);

    press('right');

    expect(ringed()).toEqual([card]);
  });

  it('karta z OK poza ekranem przy zamknięciu: bez ringu do klawisza, a klawisz stawia ring w rzędzie tej karty', async () => {
    const card = cardsOf(rowOf(1))[2]!;
    countClicks([card]);
    press('down');
    press('down');
    press('right');
    press('right');
    press('ok');
    const modal = openModal();
    await settle();
    card.getBoundingClientRect = () => rect(-300, 100, 248);

    modal.remove();
    await settle();
    expect(ringed()).toEqual([]);

    press('right');
    expect(ringed()).toHaveLength(1);
    expect(cardsOf(rowOf(1))).toContain(ringed()[0]);
  });

  it('karta z OK usunięta przy zamknięciu: bez ringu do klawisza', async () => {
    const card = cardsOf(rowOf(1))[2]!;
    countClicks([card]);
    press('down');
    press('down');
    press('right');
    press('right');
    press('ok');
    const modal = openModal();
    await settle();
    card.remove();

    modal.remove();
    await settle();

    expect(ringed()).toEqual([]);
  });

  it('modal otwarty myszą przy ringu na karcie: ring z karty przechodzi na play-button', async () => {
    const card = cardsOf(rowOf(0))[0]!;
    press('down');
    expect(ringed()).toEqual([card]);

    openModal();
    await settle();

    expect(ringed().map(nameOf)).toEqual(['play-button']);
  });

  it('OK z ringiem pod modalem, zanim `screen` się odezwał: ring w modalu, bez kliku', () => {
    const card = cardsOf(rowOf(0))[0]!;
    const clicks = countClicks(everything());
    press('down');
    openModal();
    const play = uia('play-button');
    const playClicks = countClicks([play]);

    press('ok');

    expect(clicks()).toEqual([]);
    expect(playClicks()).toEqual([]);
    expect(ringed()).toEqual([play]);
    expect(card.style.getPropertyValue('box-shadow')).toBe('');
  });

  it.each(['up', 'down', 'left', 'right'])('strzałka %s z ringiem pod modalem: ring w modalu', (key) => {
    press('down');
    openModal();

    press(key);

    expect(ringed().map(nameOf)).toEqual(['play-button']);
  });

  it('modal bez przycisku: ring z karty zdjęty, pierwsza strzałka po dorysowaniu stawia go w modalu', async () => {
    const empty = document.createElement('div');
    empty.setAttribute('data-uia', 'modal-motion-container-DETAIL_MODAL');
    press('down');
    document.body.append(empty);
    await settle();
    expect(ringed()).toEqual([]);

    const play = document.createElement('a');
    play.setAttribute('data-uia', 'play-button');
    play.scrollIntoView = vi.fn();
    play.getBoundingClientRect = () => rect(483, 506, 100);
    empty.append(play);

    press('right');

    expect(ringed()).toEqual([play]);
  });

  it('modal serialu: dropdown-toggle, odcinki po jednym w wierszu, karta niżej; ruch jak na stronie', async () => {
    const modal = openModal();
    const dropdown = document.createElement('button');
    dropdown.setAttribute('data-uia', 'dropdown-toggle');
    dropdown.scrollIntoView = vi.fn();
    dropdown.getBoundingClientRect = () => rect(1200, 800, 200);
    modal.insertBefore(dropdown, contentCards()[0]!);
    // Pomiar: odcinki szerokości 947, po jednym w wierszu, a niżej zwykła karta. Karty z `tabindex=-1` nie są celem.
    const targets = contentCards().filter((card) => card.getAttribute('tabindex') !== '-1');
    const lastCard = targets.at(-1)!;
    const episodes = targets.slice(0, -1);
    episodes.forEach((episode, index) => {
      episode.getBoundingClientRect = () => rect(483, 900 + index * 200, 947);
    });
    lastCard.getBoundingClientRect = () => rect(483, 900 + episodes.length * 200, 300);
    await settle();

    press('down');
    expect(ringed().map(nameOf)).toEqual(['dropdown-toggle']);

    for (const target of targets) {
      press('down');
      expect(ringed()).toEqual([target]);
    }

    for (const target of targets.slice(0, -1).reverse()) {
      press('up');
      expect(ringed()).toEqual([target]);
    }

    press('up');
    expect(ringed().map(nameOf)).toEqual(['dropdown-toggle']);
    press('up');
    // Środek dropdown (x = 1300) jest najbliżej zamknięcia (1013), ostatniej akcji w wierszu.
    expect(ringed().map(nameOf)).toEqual(['previewModal-closebtn']);
  });

  describe('menu sezonów', () => {
    /** Toggle i menu jak w pomiarze: klik w toggle otwiera albo zamyka listę, a zwykły `click()` na pozycji wybiera sezon i ją zamyka. */
    function withSeasonMenu(modal: HTMLElement) {
      const toggle = document.createElement('button');
      toggle.setAttribute('data-uia', 'dropdown-toggle');
      toggle.setAttribute('aria-expanded', 'false');
      toggle.scrollIntoView = vi.fn();
      toggle.getBoundingClientRect = () => rect(1200, 800, 200);
      modal.insertBefore(toggle, contentCards()[0]!);

      const items: HTMLElement[] = [];
      const picked: HTMLElement[] = [];
      const menu = document.createElement('ul');
      menu.setAttribute('data-uia', 'dropdown-menu');
      // Trzecia pozycja wystaje poza listę, a dalej jest celem.
      [850, 900, 3000].forEach((top) => {
        const item = document.createElement('li');
        item.setAttribute('data-uia', 'dropdown-menu-item');
        item.scrollIntoView = vi.fn();
        item.getBoundingClientRect = () => rect(1200, top, 200);
        item.addEventListener('click', () => {
          picked.push(item);
          menu.remove();
          toggle.setAttribute('aria-expanded', 'false');
        });
        menu.append(item);
        items.push(item);
      });
      toggle.addEventListener('click', () => {
        if (toggle.getAttribute('aria-expanded') === 'true') {
          menu.remove();
          toggle.setAttribute('aria-expanded', 'false');
          return;
        }
        modal.append(menu);
        toggle.setAttribute('aria-expanded', 'true');
      });
      return { toggle, items, picked, menu };
    }

    async function openedOnToggle() {
      const modal = openModal();
      const season = withSeasonMenu(modal);
      await settle();
      press('down');
      expect(ringed()).toEqual([season.toggle]);
      press('ok');
      expect(season.toggle.getAttribute('aria-expanded')).toBe('true');
      expect(ringed()).toEqual([season.toggle]);
      return { modal, ...season };
    }

    it('dół z toggle stawia ring na pierwszej pozycji', async () => {
      const { items } = await openedOnToggle();

      press('down');

      expect(ringed()).toEqual([items[0]]);
    });

    it.each(['up', 'left', 'right'])('strzałka %s z toggle stoi', async (key) => {
      const { toggle } = await openedOnToggle();

      press(key);

      expect(ringed()).toEqual([toggle]);
    });

    it('otwarte menu: toggle i pozycje, po jednej w rzędzie, a krawędzie stoją', async () => {
      const { toggle, items } = await openedOnToggle();
      press('down');

      press('down');
      expect(ringed()).toEqual([items[1]]);
      press('down');
      expect(ringed()).toEqual([items[2]]);
      expect(items[2]!.scrollIntoView).toHaveBeenCalledExactlyOnceWith({ block: 'center', inline: 'nearest' });
      press('down');
      expect(ringed()).toEqual([items[2]]);
      press('left');
      press('right');
      expect(ringed()).toEqual([items[2]]);

      press('up');
      press('up');
      expect(ringed()).toEqual([items[0]]);
      press('up');
      expect(ringed()).toEqual([toggle]);
      press('up');
      expect(ringed()).toEqual([toggle]);
    });

    it('wyjście bez wyboru: góra na toggle i OK zamyka menu, sezon się nie zmienia, ring zostaje', async () => {
      const { toggle, picked, menu } = await openedOnToggle();
      press('down');
      press('up');
      expect(ringed()).toEqual([toggle]);

      expect(press('ok')).toBe('handled');

      expect(picked).toEqual([]);
      expect(menu.isConnected).toBe(false);
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      expect(ringed()).toEqual([toggle]);

      press('down');
      expect(ringed()).toEqual([contentCards()[2]]);
    });

    it('otwarty toggle bez pozycji: ring zostaje, a OK zamyka menu', async () => {
      const { toggle, menu } = await openedOnToggle();
      menu.replaceChildren();

      for (const key of ['down', 'up', 'left', 'right']) {
        press(key);
        expect(ringed()).toEqual([toggle]);
      }

      press('ok');
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      expect(ringed()).toEqual([toggle]);
    });

    it('menu otwarte myszą przy ringu na akcji: strzałka stawia ring na toggle, bez przesunięcia', async () => {
      const modal = openModal();
      const { toggle } = withSeasonMenu(modal);
      await settle();
      expect(ringed().map(nameOf)).toEqual(['play-button']);
      toggle.click();

      press('down');

      expect(ringed()).toEqual([toggle]);
    });

    it('OK na pozycji: jeden klik, menu znika, ring na toggle, a dalej ruch po treści modalu', async () => {
      const { toggle, items, picked, menu } = await openedOnToggle();
      press('down');
      press('down');

      expect(press('ok')).toBe('handled');

      expect(picked).toEqual([items[1]]);
      expect(menu.isConnected).toBe(false);
      expect(ringed()).toEqual([toggle]);

      press('down');
      expect(ringed()).toEqual([contentCards()[2]]);
    });

    it('menu zamknięte: pozycje nie są celem, nawet gdy zostały w DOM', async () => {
      const modal = openModal();
      const { toggle, items, menu } = withSeasonMenu(modal);
      modal.append(menu);
      await settle();

      for (const key of ['down', 'down', 'up', 'up', 'down']) {
        press(key);
        expect(items).not.toContain(ringed()[0]);
      }
      expect(ringed()).toEqual([toggle]);
    });

    it('OK na zwykłej akcji przy otwartym menu nie stawia ringu na toggle', async () => {
      const modal = openModal();
      const { toggle } = withSeasonMenu(modal);
      await settle();
      countClicks([uia('play-button')]);
      toggle.click();
      expect(toggle.getAttribute('aria-expanded')).toBe('true');

      press('ok');

      expect(ringed()).toEqual([uia('play-button')]);
      expect(toggle.style.getPropertyValue('box-shadow')).toBe('');
    });
  });

  it('błąd z modalem w DOM: `screen` nie stawia ringu w modalu', async () => {
    const error = document.createElement('div');
    error.className = 'error-page';
    document.body.append(error);
    openModal();
    await settle();

    expect(ringed()).toEqual([]);
  });

  it('brak zmiany układu: te same węzły i outerHTML bez atrybutu style', async () => {
    const strip = () => {
      const copy = document.documentElement.cloneNode(true) as HTMLElement;
      for (const element of copy.querySelectorAll('[style]')) element.removeAttribute('style');
      return copy.outerHTML;
    };
    openModal();
    const nodes = everything();
    const before = strip();
    await settle();

    for (const key of ['right', 'right', 'down', 'right', 'down', 'up', 'left', 'up']) press(key);

    expect(everything()).toEqual(nodes);
    expect(strip()).toBe(before);
    expect(document.activeElement).toBe(document.body);
  });
});
