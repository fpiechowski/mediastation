// @vitest-environment jsdom
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { renderToStaticMarkup } from 'react-dom/server';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ShellComputer, ShellMoonlight } from '../../contracts/generated/shell-moonlight';
import { ComputerScreen, computerLine } from './ComputerScreen';
import { openComputer, type ComputerNav } from './computerNav';
import { sessionBar } from './sessionBarRules';
import type { Language } from './text';
import { forgetFailedImages } from './useImage';

// What the screen of a computer draws (AD-29). All names and titles are made up.

const NOW = new Date(2026, 11, 27, 21, 47);
const computer = (part: Partial<ShellComputer> = {}): ShellComputer => ({
  hostId: 'host-1',
  name: 'TEST-PC-1',
  state: 'on',
  listState: 'ready',
  games: [
    { gameId: 1, title: 'TEST-GAME-1', cover: { host: 'images', file: 'a.png' }, pinnedAppId: null },
    { gameId: 2, title: '', cover: null, pinnedAppId: null },
  ],
  ...part,
});

const html = (part: Partial<ShellComputer> = {}, language: Language = 'pl', shellOsk = false) => {
  const value = computer(part);
  return renderToStaticMarkup(
    <ComputerScreen language={language} now={NOW} computer={value} nav={openComputer(value, undefined)} shellOsk={shellOsk} />,
  );
};

describe('the line under the name', () => {
  it.each([
    [{ listState: 'reading' }, 'Odświeżam listę…'],
    [{ listState: 'reading', state: 'checking' }, 'Odświeżam listę…'],
    [{ state: 'checking' }, 'Sprawdzam…'],
    [{ state: 'off' }, 'Wyłączony'],
    [{ state: 'unpaired', listState: 'reading' }, 'Niesparowany'],
    [{ listState: 'failed' }, 'Nie udało się wczytać gier'],
    [{ listState: 'listDenied' }, 'Ten komputer nie pozwala wczytać listy gier. Zmień uprawnienia w Vibepollo na tamtym komputerze.'],
    [{}, 'Włączony · gry i aplikacje: 2'],
    [{ listState: 'none' }, 'Włączony · gry i aplikacje: 2'],
  ] as const)('%j with a grid says "%s"', (part, expected) => {
    expect(computerLine(computer(part), 'grid', 'pl')).toBe(expected);
  });

  it.each([
    [{ state: 'checking' }, 'off', 'Sprawdzam…'],
    [{ state: 'on', listState: 'reading' }, 'loading', 'Włączony'],
    [{ state: 'off' }, 'off', 'Wyłączony'],
    [{ state: 'on', listState: 'failed' }, 'failed', 'Włączony'],
  ] as const)('%j with the message %s says "%s"', (part, body, expected) => {
    expect(computerLine(computer({ ...part, games: [] }), body, 'pl')).toBe(expected);
  });
});

describe('the screen', () => {
  it('shows the name, the clock, the line and the covers in order, the first in focus', () => {
    const markup = html();

    expect(markup).toContain('<h1 class="computer__name">TEST-PC-1</h1>');
    expect(markup).toContain('21:47');
    expect(markup).toContain('<p class="page-status">Włączony · gry i aplikacje: 2</p>');
    expect(markup).toContain('<li class="cover cover--focused"><div class="cover__art"><img class="cover__image" src="https://images.mediastation.example/a.png" alt=""/>');
    expect(markup).toContain('<li class="cover"><div class="cover__art"><span class="cover__title"></span></div><div class="cover__name"></div></li>');
    expect(markup).not.toContain('computer__message');
  });

  it('draws no focus under the on-screen keyboard', () => {
    expect(html({}, 'pl', true)).not.toContain('--focused');
    expect(html({ state: 'off' }, 'pl', true)).not.toContain('--focused');
  });

  it.each<[Partial<ShellComputer>, string[], string[]]>([
    [{ state: 'off' }, ['Ten komputer nie odpowiada', 'Włącz go i sprawdź ponownie.'], ['Sprawdź ponownie', 'Otwórz Moonlight']],
    [{ state: 'unpaired' }, ['Sparuj w oknie Moonlight', 'Moonlight pokaże PIN.'], ['Otwórz Moonlight']],
    [{ games: [], listState: 'reading' }, ['Czytam listę gier z komputera', 'To może potrwać do pół minuty.'], []],
    [{ games: [], listState: 'failed' }, ['Nie udało się wczytać gier'], ['Spróbuj ponownie', 'Otwórz Moonlight']],
    [{ games: [], listState: 'listDenied' }, ['Ten komputer nie pozwala wczytać listy gier', 'Zmień uprawnienia w Vibepollo'], ['Spróbuj ponownie', 'Otwórz Moonlight']],
    [{ games: [] }, ['Ten komputer nie udostępnia żadnej gry', 'Dodaj ją na tamtym komputerze'], []],
  ])('%j says its message and has its buttons, the first in focus', (part, texts, buttons) => {
    const markup = html(part);
    const drawn = [...markup.matchAll(/<li class="(computer__button[^"]*)">([^<]*)<\/li>/g)].map((match) => [match[2], match[1]!.endsWith('--focused')]);

    for (const value of texts) expect(markup).toContain(value);
    expect(drawn).toEqual(buttons.map((label, index) => [label, index === 0]));
    expect(markup).not.toContain('cover-grid');
  });

  it('speaks English', () => {
    expect(html({ state: 'off' }, 'en')).toContain('This computer is not answering');
    expect(html({}, 'en')).toContain('On · games and apps: 2');
  });
});

describe('clicks and covers', () => {
  let container: HTMLDivElement;
  let root: Root;

  beforeEach(() => {
    vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
    forgetFailedImages();
    container = document.createElement('div');
    document.body.appendChild(container);
    root = createRoot(container);
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.unstubAllGlobals();
  });

  const render = (value: ShellComputer, onClick = vi.fn()) => {
    act(() => root.render(<ComputerScreen language="pl" computer={value} nav={openComputer(value, undefined)} shellOsk={false} onClick={onClick} />));
    return onClick;
  };

  it('a click on a cover and on a button goes out', () => {
    const covers = render(computer());
    act(() => container.querySelectorAll<HTMLElement>('.cover')[1]!.click());
    expect(covers).toHaveBeenCalledExactlyOnceWith({ kind: 'game', gameId: 2 });

    const buttons = render(computer({ state: 'off' }));
    act(() => container.querySelectorAll<HTMLElement>('.computer__button')[1]!.click());
    expect(buttons).toHaveBeenCalledExactlyOnceWith({ kind: 'computerButton', button: 'openMoonlight' });
  });

  it('a click on an option of the question goes out, and a click beside it does nothing', () => {
    const value = computer();
    const onClick = vi.fn();
    const nav: ComputerNav = { ...openComputer(value, undefined), dialog: { kind: 'endGame', gameId: 1, focus: 'cancel' } };
    act(() => root.render(<ComputerScreen language="pl" computer={value} nav={nav} shellOsk={false} onClick={onClick} />));

    act(() => container.querySelector<HTMLElement>('.scrim')!.click());
    act(() => container.querySelector<HTMLElement>('.dialog')!.click());
    expect(onClick).not.toHaveBeenCalled();

    act(() => container.querySelectorAll<HTMLElement>('.dialog__button')[1]!.click());
    expect(onClick).toHaveBeenCalledExactlyOnceWith({ kind: 'gameDialog', option: 'confirm' });
  });

  it('a cover without a file shows the title, and the address is not asked again', () => {
    render(computer());
    act(() => {
      container.querySelector('img')!.dispatchEvent(new Event('error'));
    });

    expect(container.querySelector('img')).toBeNull();
    expect(container.querySelector('.cover__title')!.textContent).toBe('TEST-GAME-1');

    act(() => root.render(<div />));
    render(computer());
    expect(container.querySelector('img')).toBeNull();
  });
});

describe('the session bar and the game that starts (AD-30)', () => {
  const moonlight = (part: Partial<ShellMoonlight> = {}, computerPart: Partial<ShellComputer> = {}): ShellMoonlight => ({
    rev: 1,
    moonlightAppId: 'moonlight',
    linkAppId: null,
    refreshing: false,
    program: null,
    openFailure: null,
    computers: [computer(computerPart)],
    ...part,
  });
  const draw = (message: ShellMoonlight, language: Language = 'pl', nav: Partial<ComputerNav> = {}) => {
    const value = message.computers[0]!;
    const start = openComputer(value, undefined, false, sessionBar(message, value.hostId));
    return renderToStaticMarkup(
      <ComputerScreen language={language} now={NOW} computer={value} nav={{ ...start, ...nav }} moonlight={message} shellOsk={false} />,
    );
  };
  const barText = (markup: string) => markup.match(/<div class="session-slot">(.*?)<div class="cover-grid">/)![1]!.replace(/<[^>]+>/g, '|');
  const outcome = (part: Partial<NonNullable<ShellMoonlight['lastOutcome']>>) => ({ lastOutcome: { hostId: 'host-1', gameId: 1, outcome: 'lost' as const, otherGameTitle: null, ...part } });
  const session = (gameEnded: boolean) => ({ session: { hostId: 'host-1', gameId: 1, title: 'TEST-GAME-1', background: true, gameEnded } });

  it.each<[string, ShellMoonlight, string, string[]]>([
    ['a running game', moonlight({}, { running: { gameId: 1, title: 'TEST-GAME-1' } }), 'sports_esports', ['Działa: ', 'TEST-GAME-1', 'Wróć do gry', 'Zakończ grę']],
    ['a running game with no name', moonlight({}, { running: { gameId: 9, title: null } }), 'sports_esports', ['W grze', 'Wróć do gry', 'Zakończ grę']],
    ['a game in the background', moonlight(session(false)), 'sports_esports', ['Działa: ', 'TEST-GAME-1', 'Wróć do gry', 'Rozłącz', 'Zakończ grę']],
    ['an ended game in the background', moonlight(session(true)), 'computer', ['Obraz z tego komputera jest w tle', 'Wróć do obrazu', 'Rozłącz']],
    ['a lost connection', moonlight(outcome({})), 'error', ['Połączenie z grą zostało przerwane', 'Wróć do gry']],
    ['a failed start', moonlight(outcome({ outcome: 'startFailed', otherGameTitle: 'TEST-GAME-2' })), 'error', ['Nie udało się połączyć z grą', 'Na tym komputerze działa ', 'TEST-GAME-2', '.', 'Spróbuj ponownie', 'Otwórz Moonlight']],
  ])('shows the bar of %s with the focus on its first button, not on a cover', (_, message, icon, texts) => {
    const markup = draw(message);

    expect(barText(markup).split('|').filter((part) => part !== '')).toEqual([icon, ...texts]);
    expect(markup.match(/computer__button--focused/g)).toHaveLength(1);
    expect(markup).not.toContain('cover--focused');
  });

  it('speaks English and keeps the name of the other game apart, so only the name is cut', () => {
    const markup = draw(moonlight(outcome({ outcome: 'startFailed', otherGameTitle: 'TEST-GAME-2' })), 'en');

    expect(markup).toContain('Could not connect to the game');
    expect(markup).toContain('<span class="session-bar__name">TEST-GAME-2</span><span class="session-bar__edge"> is running on this computer.</span>');
    expect(markup).toContain('<li class="computer__button computer__button--ghost">Open Moonlight</li>');
  });

  it('keeps the place of the bar without a session, with the hint about pinning above the grid (E03-REQ-17)', () => {
    expect(draw(moonlight())).toContain(
      '<div class="session-slot"><p class="session-hint">Przytrzymaj OK na grze, żeby ją przypiąć na zakładce Game.</p></div>',
    );
    expect(draw(moonlight({}, { state: 'off', games: [] }))).toContain('<div class="session-slot"></div>');
  });

  it('shows "Uruchamiam…" on the cover of the game that starts on this computer', () => {
    const starting = (hostId: string) => draw(moonlight({ startingGame: { hostId, gameId: 2 } })).match(/Uruchamiam…/g);

    expect(starting('host-1')).toHaveLength(1);
    expect(starting('host-2')).toBeNull();
  });

  it('keeps the bar in view while it has the focus, also when the last game is far down', () => {
    const games = Array.from({ length: 14 }, (_, index) => ({ gameId: index + 1, title: `TEST-GAME-${index + 1}`, cover: null, pinnedAppId: null }));
    const message = moonlight({}, { games, running: { gameId: 1, title: 'TEST-GAME-1' } });
    const far = { gameId: 13, gameIndex: 12 };

    expect(draw(message, 'pl', { ...far, bar: 'backToGame' })).toContain('--grid-offset:0px');
    expect(draw(message, 'pl', { ...far, bar: null })).not.toContain('--grid-offset:0px');
  });

  it('says "Closing…" with no button, with the focus on a cover', () => {
    const markup = draw(moonlight({ endingGame: { hostId: 'host-1', gameId: 1 } }, { running: { gameId: 1, title: 'TEST-GAME-1' } }));

    expect(barText(markup).split('|').filter((part) => part !== '')).toEqual(['sports_esports', 'Zamykam…']);
    expect(markup).not.toContain('computer__button');
    expect(markup).toContain('cover--focused');
  });

  const endQuestion = { kind: 'endGame' as const, gameId: 1, focus: 'cancel' as const };
  const otherQuestion = (title: string | null) => ({ kind: 'otherGame' as const, running: { gameId: 2, title }, gameId: 1, focus: 'back' as const });

  it.each<[string, ComputerNav['dialog'], Language, string, string | null, string[]]>([
    ['the end of a game', endQuestion, 'pl', 'Zakończyć grę?', 'Niezapisany postęp przepadnie.', ['Anuluj', 'Zakończ grę']],
    ['the end of a game in English', endQuestion, 'en', 'End the game?', 'Unsaved progress will be lost.', ['Cancel', 'End the game']],
    ['another game', otherQuestion('TEST-GAME-2'), 'pl', 'Na tym komputerze działa TEST-GAME-2.', null, ['Wróć do działającej gry', 'Zakończ i uruchom nową', 'Anuluj']],
    ['another game in English', otherQuestion('TEST-GAME-2'), 'en', 'TEST-GAME-2 is running on this computer.', null, ['Back to the running game', 'End it and start the new one', 'Cancel']],
    ['another game with no name', otherQuestion(null), 'pl', 'W grze', null, ['Wróć do działającej gry', 'Zakończ i uruchom nową', 'Anuluj']],
  ])('asks about %s, with the focus only on the safe answer', (_, dialog, language, title, body, options) => {
    const markup = draw(moonlight({}, { running: { gameId: 1, title: 'TEST-GAME-1' } }), language, { dialog, bar: 'endGame' });
    const drawn = [...markup.matchAll(/<li class="(dialog__button[^"]*)">([^<]*)<\/li>/g)].map((match) => [match[2], match[1]!.endsWith('--focused')]);

    expect(markup).toContain(`<h2 class="dialog__title">${title}</h2>`);
    expect(markup.includes('dialog__body')).toBe(body !== null);
    if (body !== null) expect(markup).toContain(body);
    expect(drawn).toEqual(options.map((label, index) => [label, index === 0]));
    expect(markup).not.toContain('computer__button--focused');
    expect(markup).not.toContain('cover--focused');
  });

  it('says to end the game on the computer by its name', () => {
    expect(draw(moonlight(), 'pl', { closeFailed: { kind: 'game' } })).toContain(
      '<p class="page-status" role="status">Nie udało się zakończyć gry. Zakończ ją na komputerze TEST-PC-1.</p>',
    );
  });

  it('says that the game did not close in place of the line', () => {
    expect(draw(moonlight(), 'pl', { closeFailed: { kind: 'client', title: 'TEST-GAME-1' } })).toContain(
      '<p class="page-status" role="status">Nie udało się zamknąć aplikacji TEST-GAME-1. Spróbuj jeszcze raz.</p>',
    );
  });
});
