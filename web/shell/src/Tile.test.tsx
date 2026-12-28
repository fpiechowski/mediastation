import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { AppSnapshot } from '../../contracts/generated/shell-snapshot';
import { Tile } from './Tile';
import tokensCss from './tokens.css?raw';

const app = (overrides: Partial<AppSnapshot> = {}): AppSnapshot => ({
  appId: 'netflix',
  category: 'video',
  state: 'notRunning',
  title: 'Netflix',
  icon: { host: 'icons', file: 'netflix.png' },
  type: 'web',
  contentTitle: null,
  unavailableReason: null,
  computer: null,
  otherGameTitle: null,
  pinnedGame: null,
  ...overrides,
});

const html = (a: AppSnapshot, focused = false, language: 'pl' | 'en' = 'pl') => renderToStaticMarkup(<Tile app={a} focused={focused} language={language} />);

/** Blok reguły z `tokens.css`, od selektora do klamry. */
const rule = (selector: string): string => {
  const start = tokensCss.indexOf(`\n${selector} {`);
  expect(start, selector).toBeGreaterThanOrEqual(0);
  return tokensCss.slice(start, tokensCss.indexOf('}', start));
};

/** Sam tekst linii stanu, bez znaczników. */
const lineText = (out: string): string =>
  (/<span class="tile__line">(.*?)<\/span><\/div><\/li>/s.exec(out)?.[1] ?? '').replace(/<[^>]+>/g, '');

describe('Tile', () => {
  it('z ikoną pokazuje <img> z hosta ikon i nie pokazuje znaku-tytułu', () => {
    const out = html(app());

    expect(out).toContain('<img');
    expect(out).toContain('src="https://icons.mediastation.example/netflix.png"');
    expect(out).not.toContain('tile__mark');
  });

  it('draws the icon of a program from the images host, at most 128 px (AD-26)', () => {
    const out = html(app({ icon: { host: 'images', file: 'abc.png' }, type: 'native' }));

    expect(out).toContain('class="tile__icon tile__icon--program"');
    expect(out).toContain('src="https://images.mediastation.example/abc.png"');
    expect(rule('.tile__icon--program')).toContain('max-width: 128px');
    expect(rule('.tile__icon--program')).toContain('max-height: 128px');
    expect(html(app())).not.toContain('tile__icon--program');
  });

  it('bez ikony (icon: null) pokazuje sam tytuł jako znak, bez <img>', () => {
    const out = html(app({ icon: null }));

    expect(out).not.toContain('<img');
    expect(out).toContain('<span class="tile__mark">Netflix</span>');
  });

  it('failed: chip „Nie odpowiada” i linia „Coś się zacięło. Wciśnij OK”', () => {
    const out = html(app({ state: 'failed' }));

    expect(out).toContain('Nie odpowiada');
    expect(out).toContain('Coś się zacięło. Wciśnij OK');
  });

  it('background + web: chip „Wstrzymane” i kropka stanu', () => {
    const out = html(app({ state: 'background' }));

    expect(out).toContain('Wstrzymane');
    expect(out).toContain('state-dot');
    expect(out).toContain('W tle · wstrzymane');
  });

  it('background + web z tytułem: chip, kropka i „W tle · X, wstrzymane” z tytułem we własnym spanie', () => {
    const out = html(app({ state: 'background', contentTitle: 'Tytuł' }));

    expect(out).toContain('Wstrzymane');
    expect(out).toContain('state-dot');
    expect(lineText(out)).toBe('W tle · Tytuł, wstrzymane');
    expect(out).toContain('<span class="tile__title">Tytuł</span>');
  });

  it('background + web bez tytułu: „W tle · wstrzymane”, bez przecinka i bez spanów tytułu', () => {
    const out = html(app({ state: 'background' }));

    expect(lineText(out)).toBe('W tle · wstrzymane');
    expect(out).not.toContain('tile__titled');
  });

  it.each(['moonlight', 'native'] as const)('background + %s z tytułem: „W tle · wyciszony”', (type) => {
    const out = html(app({ state: 'background', type, contentTitle: 'Tytuł' }));

    expect(lineText(out)).toBe('W tle · wyciszony');
    expect(out).not.toContain('Tytuł');
  });

  it.each([
    ['foreground', ''],
    ['failed', 'Coś się zacięło. Wciśnij OK'],
    ['starting', 'Chwilka…'],
  ] as const)('%s z tytułem: linia tego stanu bez tytułu', (state, expected) => {
    const out = html(app({ state, contentTitle: 'Tytuł' }));

    expect(lineText(out)).toBe(expected);
    expect(out).not.toContain('Tytuł');
  });

  it('unavailable: chip block „Niedostępne” and the line without a dot', () => {
    const out = html(app({ state: 'unavailable', type: 'moonlight' }));

    expect(out).toContain('<span class="chip"><span class="material-symbols" aria-hidden="true">block</span>Niedostępne</span>');
    expect(lineText(out)).toBe('Jeszcze nie w tej wersji');
    expect(out).not.toContain('state-dot');
  });

  it.each([
    ['pl', 'Niedostępne', ['Nie ma tego programu', 'Zainstaluj Microsoft Edge', 'Jeszcze nie w tej wersji']],
    ['en', 'Unavailable', ['This app is not installed', 'Install Microsoft Edge', 'Jeszcze nie w tej wersji']],
  ] as const)('unavailable in %s: each reason has its own line under the chip „%s”', (language, chip, lines) => {
    const reasons = ['programMissing', 'edgeMissing', null] as const;

    const outs = reasons.map((unavailableReason) => html(app({ state: 'unavailable', unavailableReason }), false, language));

    expect(outs.map(lineText)).toEqual(lines);
    for (const out of outs) {
      expect(out).toContain(`>block</span>${chip}</span>`);
    }
  });

  it('znaczniki w tytule to tekst, nie element', () => {
    const out = html(app({ state: 'background', contentTitle: '<b>X</b>' }));

    expect(out).not.toContain('<b>');
    expect(out).toContain('&lt;b&gt;X&lt;/b&gt;');
  });

  it('długi tytuł nie jest skracany w kodzie: wielokropek daje CSS', () => {
    const long = 'x'.repeat(120);

    expect(html(app({ state: 'background', contentTitle: long }))).toContain(`<span class="tile__title">${long}</span>`);
  });

  it('tokens.css: ucina się tylko tytuł, a brzegi linii zostają w całości', () => {
    expect(rule('.tile__titled')).toContain('display: flex');
    expect(rule('.tile__titled')).toContain('min-width: 0');
    const title = rule('.tile__title');
    expect(title).toContain('overflow: hidden');
    expect(title).toContain('white-space: nowrap');
    expect(title).toContain('text-overflow: ellipsis');
    expect(title).toContain('min-width: 0');
    const edge = rule('.tile__titled-edge');
    expect(edge).toContain('flex: none');
    expect(edge).toContain('white-space: pre');
  });

  it('tokens.css: a long tile name stays one line and ends with an ellipsis (DW-117)', () => {
    const name = rule('.tile__name');
    expect(name).toContain('overflow: hidden');
    expect(name).toContain('white-space: nowrap');
    expect(name).toContain('text-overflow: ellipsis');
    expect(name).toContain('min-width: 0');
  });

  it('notRunning: bez chipa, fokus dodaje klasę', () => {
    expect(html(app())).not.toContain('class="chip"');
    expect(html(app(), true)).toContain('tile tile--focused');
  });
});

describe('the tile of a computer of Moonlight (host-tile)', () => {
  const pc = (computer: NonNullable<AppSnapshot['computer']>) =>
    app({ appId: 'host-00000000-0000-4000-8000-000000000001', category: 'game', title: 'TEST-PC-1', icon: null, type: 'moonlight', computer });

  it('has the icon of a computer over its name and no picture', () => {
    const out = html(pc({ state: 'on', game: null }), true);

    expect(out).toContain('class="tile tile--focused tile--computer"');
    expect(out).toContain('<span class="material-symbols tile__computer" aria-hidden="true">computer</span><span class="tile__host">TEST-PC-1</span>');
    expect(out).toContain('<span class="tile__name">TEST-PC-1</span>');
    expect(out).not.toContain('<img');
    expect(out).not.toContain('tile__mark');
  });

  it('that is off is dim and says so', () => {
    const out = html(pc({ state: 'off', game: null }));

    expect(out).toContain('class="tile tile--computer tile--off"');
    expect(lineText(out)).toBe('Nie odpowiada w sieci domowej');
    expect(rule('.tile--off .tile__card')).toContain('var(--surface-dim)');
  });

  it('keeps the words before the title of a running game', () => {
    const out = html(pc({ state: 'on', game: { title: 'TEST-GAME-1' } }));

    expect(out).toContain('<span class="tile__titled-edge">Działa: </span><span class="tile__title">TEST-GAME-1</span>');
    expect(out).toContain('W grze');
  });
});

describe('Tile of a pinned game (pinned-tile)', () => {
  const pinnedGame = { hostId: 'host-1', gameId: 1, computer: 'on' as const, running: false, gameEnded: false };
  const pinned = (overrides: Partial<AppSnapshot> = {}) =>
    app({ appId: 'game-0000000a', category: 'game', type: 'moonlight', title: 'TEST-GAME-1', icon: { host: 'images', file: 'c.png' }, pinnedGame, ...overrides });

  it('draws the cover on the left and the title on the right', () => {
    const out = html(pinned());

    expect(out).toContain('class="tile tile--pinned"');
    expect(out).toContain('<img class="tile__cover" src="https://images.mediastation.example/c.png" alt=""/>');
    expect(out).toContain('<span class="tile__pinned-title">TEST-GAME-1</span>');
    expect(rule('.tile__cover')).toContain('width: 230px');
    expect(rule('.tile__cover')).toContain('height: 306px');
  });

  it('without a cover shows the title on the gradient', () => {
    const out = html(pinned({ icon: null }));

    expect(out).not.toContain('tile--pinned');
    expect(out).toContain('<span class="tile__mark">TEST-GAME-1</span>');
  });

  it('shows the line of a failure in place of the line of its state', () => {
    const out = renderToStaticMarkup(<Tile app={pinned({ state: 'background' })} focused={false} language="pl" error="TEST-ERROR" />);

    expect(out).toContain('<span class="tile__line" role="status">TEST-ERROR</span>');
    expect(out).not.toContain('W tle · wyciszony');
  });
});
