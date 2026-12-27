import { describe, expect, it } from 'vitest';
import {
  FOCUS_OVERHANG,
  GROUP_LABEL_HEIGHT,
  GUTTER,
  NOTE_HEIGHT,
  PANE_HEIGHT,
  PANE_TOP,
  KEYBOARD_TOP,
  FIELD_GAP,
  ROW_GAP,
  ROW_HEIGHT,
  SCREEN_WIDTH,
  TILE_GAP,
  TILE_WIDTH,
  TITLE_SAFE_X,
  APPS_TOP,
  COVER_ROW_EXTENT,
  COVER_ROW_STEP,
  SCREEN_HEIGHT,
  TITLE_SAFE_Y,
  fieldShift,
  gridOffset,
  listOffset,
  rowsOffset,
  rowOffset,
} from './layout';

/** Widoczne granice kafelka w fokusie po przesunięciu rzędu. */
const bounds = (index: number, count: number) => {
  const left = GUTTER + index * (TILE_WIDTH + TILE_GAP) + rowOffset(index, count);
  return { left: left - FOCUS_OVERHANG, right: left + TILE_WIDTH + FOCUS_OVERHANG };
};

describe('rowOffset', () => {
  for (let count = 1; count <= 4; count++) {
    for (let index = 0; index < count; index++) {
      it(`kafelek ${index + 1} z ${count} w fokusie mieści się w title-safe`, () => {
        const { left, right } = bounds(index, count);
        expect(left).toBeGreaterThanOrEqual(TITLE_SAFE_X);
        expect(right).toBeLessThanOrEqual(SCREEN_WIDTH - TITLE_SAFE_X);
      });
    }
  }

  it('drugi kafelek rzędu nie wymaga przesunięcia', () => {
    expect(rowOffset(1, 3)).toBe(0);
  });

  it('pierwszy kafelek dosuwa rząd w prawo, trzeci w lewo', () => {
    expect(rowOffset(0, 3)).toBeGreaterThan(0);
    expect(rowOffset(2, 3)).toBeLessThan(0);
  });

  it('pusty rząd i indeks poza zakresem nie wybuchają', () => {
    expect(rowOffset(0, 0)).toBe(0);
    expect(rowOffset(9, 2)).toBe(rowOffset(1, 2));
    expect(rowOffset(-1, 2)).toBe(rowOffset(0, 2));
  });
});

describe('listOffset', () => {
  /** The top edge of a row in the list: the labels of its group and of the groups before it, then the rows before it. */
  const top = (groups: number[], index: number) => {
    let rows = 0;
    const labels = groups.findIndex((count) => index < (rows += count)) + 1;
    return labels * (GROUP_LABEL_HEIGHT + ROW_GAP) + index * (ROW_HEIGHT + ROW_GAP);
  };

  it('keeps each row whole in the pane, and does not move a row that fits', () => {
    const groups = [5, 4, 6];
    for (let index = 0; index < 15; index++) {
      const offset = listOffset(groups, index);
      const rowTop = top(groups, index) + offset;
      expect(rowTop).toBeGreaterThanOrEqual(0);
      expect(rowTop + ROW_HEIGHT).toBeLessThanOrEqual(PANE_HEIGHT);
      if (top(groups, index) + ROW_HEIGHT <= PANE_HEIGHT) expect(offset).toBe(0);
    }
    expect(listOffset(groups, 14)).toBeLessThan(0);
  });

  it('keeps each row of one long tab whole in the lower pane of the move mode', () => {
    const height = PANE_HEIGHT - NOTE_HEIGHT - ROW_GAP;
    for (let index = 0; index < 14; index++) {
      const offset = listOffset([14], index, height);
      const rowTop = top([14], index) + offset;
      expect(rowTop).toBeGreaterThanOrEqual(0);
      expect(rowTop + ROW_HEIGHT).toBeLessThanOrEqual(height);
    }
    expect(listOffset([14], 13, height)).toBe(listOffset([14], 13) - NOTE_HEIGHT - ROW_GAP);
  });

  it('counts the rows above the first group, the add row of a tile list', () => {
    const lead = ROW_HEIGHT + ROW_GAP;
    for (let index = 0; index < 15; index++) {
      const offset = listOffset([5, 4, 6], index, PANE_HEIGHT, 1);
      const rowTop = top([5, 4, 6], index) + lead + offset;
      expect(rowTop).toBeGreaterThanOrEqual(0);
      expect(rowTop + ROW_HEIGHT).toBeLessThanOrEqual(PANE_HEIGHT);
    }
    // The add row has a negative index: the list is at its top.
    expect(listOffset([5, 4, 6], -1, PANE_HEIGHT, 1)).toBe(0);
  });

  it('gives 0 for an empty list and for an index past the end', () => {
    expect(listOffset([], 0)).toBe(0);
    expect(listOffset([2], 5)).toBe(0);
  });
});

describe('fieldShift (E01-REQ-12: the field stays above the keyboard at 610 px)', () => {
  const rowTop = (index: number) => PANE_TOP + index * (ROW_HEIGHT + ROW_GAP);

  it('keeps the rows of today in place: the first of "General" and the second of the tile page', () => {
    expect(fieldShift(rowTop(0))).toBe(0);
    expect(fieldShift(rowTop(1))).toBe(0);
  });

  it('moves a lower row up until its bottom edge is 12 px above the keyboard', () => {
    const low = PANE_TOP + GROUP_LABEL_HEIGHT + ROW_GAP + 3 * (ROW_HEIGHT + ROW_GAP);
    expect(fieldShift(low)).toBe(-50);
    expect(low + fieldShift(low) + ROW_HEIGHT).toBe(KEYBOARD_TOP - FIELD_GAP);
  });
});

describe('rowsOffset', () => {
  it('moves a list without group captions only when the row would leave the pane', () => {
    expect(rowsOffset(0)).toBe(0);
    expect(rowsOffset(7)).toBe(0);
    expect(rowsOffset(8)).toBe(PANE_HEIGHT - (8 * (ROW_HEIGHT + ROW_GAP) + ROW_HEIGHT));
  });
});

describe('gridOffset (the grid of covers)', () => {
  it('keeps the first row where it is', () => {
    expect(gridOffset(0)).toBe(0);
  });

  it.each([1, 2, 5])('keeps row %i with its name in title-safe, and moves no more than it must', (row) => {
    const bottom = APPS_TOP + row * COVER_ROW_STEP + COVER_ROW_EXTENT + gridOffset(row);

    expect(gridOffset(row)).toBeLessThan(0);
    expect(bottom).toBe(SCREEN_HEIGHT - TITLE_SAFE_Y);
  });
});
