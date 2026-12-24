import { describe, expect, it } from 'vitest';
import { formatClock, greeting, initial, msToNextMinute } from './headerInfo';

const at = (h: number, m: number, s = 0, ms = 0) => new Date(2026, 9, 26, h, m, s, ms);

describe('greeting', () => {
  it.each([
    [4, 59, 'Dobry wieczór, Ola'],
    [5, 0, 'Dzień dobry, Ola'],
    [17, 59, 'Dzień dobry, Ola'],
    [18, 0, 'Dobry wieczór, Ola'],
    [0, 0, 'Dobry wieczór, Ola'],
  ])('%i:%i -> %s', (h, m, expected) => {
    expect(greeting(at(h, m), 'Ola')).toBe(expected);
  });

  it('gives only the time of day without a name', () => {
    expect(greeting(at(9, 0), '')).toBe('Dzień dobry');
    expect(greeting(at(21, 7), '')).toBe('Dobry wieczór');
  });
});

describe('formatClock', () => {
  it('daje 24h z dwiema cyframi', () => {
    expect(formatClock(at(9, 5))).toBe('09:05');
    expect(formatClock(at(21, 47))).toBe('21:47');
    expect(formatClock(at(0, 0))).toBe('00:00');
    expect(formatClock(at(21, 5), 'h24')).toBe('21:05');
  });

  it.each([
    [21, 5, '9:05 PM'],
    [9, 5, '9:05 AM'],
    [0, 5, '12:05 AM'],
    [12, 5, '12:05 PM'],
    [23, 59, '11:59 PM'],
  ])('gives the 12-hour clock of Windows for %i:%i (E01-REQ-13)', (h, m, expected) => {
    expect(formatClock(at(h, m), 'h12')).toBe(expected);
  });
});

describe('msToNextMinute', () => {
  it('liczy do zmiany minuty', () => {
    expect(msToNextMinute(at(10, 0, 0, 0))).toBe(60_000);
    expect(msToNextMinute(at(10, 0, 59, 999))).toBe(1);
    expect(msToNextMinute(at(10, 0, 30, 500))).toBe(29_500);
  });
});

describe('initial', () => {
  it('to wielka pierwsza litera imienia', () => {
    expect(initial('ola')).toBe('O');
    expect(initial(' ada')).toBe('A');
    expect(initial('𝔞nna')).toBe('𝔞');
    expect(initial('e\u0301mil')).toBe('E\u0301');
    expect(initial('👩\u200d👧 Ola')).toBe('👩\u200d👧');
  });
});
