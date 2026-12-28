// Geometria Home bez DOM (DESIGN.md → Layout & Spacing, focus-ring): rząd kafelków w title-safe.

export const SCREEN_WIDTH = 1920;
/** `contentTop` of DESIGN.md: the settings pane starts here (`--tabs-top`). */
export const PANE_TOP = 172;
/** The settings pane (DESIGN.md → settings-frame): from `contentTop` to the title-safe edge of the 1080 px screen. */
export const PANE_HEIGHT = 1080 - PANE_TOP - 54;
export const ROW_HEIGHT = 96;
export const ROW_GAP = 12;
export const GROUP_LABEL_HEIGHT = 44;
/** The top edge of the on-screen keyboard with its extra row (mockup key-text-entry.html), and the space that a field keeps above it. */
export const KEYBOARD_TOP = 610;
export const FIELD_GAP = 12;
/** The hint above the list in the move mode (`.pane-note`); it does not scroll. */
export const NOTE_HEIGHT = 44;
/** title-safe-x: 5% szerokości. */
export const TITLE_SAFE_X = 96;
export const GUTTER = 112;
export const TILE_WIDTH = 544;
export const TILE_GAP = 48;
/** focus-ring: skala kafelka w fokusie i grubość obrysu (obrys skaluje się razem z kafelkiem). */
export const FOCUS_SCALE = 1.08;
export const FOCUS_OUTLINE = 5;

/** Ile kafelek w fokusie wystaje poza swój prostokąt spoczynkowy na każdą stronę (skala + skalowany obrys). */
export const FOCUS_OVERHANG = ((FOCUS_SCALE - 1) * TILE_WIDTH) / 2 + FOCUS_OUTLINE * FOCUS_SCALE;

/**
 * Przesunięcie poziome rzędu (px), przy którym kafelek o indeksie `index` w fokusie (po skali i z obrysem) mieści się
 * w [TITLE_SAFE_X, SCREEN_WIDTH − TITLE_SAFE_X]. Najmniejsze co do modułu: gdy mieści się bez przesunięcia, 0.
 * `count` to liczba kafelków w rzędzie (indeks poza zakresem jest ucinany do rzędu).
 */
export function rowOffset(index: number, count: number): number {
  if (count <= 0) return 0;
  const i = Math.min(Math.max(0, Math.trunc(index)), count - 1);
  const left = GUTTER + i * (TILE_WIDTH + TILE_GAP) - FOCUS_OVERHANG;
  const right = GUTTER + i * (TILE_WIDTH + TILE_GAP) + TILE_WIDTH + FOCUS_OVERHANG;
  // Zaokrąglenia w stronę wnętrza ramki, żeby wynik nigdy nie wyszedł poza title-safe.
  const min = Math.ceil(TITLE_SAFE_X - left);
  const max = Math.floor(SCREEN_WIDTH - TITLE_SAFE_X - right);
  // Najbliższe 0 przesunięcie z przedziału [min, max] (niepusty: kafelek z obrysem jest węższy niż ramka).
  return Math.min(Math.max(0, min), max) || 0;
}

/** The grid of covers (DESIGN.md → cover-grid, cover-tile): from `appsTop`, six columns of 240×320. */
export const APPS_TOP = 292;
export const COVER_HEIGHT = 320;
/** From the top of a cover to the bottom of its name under the focused cover: the cover, the gap, the line and the shift of the name. */
export const COVER_ROW_EXTENT = COVER_HEIGHT + 14 + 34 + 12;
export const COVER_ROW_STEP = COVER_HEIGHT + 14 + 34 + 40;
/** title-safe-y: 5% of the height. */
export const TITLE_SAFE_Y = 54;
export const SCREEN_HEIGHT = 1080;

/** The vertical shift (px, zero or negative) of the grid that keeps the row `row` of covers with its name in title-safe. */
export function gridOffset(row: number): number {
  return Math.min(0, SCREEN_HEIGHT - TITLE_SAFE_Y - (APPS_TOP + row * COVER_ROW_STEP + COVER_ROW_EXTENT));
}

/** The vertical shift (px, zero or negative) that keeps the row of an open text field above the on-screen keyboard. */
export function fieldShift(rowTop: number): number {
  return Math.min(0, KEYBOARD_TOP - FIELD_GAP - (rowTop + ROW_HEIGHT));
}

/** The vertical shift (px, zero or negative) of a list without group captions that keeps the row `index` in the pane. */
export function rowsOffset(index: number, height: number = PANE_HEIGHT): number {
  return Math.min(0, height - (index * (ROW_HEIGHT + ROW_GAP) + ROW_HEIGHT));
}

/**
 * The vertical shift (px, zero or negative) of the tile list that keeps the focused row in the pane. `groups` is the number of rows of each
 * group with its label; `index` counts the rows through all groups, and a negative one is a row above them. `height` is the height that the
 * list has in the pane, and `lead` the number of rows above the first group.
 */
export function listOffset(groups: readonly number[], index: number, height: number = PANE_HEIGHT, lead = 0): number {
  if (index < 0) return 0;
  let top = lead * (ROW_HEIGHT + ROW_GAP);
  let row = 0;
  for (const count of groups) {
    top += GROUP_LABEL_HEIGHT + ROW_GAP;
    if (index < row + count) {
      const bottom = top + (index - row) * (ROW_HEIGHT + ROW_GAP) + ROW_HEIGHT;
      return Math.min(0, height - bottom);
    }
    top += count * (ROW_HEIGHT + ROW_GAP);
    row += count;
  }
  return 0;
}
