import { describe, expect, it } from 'vitest';
import type { AppSnapshot } from '../../contracts/generated/shell-snapshot';
import { imageUrl, tileStatus } from './tileView';

const status = (state: AppSnapshot['state'], type: AppSnapshot['type'] = 'web', contentTitle: string | null = null) =>
  tileStatus({ state, type, contentTitle, unavailableReason: null, computer: null }, 'pl');

describe('tileStatus', () => {
  it.each(['web', 'moonlight', 'native', 'website'] as const)('notRunning i foreground nie mają chipa ani linii (%s)', (type) => {
    expect(status('notRunning', type)).toEqual({ chip: null, line: null });
    expect(status('foreground', type)).toEqual({ chip: null, line: null });
  });

  it.each(['web', 'moonlight', 'native', 'website'] as const)('starting: statyczna ikona i „Chwilka…” (%s)', (type) => {
    expect(status('starting', type)).toEqual({
      chip: { icon: 'progress_activity', label: 'Uruchamiam…' },
      line: { text: 'Chwilka…', dot: false },
    });
  });

  it('background + web: pause „Wstrzymane”, kropka i „W tle · wstrzymane”', () => {
    expect(status('background', 'web')).toEqual({
      chip: { icon: 'pause', label: 'Wstrzymane' },
      line: { text: 'W tle · wstrzymane', dot: true },
    });
  });

  it('background + web z tytułem: ten sam chip i kropka, linia „W tle · X, wstrzymane” w trzech częściach', () => {
    expect(status('background', 'web', 'X')).toEqual({
      chip: { icon: 'pause', label: 'Wstrzymane' },
      line: {
        text: 'W tle · X, wstrzymane',
        dot: true,
        titled: { lead: 'W tle · ', title: 'X', tail: ', wstrzymane' },
      },
    });
  });

  it('background + web bez tytułu: bez przecinka i bez części', () => {
    const { line } = status('background', 'web', null);

    expect(line?.text).toBe('W tle · wstrzymane');
    expect(line?.titled).toBeUndefined();
  });

  it.each(['moonlight', 'native', 'website'] as const)('background + %s: volume_off „Wyciszony”, kropka i „W tle · wyciszony”', (type) => {
    expect(status('background', type)).toEqual({
      chip: { icon: 'volume_off', label: 'Wyciszony' },
      line: { text: 'W tle · wyciszony', dot: true },
    });
  });

  it.each(['moonlight', 'native', 'website'] as const)('background + %s z tytułem: tytuł nie wchodzi do linii', (type) => {
    expect(status('background', type, 'X')).toEqual(status('background', type));
  });

  it.each(['foreground', 'failed', 'starting', 'stopping', 'notRunning'] as const)('%s z tytułem: linia tego stanu bez tytułu', (state) => {
    expect(status(state, 'web', 'X')).toEqual(status(state, 'web'));
  });

  it.each(['web', 'moonlight', 'native', 'website'] as const)('stopping: close „Zamykam…” bez linii (%s)', (type) => {
    expect(status('stopping', type)).toEqual({ chip: { icon: 'close', label: 'Zamykam…' }, line: null });
  });

  it.each(['web', 'moonlight', 'native', 'website'] as const)('failed: error „Nie odpowiada” i podpowiedź (%s)', (type) => {
    expect(status('failed', type)).toEqual({
      chip: { icon: 'error', label: 'Nie odpowiada' },
      line: { text: 'Coś się zacięło. Wciśnij OK', dot: false },
    });
  });
});

describe('tileStatus unavailable', () => {
  const unavailable = (unavailableReason: AppSnapshot['unavailableReason'], language: 'pl' | 'en') =>
    tileStatus({ state: 'unavailable', type: 'web', contentTitle: null, unavailableReason, computer: null }, language);

  it.each([
    ['programMissing', 'pl', 'Niedostępne', 'Nie ma tego programu'],
    ['programMissing', 'en', 'Unavailable', 'This app is not installed'],
    ['edgeMissing', 'pl', 'Niedostępne', 'Zainstaluj Microsoft Edge'],
    ['edgeMissing', 'en', 'Unavailable', 'Install Microsoft Edge'],
    [null, 'pl', 'Niedostępne', 'Jeszcze nie w tej wersji'],
    [null, 'en', 'Unavailable', 'Jeszcze nie w tej wersji'],
  ] as const)('reason %s in %s: chip „%s” and line „%s”', (reason, language, label, line) => {
    expect(unavailable(reason, language)).toEqual({ chip: { icon: 'block', label }, line: { text: line, dot: false } });
  });

  it.each(['web', 'moonlight', 'native', 'website'] as const)('unavailable: block „Niedostępne” and a line without a dot (%s)', (type) => {
    expect(status('unavailable', type)).toEqual({
      chip: { icon: 'block', label: 'Niedostępne' },
      line: { text: 'Jeszcze nie w tej wersji', dot: false },
    });
  });

  it('unavailable ignores the content title', () => {
    expect(status('unavailable', 'moonlight', 'X')).toEqual(status('unavailable', 'moonlight'));
  });
});

describe('imageUrl', () => {
  it('builds the address from the host of the image and the encoded file name', () => {
    expect(imageUrl({ host: 'icons', file: 'netflix.png' })).toBe('https://icons.mediastation.example/netflix.png');
    expect(imageUrl({ host: 'icons', file: 'plex htpc#1.png' })).toBe('https://icons.mediastation.example/plex%20htpc%231.png');
    expect(imageUrl({ host: 'images', file: 'a1.png' })).toBe('https://images.mediastation.example/a1.png');
  });
});

describe('tileStatus of a computer of Moonlight (AD-29)', () => {
  const computer = (state: 'checking' | 'on' | 'off' | 'unpaired', game: { title: string | null } | null = null, language: 'pl' | 'en' = 'pl') =>
    tileStatus({ state: 'notRunning', type: 'moonlight', contentTitle: null, unavailableReason: null, computer: { state, game } }, language);

  it.each([
    ['pl', 'Sprawdzam…', 'Włączony', 'Wyłączony', 'Nie odpowiada w sieci domowej', 'Niesparowany', 'Sparuj w oknie Moonlight'],
    ['en', 'Checking…', 'On', 'Off', 'Not answering on the home network', 'Not paired', 'Pair it in the Moonlight window'],
  ] as const)('has the lines and the chips of its states (%s)', (language, checking, on, off, offLine, unpaired, unpairedLine) => {
    expect(computer('checking', null, language)).toEqual({ chip: null, line: { text: checking, dot: false } });
    expect(computer('on', null, language)).toEqual({ chip: null, line: { text: on, dot: false } });
    expect(computer('off', null, language)).toEqual({ chip: { icon: 'power_settings_new', label: off }, line: { text: offLine, dot: false } });
    expect(computer('unpaired', null, language)).toEqual({ chip: { icon: 'link_off', label: unpaired }, line: { text: unpairedLine, dot: false } });
  });

  it('a running game has its chip, and its title is the only part that is cut', () => {
    expect(computer('on', { title: 'TEST-GAME-1' })).toEqual({
      chip: { icon: 'play_arrow', label: 'W grze' },
      line: { text: 'Działa: TEST-GAME-1', dot: false, titled: { lead: 'Działa: ', title: 'TEST-GAME-1', tail: '' } },
    });
    expect(computer('on', { title: 'TEST-GAME-1' }, 'en').line?.text).toBe('Running: TEST-GAME-1');
    expect(computer('on', { title: null })).toEqual({ chip: { icon: 'play_arrow', label: 'W grze' }, line: { text: 'Włączony', dot: false } });
  });
});

describe('tileStatus of a session in the background (AD-30)', () => {
  const background = (session: { title: string | null; gameEnded: boolean }, language: 'pl' | 'en' = 'pl') =>
    tileStatus({ state: 'background', type: 'moonlight', contentTitle: null, unavailableReason: null, computer: { state: 'off', game: null, session } }, language);
  const muted = { icon: 'volume_off', label: 'Wyciszony' };

  it('names the game of the session, whatever the computer says', () => {
    expect(background({ title: 'TEST-GAME-1', gameEnded: false })).toEqual({
      chip: muted,
      line: { text: 'W tle · TEST-GAME-1', dot: true, titled: { lead: 'W tle · ', title: 'TEST-GAME-1', tail: '' } },
    });
    expect(background({ title: 'TEST-GAME-1', gameEnded: false }, 'en').line?.text).toBe('In the background · TEST-GAME-1');
  });

  it.each([
    { title: 'TEST-GAME-1', gameEnded: true },
    { title: null, gameEnded: false },
  ])('says only that it is muted for %j', (session) => {
    expect(background(session)).toEqual({ chip: muted, line: { text: 'W tle · wyciszony', dot: true } });
    expect(background(session, 'en').line?.text).toBe('In the background · muted');
  });
});

describe('tileStatus of a pinned game (E03-REQ-18, E03-REQ-23)', () => {
  const game = (part: object = {}) => ({ hostId: 'host-1', gameId: 1, computer: 'on' as const, running: false, gameEnded: false, ...part });
  const status = (part: Partial<Parameters<typeof tileStatus>[0]>, language: 'pl' | 'en' = 'pl', pinned: object = {}) =>
    tileStatus(
      { state: 'notRunning', type: 'moonlight', contentTitle: null, unavailableReason: null, computer: null, otherGameTitle: null, pinnedGame: game(pinned), ...part },
      language,
    );

  it('has no chip and no line while the game does not run, also while the computer is checked', () => {
    expect(status({})).toEqual({ chip: null, line: null });
    expect(status({}, 'pl', { computer: 'checking', running: true })).toEqual({ chip: null, line: null });
  });

  it('has the chip "In game" and no line while the game runs on the computer', () => {
    expect(status({}, 'pl', { running: true })).toEqual({ chip: { icon: 'play_arrow', label: 'W grze' }, line: null });
    expect(status({}, 'en', { running: true }).chip?.label).toBe('In game');
  });

  it('says that the computer is off or unpaired, as its own tile does', () => {
    expect(status({}, 'pl', { computer: 'off' }).line?.text).toBe('Nie odpowiada w sieci domowej');
    expect(status({}, 'en', { computer: 'unpaired' })).toEqual({
      chip: { icon: 'link_off', label: 'Not paired' },
      line: { text: 'Pair it in the Moonlight window', dot: false },
    });
  });

  it.each([
    ['starting', 'pl', 'Uruchamiam…', 'Chwilka…'],
    ['starting', 'en', 'Starting…', 'Just a moment…'],
    ['background', 'pl', 'Wyciszony', 'W tle · wyciszony'],
    ['background', 'en', 'Muted', 'In the background · muted'],
    ['failed', 'pl', 'Nie odpowiada', 'Coś się zacięło. Wciśnij OK'],
    ['failed', 'en', 'Not responding', 'Something got stuck. Press OK'],
  ] as const)('speaks the language of the settings (%s, %s)', (state, language, chip, line) => {
    const view = status({ state }, language);
    expect([view.chip?.label, view.line?.text]).toEqual([chip, line]);
  });

  it('names the other game of the computer in place of the line of a failed start, and cuts only the name', () => {
    expect(status({ state: 'failed', otherGameTitle: 'TEST-GAME-2' })).toEqual({
      chip: { icon: 'error', label: 'Nie odpowiada' },
      line: {
        text: 'Na tym komputerze działa TEST-GAME-2.',
        dot: false,
        titled: { lead: 'Na tym komputerze działa ', title: 'TEST-GAME-2', tail: '.' },
      },
    });
    expect(status({ state: 'failed', otherGameTitle: 'TEST-GAME-2' }, 'en').line?.text).toBe('TEST-GAME-2 is running on this computer.');
  });

  it('closes and says why it is unavailable', () => {
    expect(status({ state: 'stopping' })).toEqual({ chip: { icon: 'close', label: 'Zamykam…' }, line: null });
    expect(status({ state: 'unavailable', unavailableReason: 'hostMissing' }).line?.text).toBe('Nie ma tego komputera w Moonlight');
    expect(status({ state: 'unavailable', unavailableReason: 'moonlightMissing' }, 'en').line?.text).toBe('Install Moonlight');
  });
});
