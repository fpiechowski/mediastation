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
      card.getBoundingClientRect = () => ({ left, right: left + CARD_WIDTH, width: CARD_WIDTH }) as DOMRect;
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
const press = (key: string) => runtime.deliver(JSON.stringify({ v: 1, type: 'action', id: `a-${next++}`, payload: { key } }));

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

  it('ostatnia widoczna karta to krawędź: karta z right > innerWidth nie jest celem', () => {
    const row = rows()[1]!;
    const cards = cardsOf(row);
    for (const card of cardsOf(rows()[0]!)) hide(card, { left: 0, right: 0, width: 0 });

    // Przy x = 60 co 256 siódma karta (index 6) kończy się na 1844, ósma na 2100.
    for (let i = 0; i < 12; i++) press('right');

    expect(ringed()).toEqual([cards[6]]);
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

  it.each(['up', 'down'])('%s z fokusem: ring stoi', (key) => {
    const [, second] = cardsOf(rows()[0]!);
    press('up');
    press('right');

    expect(press(key)).toBe('handled');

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

  it.each(['up', 'down', 'left', 'right', 'ok'])('otwarty modal: %s bez kliknięcia i ruchu, ring zdjęty', (key) => {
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

  it('pamięć klikniętej karty działa raz: kolejny modal bez OK wraca na pierwszą kartę', () => {
    const { modal } = openFromSecondCard();
    modal.remove();
    press('right');
    const next = openModal();
    press('right');
    next.remove();

    press('right');

    expect(ringed()).toEqual([cardsOf(rows()[0]!)[0]]);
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

  it('wiersz z fokusem traci wszystkie karty z ekranu: ring zdjęty', () => {
    const [first, second] = cardsOf(rows()[0]!);
    press('up');
    for (const card of [first!, second!]) hide(card, { left: 0, right: 0, width: 0 });

    press('right');

    expect(ringed()).toEqual([]);
  });

  it('nie zostawia wiersza w console.info', () => {
    const info = vi.spyOn(window.console, 'info');
    countClicks(allCards());

    for (const key of ['up', 'right', 'ok']) press(key);

    expect(info).not.toHaveBeenCalled();
  });
});
