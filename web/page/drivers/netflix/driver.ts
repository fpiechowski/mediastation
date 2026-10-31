// ServiceDriver Netflixa (AD-6): selektory i mapa klawiszy `/browse`; ring rysuje silnik PageRuntime.
// Lewo i prawo chodzą po widocznych kartach jednego rzędu, a OK klika kartę z fokusem. Reszta należy do kolejnych wpisów.
import type { ServiceDriver } from '../../runtime/driver';

const ROW = '[data-uia^="carousel-row-section"]';
const CARD = 'a[data-uia$="-card"]';
const MODAL = '[data-uia="modal-motion-container-DETAIL_MODAL"]';

/** Karta w całości w poziomie na ekranie; pionu nie sprawdzamy, bo `set` przewija wiersz do środka. */
function visibleCards(row: Element, viewportWidth: number): HTMLElement[] {
  return Array.from(row.querySelectorAll<HTMLElement>(CARD)).filter((card) => {
    const { left, right, width } = card.getBoundingClientRect();
    return width > 0 && left >= 0 && right <= viewportWidth;
  });
}

function firstRowWithCards(document: Document, viewportWidth: number): HTMLElement[] {
  for (const row of document.querySelectorAll(ROW)) {
    const cards = visibleCards(row, viewportWidth);
    if (cards.length > 0) return cards;
  }
  return [];
}

// Karta kliknięta przez OK: pierwszy klawisz po zamknięciu modalu wraca na nią, a nie na początek strony.
let clicked: HTMLElement | null = null;

export const netflixDriver: ServiceDriver = {
  onAction(key, { document, viewportWidth, focus }) {
    if (document.querySelector(MODAL)) {
      focus.set(null);
      return;
    }

    const focused = focus.current();
    if (key === 'ok' && focused !== null) {
      focused.click();
      clicked = focused;
      // Modal pojawia się później i przykrywa kartę, a ring nie może zostać pod nim do następnego klawisza.
      focus.set(null);
      return;
    }

    const remembered = clicked;
    clicked = null;
    if (focused === null && remembered?.isConnected) {
      const home = remembered.closest(ROW);
      if (home && visibleCards(home, viewportWidth()).includes(remembered)) {
        focus.set(remembered);
        return;
      }
    }

    const row = focused?.closest(ROW);
    const targets = row ? visibleCards(row, viewportWidth()) : firstRowWithCards(document, viewportWidth());
    focus.step(targets, key === 'right' ? 1 : key === 'left' ? -1 : 0);
  },
};
