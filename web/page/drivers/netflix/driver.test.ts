// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { start, type PageConfig, type PageRuntime } from '../../runtime/runtime';
import { netflixDriver } from './driver';
import fixture from './fixtures/browse.html?raw';

const VIEWPORT = 1920;
const CARD_X = 60;
const CARD_STEP = 256;
const CARD_WIDTH = 248;

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

const rows = () => [...document.querySelectorAll('section')];
const cardsOf = (row: Element) => [...row.querySelectorAll<HTMLElement>('a[data-uia$="-card"]')];
const allCards = () => rows().flatMap(cardsOf);
const ringed = () => allCards().filter((card) => card.style.getPropertyValue('box-shadow') !== '');

/** jsdom nie liczy układu: x wynika z pozycji karty w wierszu, jak w pomiarze (x = 60, co 256, szerokość 248). */
function layout(): void {
  for (const row of rows()) {
    cardsOf(row).forEach((card, index) => {
      const left = CARD_X + index * CARD_STEP;
      card.getBoundingClientRect = () => ({ left, right: left + CARD_WIDTH, width: CARD_WIDTH, top: 0 }) as DOMRect;
      card.scrollIntoView = vi.fn();
    });
  }
}

function hide(card: HTMLElement, rect: { left: number; right: number; width: number }): void {
  card.getBoundingClientRect = () => rect as DOMRect;
}

function openModal(): HTMLElement {
  const modal = document.createElement('div');
  modal.setAttribute('data-uia', 'modal-motion-container-DETAIL_MODAL');
  document.body.append(modal);
  return modal;
}

function countClicks(cards: HTMLElement[]): () => HTMLElement[] {
  const clicked: HTMLElement[] = [];
  for (const card of cards) {
    card.addEventListener('click', (event) => {
      event.preventDefault();
      clicked.push(card);
    });
  }
  return () => clicked;
}

let runtime: PageRuntime;
let next = 0;
const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `a-${next++}`, payload: { key, repeat: false } }));

beforeEach(() => {
  document.documentElement.innerHTML = new DOMParser().parseFromString(fixture, 'text/html').documentElement.innerHTML;
  window.innerWidth = VIEWPORT;
  layout();
  runtime = start(config, window, { netflix: netflixDriver })!;
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe('driver netflix na fixture /browse', () => {
  it.each(['up', 'down', 'left', 'right'])('pierwsza strzałka %s stawia ring na pierwszej karcie pierwszego rzędu i przewija', (key) => {
    const first = cardsOf(rows()[0]!)[0]!;

    expect(press(key)).toBe('handled');

    expect(ringed()).toEqual([first]);
    expect(first.scrollIntoView).toHaveBeenCalledExactlyOnceWith({ block: 'center', inline: 'nearest' });
  });

  it('pierwszy rząd bez widocznej karty: drugi rząd', () => {
    for (const card of cardsOf(rows()[0]!)) hide(card, { left: 0, right: 0, width: 0 });

    press('right');

    expect(ringed()).toEqual([cardsOf(rows()[1]!)[0]]);
  });

  it('dół i góra: sąsiedni rząd, najbliżej w poziomie, przewija wiersz', () => {
    const [first, second] = [cardsOf(rows()[0]!), cardsOf(rows()[1]!)];
    press('up');
    press('right');

    press('down');
    expect(ringed()).toEqual([second[1]]);
    expect(second[1]!.scrollIntoView).toHaveBeenCalledExactlyOnceWith({ block: 'center', inline: 'nearest' });

    press('up');
    expect(ringed()).toEqual([first[1]]);
  });

  it('góra w pierwszym i dół w ostatnim rzędzie: ring stoi, handled', () => {
    document.querySelector('[data-uia="navigation"]')!.remove();
    const first = cardsOf(rows()[0]!)[0];
    const last = cardsOf(rows()[2]!)[0];
    press('up');
    expect(press('up')).toBe('handled');
    expect(ringed()).toEqual([first]);

    press('down');
    press('down');
    expect(press('down')).toBe('handled');
    expect(ringed()).toEqual([last]);
  });

  it('prawo i lewo chodzą po kartach jednego rzędu, jeden ring naraz', () => {
    const [first, second] = cardsOf(rows()[0]!);

    press('up');
    press('right');
    expect(ringed()).toEqual([second]);
    expect(first!.style.getPropertyValue('box-shadow')).toBe('');

    press('left');
    expect(ringed()).toEqual([first]);
    expect(second!.style.getPropertyValue('box-shadow')).toBe('');
  });

  it('krawędź: ring stoi, wynik handled', () => {
    const [first, second] = cardsOf(rows()[0]!);

    press('up');
    expect(press('left')).toBe('handled');
    expect(ringed()).toEqual([first]);

    press('right');
    expect(press('right')).toBe('handled');
    expect(ringed()).toEqual([second]);
  });

  it('ostatnia widoczna karta to krawędź przy przycisku szerokości 0: karta z right > innerWidth nie jest celem, bez kliku', () => {
    const row = rows()[1]!;
    const cards = cardsOf(row);
    const button = row.querySelector<HTMLElement>('[data-uia="carousel-hawkins-right-button"]')!;
    const click = vi.spyOn(button, 'click');
    for (const card of cardsOf(rows()[0]!)) hide(card, { left: 0, right: 0, width: 0 });

    // Przy x = 60 co 256 siódma karta (index 6) kończy się na 1844, ósma na 2100.
    for (let i = 0; i < 12; i++) press('right');

    expect(ringed()).toEqual([cards[6]]);
    expect(click).not.toHaveBeenCalled();
  });

  it.each([
    ['left < 0', { left: -10, right: 238, width: 248 }],
    ['right > innerWidth', { left: 1800, right: VIEWPORT + 1, width: 248 }],
    ['width 0', { left: 316, right: 316, width: 0 }],
  ])('karta poza ekranem (%s) nie jest celem', (_name, rect) => {
    const [first, second] = cardsOf(rows()[0]!);
    hide(first!, rect);

    press('up');

    expect(ringed()).toEqual([second]);
  });

  it('OK z fokusem klika dokładnie raz tę kartę i zdejmuje ring', () => {
    const [, second] = cardsOf(rows()[0]!);
    const clicked = countClicks(allCards());
    press('up');
    press('right');

    expect(press('ok')).toBe('handled');

    expect(clicked()).toEqual([second]);
    expect(ringed()).toEqual([]);
  });

  it('OK bez fokusu stawia ring i nie klika', () => {
    const clicked = countClicks(allCards());

    expect(press('ok')).toBe('handled');

    expect(clicked()).toEqual([]);
    expect(ringed()).toEqual([cardsOf(rows()[0]!)[0]]);
  });

  it.each(['up', 'down', 'left', 'right', 'ok'])('otwarty modal bez celów: %s bez kliknięcia, ring zdjęty', (key) => {
    const clicked = countClicks(allCards());
    press('up');
    openModal();

    expect(press(key)).toBe('handled');

    expect(clicked()).toEqual([]);
    expect(ringed()).toEqual([]);
  });

  it('modal bez fokusu nie stawia ringu', () => {
    openModal();

    press('right');

    expect(ringed()).toEqual([]);
  });

  // OK na drugiej karcie pierwszego rzędu, modal otwarty i obsłużona strzałka przy modalu.
  function openFromSecondCard() {
    const clicks = countClicks(allCards());
    const card = cardsOf(rows()[0]!)[1]!;
    press('up');
    press('right');
    press('ok');
    const modal = openModal();
    press('right');
    return { card, modal, clicks };
  }

  it('po zamknięciu modalu strzałka wraca na klikniętą kartę, a kolejna już nią chodzi', () => {
    const { card, modal } = openFromSecondCard();
    modal.remove();

    expect(ringed()).toEqual([]);
    press('right');
    expect(ringed()).toEqual([card]);

    press('left');
    expect(ringed()).toEqual([cardsOf(rows()[0]!)[0]]);
  });

  it('po zamknięciu modalu OK tylko przywraca ring na klikniętej karcie, bez kliku', () => {
    const { card, modal, clicks } = openFromSecondCard();
    modal.remove();

    press('ok');

    expect(ringed()).toEqual([card]);
    expect(clicks()).toEqual([card]);
  });

  it('kliknięta karta zniknęła: strzałka wraca na pierwszy rząd', () => {
    const { card, modal } = openFromSecondCard();
    card.remove();
    modal.remove();

    press('right');

    expect(ringed()).toEqual([cardsOf(rows()[0]!)[0]]);
  });

  it('kliknięta karta poza ekranem: strzałka wraca na pierwszy rząd', () => {
    const { card, modal } = openFromSecondCard();
    hide(card, { left: 0, right: 0, width: 0 });
    modal.remove();

    press('right');

    expect(ringed()).toEqual([cardsOf(rows()[0]!)[0]]);
  });

  it('modal bez kliku przez OK: po zamknięciu strzałka stawia ring na pierwszej karcie', () => {
    press('up');
    const modal = openModal();
    press('right');
    modal.remove();

    press('right');

    expect(ringed()).toEqual([cardsOf(rows()[0]!)[0]]);
  });

  it('kliknięta karta w drugim rzędzie: ring wraca tam, choć pierwszy rząd jest już widoczny', () => {
    countClicks(allCards());
    for (const card of cardsOf(rows()[0]!)) hide(card, { left: 0, right: 0, width: 0 });
    const card = cardsOf(rows()[1]!)[1]!;
    press('up');
    press('right');
    press('ok');
    const modal = openModal();
    press('right');
    layout();
    modal.remove();

    press('right');

    expect(ringed()).toEqual([card]);
  });

  it('pamięć klikniętej karty działa raz: po modalu bez celów i bez OK ring wraca na bieżącą pozycję, a nie na kartę z OK', () => {
    const { card, modal } = openFromSecondCard();
    modal.remove();
    press('right');
    expect(ringed()).toEqual([card]);
    press('left');
    const first = cardsOf(rows()[0]!)[0];
    expect(ringed()).toEqual([first]);
    const next = openModal();
    press('right');
    next.remove();

    press('right');

    expect(ringed()).toEqual([first]);
  });

  it('modal bez celów i bez OK nie gubi pozycji w drugim rzędzie; wypełniony modal sprawdza focus-modal.test.ts', () => {
    const { modal } = openFromSecondCard();
    modal.remove();
    press('right');
    press('down');
    const reached = cardsOf(rows()[1]!)[1];
    expect(ringed()).toEqual([reached]);
    const next = openModal();
    press('right');
    next.remove();

    press('right');

    expect(ringed()).toEqual([reached]);
  });

  it('div[role=dialog] bez data-uia nie jest modalem', () => {
    const dialog = document.createElement('div');
    dialog.setAttribute('role', 'dialog');
    dialog.setAttribute('aria-modal', 'true');
    document.body.append(dialog);

    press('up');

    expect(ringed()).toHaveLength(1);
  });

  it('karta usunięta: strzałka działa jak bez fokusu', () => {
    const [first, second] = cardsOf(rows()[0]!);
    press('up');
    press('right');
    second!.remove();

    expect(press('left')).toBe('handled');

    expect(ringed()).toEqual([first]);
  });

  it('karta usunięta: OK tylko stawia ring', () => {
    const [first] = cardsOf(rows()[0]!);
    const clicked = countClicks(allCards());
    press('up');
    first!.remove();

    expect(press('ok')).toBe('handled');

    expect(clicked()).toEqual([]);
    expect(ringed()).toEqual([cardsOf(rows()[0]!)[0]]);
  });

  it.each(['up', 'ok'])('brak kart: %s nic nie robi, wynik handled', (key) => {
    document.body.replaceChildren();

    expect(press(key)).toBe('handled');
  });

  it('wiersz z fokusem traci wszystkie karty z ekranu: ring idzie do pierwszego rzędu z widoczną kartą', () => {
    const [first, second] = cardsOf(rows()[0]!);
    press('up');
    for (const card of [first!, second!]) hide(card, { left: 0, right: 0, width: 0 });

    press('right');

    expect(ringed()).toEqual([cardsOf(rows()[1]!)[0]]);
  });

  it('żaden rząd nie ma widocznej karty: ring zdjęty', () => {
    document.querySelector('[data-uia="navigation"]')!.remove();
    press('up');
    for (const card of allCards()) hide(card, { left: 0, right: 0, width: 0 });

    press('right');

    expect(ringed()).toEqual([]);
  });

  it('rząd bez widocznej karty przy dole: pomija go', () => {
    press('up');
    for (const card of cardsOf(rows()[1]!)) hide(card, { left: 2000, right: 2248, width: 248 });

    press('down');

    expect(ringed()).toEqual([cardsOf(rows()[2]!)[0]]);
  });

  it('karta z ringiem przesunięta poza ekran: pierwsza widoczna w jej rzędzie, bez przesunięcia', () => {
    const cards = cardsOf(rows()[1]!);
    press('down');
    press('down');
    press('right');
    press('right');
    hide(cards[2]!, { left: -500, right: -252, width: 248 });
    hide(cards[0]!, { left: -1000, right: -752, width: 248 });

    press('right');

    expect(ringed()).toEqual([cards[1]]);
  });

  it('karta usunięta: strzałka w tym rzędzie najbliżej starego x, nie na początku strony', () => {
    const cards = cardsOf(rows()[1]!);
    press('down');
    press('down');
    press('right');
    press('right');
    cards[2]!.remove();
    // Następne karty wskakują na jej miejsce.
    for (const [index, card] of cards.slice(3).entries()) {
      const left = CARD_X + (index + 2) * CARD_STEP;
      hide(card, { left, right: left + CARD_WIDTH, width: CARD_WIDTH });
    }

    press('down');

    expect(ringed()).toEqual([cards[3]]);
  });

  describe('passesRawKeys', () => {
    const passes = (pathname: string) => netflixDriver.passesRawKeys({ document, location: { pathname } });

    it.each(['/watch', '/watch/1', '/pl/watch/1', '/en-us/watch/1', '/WATCH/1'])('%s przechodzi', (path) => {
      expect(passes(path)).toBe(true);
    });

    it.each(['/browse', '/title/1', '/search', '/', '/pl/browse', '/watchlist', '/browse/watch/1'])('%s nie przechodzi', (path) => {
      expect(passes(path)).toBe(false);
    });
  });

  describe('holdsPause', () => {
    const holds = (pathname: string) => netflixDriver.holdsPause!({ document, location: { pathname } });

    it.each(['/watch', '/watch/1', '/pl/watch/1', '/en-us/watch/1', '/WATCH/1'])('%s trzyma', (path) => {
      expect(holds(path)).toBe(true);
    });

    it.each(['/browse', '/title/1', '/search', '/', '/pl/browse', '/watchlist', '/browse/watch/1'])('%s nie trzyma', (path) => {
      expect(holds(path)).toBe(false);
    });
  });

  describe('karuzela: przewijanie przyciskiem', () => {
    const PAGE = 7;
    const SETTLE_MS = 810;
    let clock = 0;
    let visibleFrom: HTMLElement;
    let settling: Array<{ at: number; run: () => void }>;
    let row: HTMLElement;
    let rightButton: HTMLElement;
    let leftButton: HTMLElement;
    let clicks: Record<'left' | 'right', number>;

    const items = () => cardsOf(row);
    const ringIndex = () => items().indexOf(ringed()[0]!);

    /** Karuzela jak w pomiarze: 13 kart, klik zmienia okno po ~810 ms, a po ~1 s karty dochodzą po obu stronach. */
    function card(): HTMLElement {
      const element = document.createElement('a');
      element.setAttribute('data-uia', 'standard-card');
      element.setAttribute('href', '/browse?jbv=1');
      element.scrollIntoView = vi.fn();
      element.getBoundingClientRect = () => {
        const list = items();
        const left = CARD_X + (list.indexOf(element) - list.indexOf(visibleFrom)) * CARD_STEP;
        return { left, right: left + CARD_WIDTH, width: CARD_WIDTH, top: 0 } as DOMRect;
      };
      return element;
    }

    function tick(ms: number): void {
      clock += ms;
      for (const pending of settling.filter(({ at }) => at <= clock)) pending.run();
      settling = settling.filter(({ at }) => at > clock);
    }

    function clickOf(side: 'left' | 'right'): void {
      clicks[side] += 1;
      const list = items();
      const target = list[list.indexOf(visibleFrom) + (side === 'right' ? PAGE : -PAGE)];
      settling.push({
        at: clock + SETTLE_MS,
        run: () => {
          if (target) visibleFrom = target;
          leftButton.getBoundingClientRect = () => ({ left: 0, right: 28, width: 28 }) as DOMRect;
        },
      });
      settling.push({
        at: clock + 1000,
        run: () => {
          const scroller = row.querySelector('[data-uia="carousel-scroller"]')!;
          const first = items()[0]!;
          for (let i = 0; i < 4; i++) scroller.insertBefore(card(), first);
          for (let i = 0; i < 5; i++) scroller.insertBefore(card(), rightButton);
        },
      });
    }

    beforeEach(() => {
      clock = 0;
      settling = [];
      clicks = { left: 0, right: 0 };
      vi.spyOn(window.performance, 'now').mockImplementation(() => clock);
      row = rows()[1]!;
      rightButton = row.querySelector<HTMLElement>('[data-uia="carousel-hawkins-right-button"]')!;
      leftButton = row.querySelector<HTMLElement>('[data-uia="carousel-hawkins-left-button"]')!;
      const scroller = row.querySelector('[data-uia="carousel-scroller"]')!;
      for (const old of items()) old.remove();
      for (let i = 0; i < 13; i++) scroller.insertBefore(card(), rightButton);
      visibleFrom = items()[0]!;
      rightButton.getBoundingClientRect = () => ({ left: 1892, right: 1920, width: 28 }) as DOMRect;
      leftButton.getBoundingClientRect = () => ({ left: 0, right: 0, width: 0 }) as DOMRect;
      rightButton.addEventListener('click', () => clickOf('right'));
      leftButton.addEventListener('click', () => clickOf('left'));
      press('down');
      press('down');
    });

    it('prawo za krawędź: jeden klik przycisku rzędu z ringiem i ring od razu na następnej karcie', () => {
      for (let i = 0; i < 6; i++) press('right');
      expect(ringIndex()).toBe(6);
      expect(clicks.right).toBe(0);

      press('right');

      expect(clicks.right).toBe(1);
      expect(ringIndex()).toBe(7);
      expect(ringed()).toHaveLength(1);
    });

    it('w trakcie przewijania: bez drugiego kliku, a koniec okna stoi', () => {
      for (let i = 0; i < 7; i++) press('right');

      // Karty 8-13 z 13, bo przed kliknięciem nie ma jeszcze czternastej: okno ma 6 kart i kończy się na ostatniej.
      for (let i = 0; i < 8; i++) {
        tick(100);
        expect(press('right')).toBe('handled');
      }

      expect(clicks.right).toBe(1);
      expect(ringIndex()).toBe(12);
    });

    it('lewo za krawędź: klik przycisku, ring na poprzedniej karcie, także tuż po pierwszym przejściu', () => {
      for (let i = 0; i < 7; i++) press('right');
      const crossed = ringed()[0]!;
      tick(1200);
      expect(ringed()).toEqual([crossed]);

      press('left');

      expect(clicks.left).toBe(1);
      expect(items().indexOf(ringed()[0]!)).toBe(items().indexOf(crossed) - 1);
    });

    it('lewy przycisk szerokości 0: poprzednia karta poza ekranem daje stop, bez kliku', () => {
      visibleFrom = items()[3]!;
      press('right');
      // Karta pod ringiem wyszła poza ekran, więc pierwsza widoczna; dalej lewo jest za krawędzią.
      expect(ringIndex()).toBe(3);

      press('left');

      expect(clicks.left).toBe(0);
      expect(ringIndex()).toBe(3);
    });

    // Oczekiwana odległość od karty startowej: co 120 ms ring stoi 3 razy na końcu pierwszego okna (6 kart z 13), a co 300 ms nie stoi.
    it.each([
      [120, 17],
      [300, 20],
    ])('seria 20 x right co %i ms po rzędzie 13 kart: po kolei, okno po oknie, jeden ring, zawsze handled, karta o %i dalej', (interval, distance) => {
      const start = ringed()[0]!;
      let previous: HTMLElement | null = null;
      for (let i = 0; i < 20; i++) {
        expect(press('right')).toBe('handled');
        const list = ringed();
        expect(list).toHaveLength(1);
        const now = list[0]!;
        // Kolejna karta w DOM albo stoi na końcu okna; nigdy skok ani cofnięcie.
        if (previous !== null && now !== previous) expect(items().indexOf(now)).toBe(items().indexOf(previous) + 1);
        previous = now;
        tick(interval);
      }
      tick(1200);

      expect(ringed()).toHaveLength(1);
      const end = ringed()[0]!;
      expect(items().indexOf(end) - items().indexOf(start)).toBe(distance);
      const { left, right } = end.getBoundingClientRect();
      expect(left).toBeGreaterThanOrEqual(0);
      expect(right).toBeLessThanOrEqual(VIEWPORT);
      expect(clicks.right).toBe(2);
      expect(clicks.left).toBe(0);
    });

    it('góra i dół w trakcie przewijania: ruch do sąsiedniego rzędu', () => {
      for (let i = 0; i < 7; i++) press('right');
      tick(100);

      press('down');
      expect(cardsOf(rows()[2]!)).toContain(ringed()[0]);

      press('up');
      expect(items()).toContain(ringed()[0]);
      expect(clicks.right).toBe(1);
    });

    it('brak zmiany układu: te same węzły i outerHTML bez atrybutu style', () => {
      const strip = () => {
        const copy = document.documentElement.cloneNode(true) as HTMLElement;
        for (const element of copy.querySelectorAll('[style]')) element.removeAttribute('style');
        return copy.outerHTML;
      };
      const nodes = [...document.querySelectorAll('*')];
      const before = strip();

      for (const key of ['right', 'right', 'up', 'right', 'down', 'left', 'down', 'up']) press(key);

      expect([...document.querySelectorAll('*')]).toEqual(nodes);
      expect(strip()).toBe(before);
      expect(document.activeElement).toBe(document.body);
    });
  });

  it('nie zostawia wiersza w console.info', () => {
    const info = vi.spyOn(window.console, 'info');
    countClicks(allCards());

    for (const key of ['up', 'right', 'ok']) press(key);

    expect(info).not.toHaveBeenCalled();
  });
});
