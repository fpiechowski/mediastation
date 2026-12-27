// @vitest-environment jsdom
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { renderToStaticMarkup } from 'react-dom/server';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ShellComputer } from '../../contracts/generated/shell-moonlight';
import { ComputerScreen, computerLine } from './ComputerScreen';
import { openComputer } from './computerNav';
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
    { gameId: 1, title: 'TEST-GAME-1', cover: { host: 'images', file: 'a.png' } },
    { gameId: 2, title: '', cover: null },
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
