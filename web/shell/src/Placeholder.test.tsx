import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import type { AppSnapshot, ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { applyFocusRequest, CATEGORIES, initialFocusState, tabsWithBackground } from './focus';
import { Placeholder } from './Placeholder';
import snapshotBefore from '../../../tests/fixtures/home-before-1.5/snapshot.json?raw';
import tilesBefore from '../../../tests/fixtures/home-before-1.5/tiles.html?raw';
import type { UpdateSnapshot } from './updateButton';

const app = (appId: string, category: AppSnapshot['category'], state: AppSnapshot['state']): AppSnapshot => ({
  appId,
  category,
  state,
  title: appId,
  icon: null,
  type: 'web',
  contentTitle: null,
  unavailableReason: null,
  computer: null,
  otherGameTitle: null,
  pinnedGame: null,
});

const DOT = 'tab-running-dot';

/** Etykiety zakładek, w których wyrenderowano kropkę. */
const tabsWithDot = (apps: AppSnapshot[]): string[] => {
  const html = renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={initialFocusState} shellOsk={false} />);
  return [...html.matchAll(/<li class="tab[^"]*">(Video|Audio|Game)(<span class="tab-running-dot")?/g)]
    .filter((m) => m[2] !== undefined)
    .map((m) => m[1] as string);
};

describe('kropka „w tle” na zakładce', () => {
  it('Video w Background zapala kropkę tylko na Video', () => {
    const apps = [app('netflix', 'video', 'background'), app('moonlight', 'game', 'notRunning')];

    expect(tabsWithBackground(apps)).toEqual(new Set(['video']));
    expect(tabsWithDot(apps)).toEqual(['Video']);
  });

  it.each(['foreground', 'failed', 'starting', 'stopping', 'notRunning', 'unavailable'] as const)(
    '%s nie zapala kropki',
    (state) => {
      const apps = [app('netflix', 'video', state)];

      expect(tabsWithBackground(apps).size).toBe(0);
      expect(renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={initialFocusState} shellOsk={false} />)).not.toContain(DOT);
    },
  );

  it('powrót do NotRunning gasi kropkę', () => {
    expect(tabsWithDot([app('netflix', 'video', 'background')])).toEqual(['Video']);
    expect(tabsWithDot([app('netflix', 'video', 'notRunning')])).toEqual([]);
  });

  it('kropka jest przy zakładce Game, gdy tam działa aplikacja w tle', () => {
    expect(tabsWithDot([app('moonlight', 'game', 'background'), app('plex', 'video', 'foreground')])).toEqual(['Game']);
  });
});

describe('fokus po starcie (focusRequest default)', () => {
  it('po pierwszym snapshocie jedyny kafelek z fokusem to pierwszy kafelek Video', () => {
    const apps = [app('moonlight', 'game', 'notRunning'), app('netflix', 'video', 'notRunning'), app('plex', 'video', 'notRunning')];
    const focus = applyFocusRequest(initialFocusState, {
      rev: 1,
      screen: 'placeholder',
      configErrors: [],
      apps,
      focusRequest: { target: 'default', seq: 1 },
      shellOsk: false,
      update: { available: false, version: null, phase: 'idle' },
    userName: 'Ola',
    computersUnreadable: false,
    configRecovery: null,
    });
    const html = renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={focus} shellOsk={false} />);

    expect(html.match(/tile--focused/g)).toHaveLength(1);
    expect(html).toMatch(/<li class="tile tile--focused">(?:(?!<li).)*netflix/);
  });

  it('z samym kafelkiem Game ekran pokazuje zakładkę Game i ten kafelek w fokusie, bez pustej Video (DW-48)', () => {
    const apps = [app('moonlight', 'game', 'notRunning')];
    const focus = applyFocusRequest(initialFocusState, {
      rev: 1,
      screen: 'placeholder',
      configErrors: [],
      apps,
      focusRequest: { target: 'default', seq: 1 },
      shellOsk: false,
      update: { available: false, version: null, phase: 'idle' },
    userName: 'Ola',
    computersUnreadable: false,
    configRecovery: null,
    });
    const html = renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={focus} shellOsk={false} />);

    expect(html.match(/tile--focused/g)).toHaveLength(1);
    expect(html).toMatch(/<li class="tile tile--focused">(?:(?!<li).)*moonlight/);
    expect(html).toMatch(/<li class="tab tab--active">Game/);
    expect(html).not.toContain('empty-state');
  });
});

describe('AppMenu', () => {
  const apps = [app('netflix', 'video', 'failed'), app('plex', 'video', 'notRunning')];
  const html = (item: 'restart' | 'close') =>
    renderToStaticMarkup(
      <Placeholder
        userName="Ola"
        apps={apps}
        focus={{ ...initialFocusState, focusedAppId: 'netflix', menu: { appId: 'netflix', item } }}
        shellOsk={false}
      />,
    );

  it('rysuje scrim, dwie pozycje i dokładnie jeden fokus (pozycja menu, nie kafelek)', () => {
    const out = html('restart');

    expect(out).toContain('class="scrim"');
    expect(out).toContain('Uruchom ponownie');
    expect(out).toContain('Zamknij');
    expect(out).not.toContain('tile--focused');
    expect(out.match(/appmenu__item--focus/g)).toHaveLength(1);
    expect(out).toMatch(/appmenu__item appmenu__item--focus"[^>]*>(?:(?!<li).)*Uruchom ponownie/);
  });

  it('fokus pozycji 1 stoi na „Zamknij”', () => {
    expect(html('close')).toMatch(/appmenu__item--focus"[^>]*>(?:(?!<li).)*Zamknij/);
  });

  it('bez menu nie ma scrimu', () => {
    const out = renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={initialFocusState} shellOsk={false} />);
    expect(out).not.toContain('class="scrim"');
  });
});

describe('przesunięcie rzędu w title-safe', () => {
  const apps = [app('a', 'video', 'notRunning'), app('b', 'video', 'notRunning'), app('c', 'video', 'notRunning')];
  const offsetOf = (focus: Parameters<typeof Placeholder>[0]['focus']) =>
    renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={focus} shellOsk={false} />).match(/--row-offset:(-?\d+)px/)?.[1];

  it('ostatni kafelek w fokusie przesuwa rząd w lewo, a pierwszy w prawo', () => {
    expect(Number(offsetOf({ ...initialFocusState, focusedAppId: 'c' }))).toBeLessThan(0);
    expect(Number(offsetOf({ ...initialFocusState, focusedAppId: 'a' }))).toBeGreaterThan(0);
  });

  it('fokus na zakładkach zostawia rząd w spoczynku', () => {
    expect(offsetOf({ ...initialFocusState, zone: 'tabs', focusedAppId: null })).toBe('0');
  });

  it('otwarte menu trzyma przesunięcie kafelka, z którego wyszło', () => {
    const open = { ...initialFocusState, focusedAppId: 'c', menu: { appId: 'c', item: 'restart' as const } };
    expect(offsetOf(open)).toBe(offsetOf({ ...initialFocusState, focusedAppId: 'c' }));
  });
});

describe('klawiatura nad ekranem głównym (shellOsk)', () => {
  const apps = [app('netflix', 'video', 'notRunning'), app('plex', 'video', 'notRunning')];
  const onTile = { ...initialFocusState, focusedAppId: 'plex', memory: { video: 'plex' } };
  const onTabs = { ...initialFocusState, zone: 'tabs' as const };

  it('bez fokusu na kafelku: żaden element nie ma pigułki, a stan fokusu nie zmienia się', () => {
    const focus = { ...onTile };
    const withOsk = renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={focus} shellOsk />);
    const without = renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={focus} shellOsk={false} />);

    expect(withOsk).not.toContain('tile--focused');
    expect(withOsk).not.toContain('tab--focused');
    expect(without.match(/tile--focused/g)).toHaveLength(1);
    expect(without).toMatch(/<li class="tile tile--focused">(?:(?!<li).)*plex/i);
    // Stan fokusu zostaje: po zamknięciu klawiatury ten sam kafelek znów ma pigułkę, a rząd stoi tam, gdzie stał.
    expect(focus).toEqual(onTile);
    expect(withOsk.match(/--row-offset:(-?\d+)px/)?.[1]).toBe(without.match(/--row-offset:(-?\d+)px/)?.[1]);
  });

  it('bez fokusu na zakładce, a po zamknięciu ta sama zakładka', () => {
    const withOsk = renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={onTabs} shellOsk />);
    const without = renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={onTabs} shellOsk={false} />);

    expect(withOsk).not.toContain('tab--focused');
    expect(without.match(/tab--focused/g)).toHaveLength(1);
    expect(without).toMatch(/<li class="tab tab--active tab--focused">Video/);
  });

  it('nie rysuje fokusu pozycji AppMenu', () => {
    const failed = [app('netflix', 'video', 'failed'), app('plex', 'video', 'notRunning')];
    const focus = { ...initialFocusState, focusedAppId: 'netflix', menu: { appId: 'netflix', item: 'close' as const } };

    expect(renderToStaticMarkup(<Placeholder userName="Ola" apps={failed} focus={focus} shellOsk />)).not.toContain('appmenu__item--focus');
    expect(renderToStaticMarkup(<Placeholder userName="Ola" apps={failed} focus={focus} shellOsk={false} />)).toContain('appmenu__item--focus');
  });
});

describe('update button in the Home header', () => {
  const apps = [app('netflix', 'video', 'notRunning'), app('plex', 'video', 'notRunning')];
  const offer = (phase: UpdateSnapshot['phase'] = 'idle'): UpdateSnapshot => ({ available: true, version: '1.4.0', phase });
  const tiles: typeof initialFocusState = { ...initialFocusState, focusedAppId: 'netflix', memory: { video: 'netflix' } };
  const html = (focus: typeof initialFocusState, update: UpdateSnapshot, shellOsk = false) =>
    renderToStaticMarkup(<Placeholder userName="Ola" apps={apps} focus={focus} shellOsk={shellOsk} update={update} />);

  it('without an offer the markup has no button and no status line', () => {
    const markup = html(tiles, { available: false, version: null, phase: 'idle' });
    expect(markup).not.toContain('update-button');
    expect(markup).not.toContain('update-status');
  });

  it('an offer with the focus on a tile: the button without focus and one focused tile', () => {
    const markup = html(tiles, offer());
    expect(markup).toContain('update-button update-button--idle');
    expect(markup).not.toContain('update-button--focused');
    expect(markup.match(/tile--focused/g)).toHaveLength(1);
    expect(markup).toContain('Nowa wersja 1.4.0');
  });

  it('zone update: the button has the focus, the tiles and tabs do not', () => {
    const markup = html({ ...tiles, zone: 'update', focusedAppId: null }, offer());
    expect(markup).toContain('update-button--focused');
    expect(markup).not.toContain('tile--focused');
    expect(markup).not.toContain('tab--focused');
  });

  it('failed: the error icon and the error line', () => {
    const markup = html(tiles, offer('failed'));
    expect(markup).toContain('>error<');
    expect(markup).toContain('Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.');
  });

  it('shellOsk: the button without the focus look, although the zone is update', () => {
    const markup = html({ ...tiles, zone: 'update', focusedAppId: null }, offer(), true);
    expect(markup).toContain('update-button');
    expect(markup).not.toContain('update-button--focused');
  });
});

// The fixtures were captured on the code before ticket 1.5. Empty choices must not change the home screen (INV-5).
describe('tabs and tiles as before the settings (INV-5)', () => {
  const recorded = JSON.parse(snapshotBefore) as ShellSnapshot;
  // The fixture has the icon as the name of a file of config/icons/; since ticket 2.6 it is an image of the host "icons" (AD-26).
  // Since ticket 3.2 each tile says whether it is a computer (AD-29); the recorded home has none.
  const snapshot: ShellSnapshot = {
    ...recorded,
    computersUnreadable: false,
    configRecovery: null,
    apps: recorded.apps.map((tile) => ({ ...tile, computer: null, otherGameTitle: null, pinnedGame: null, icon: typeof tile.icon === 'string' ? { host: 'icons', file: tile.icon } : tile.icon })),
  };
  const focus = applyFocusRequest(initialFocusState, { ...snapshot, focusRequest: { target: 'default', seq: 1 } });

  it('draws the same HTML for each tab, but for the text of an empty tab', () => {
    const before = tilesBefore.trim().split(/\r?\n/);
    const now = CATEGORIES.map((category) => {
      const html = renderToStaticMarkup(
        <Placeholder userName={snapshot.userName} apps={snapshot.apps} focus={{ ...focus, activeTab: category }} shellOsk={false} />,
      );
      return html.slice(html.indexOf('<ul class="tabs">'), html.lastIndexOf('</main>'));
    });
    // The empty tab takes its text from the dictionary (E01-REQ-13).
    const emptyText = /<p class="empty-state">[^<]*<\/p>/;
    expect(now.map((line) => line.replace(emptyText, ''))).toEqual(before.map((line) => line.replace(emptyText, '')));
    expect(now[1]).toContain('<p class="empty-state">Tu jeszcze cisza. Dodaj aplikację w ustawieniach.</p>');
  });

  it('draws the text of an empty tab in the language of the settings', () => {
    const html = renderToStaticMarkup(
      <Placeholder userName={snapshot.userName} apps={snapshot.apps} focus={{ ...focus, activeTab: 'audio' }} shellOsk={false} language="en" />,
    );
    expect(html).toContain('<p class="empty-state">Quiet here for now. Add an app in Settings.</p>');
  });

  it('draws the line of an unavailable tile in the language of the settings', () => {
    const apps: AppSnapshot[] = [{ ...app('netflix', 'video', 'unavailable'), unavailableReason: 'edgeMissing' }];

    const html = renderToStaticMarkup(
      <Placeholder userName="Ola" apps={apps} focus={initialFocusState} shellOsk={false} language="en" />,
    );

    expect(html).toContain('Unavailable');
    expect(html).toContain('Install Microsoft Edge');
    expect(html).not.toContain('Niedostępne');
  });
});

describe('the list of computers cannot be read (AD-29)', () => {
  const html = (activeTab: AppSnapshot['category'], computersUnreadable: boolean) =>
    renderToStaticMarkup(
      <Placeholder userName="Ola" apps={[app('moonlight-app', 'game', 'notRunning')]} focus={{ ...initialFocusState, activeTab }} shellOsk={false} computersUnreadable={computersUnreadable} />,
    );
  const note = '<p class="tiles-note">Nie widzę listy komputerów. Wybierz grę w Moonlight.</p>';

  it('says so under the tiles of the Game tab only', () => {
    expect(html('game', true)).toContain(`</ul>${note}`);
    expect(html('video', true)).not.toContain('tiles-note');
    expect(html('game', false)).not.toContain('tiles-note');
  });
});

describe('the dialog and the error line of a pinned tile (E03-REQ-18)', () => {
  const tile: AppSnapshot = {
    ...app('game-0000000a', 'game', 'notRunning'),
    type: 'moonlight',
    pinnedGame: { hostId: 'host-1', gameId: 1, computer: 'on', running: false, gameEnded: false },
  };
  const moonlight = {
    rev: 1,
    moonlightAppId: null,
    linkAppId: null,
    refreshing: false,
    program: null,
    openFailure: null,
    computers: [{ hostId: 'host-1', name: 'TEST-PC-1', state: 'on' as const, listState: 'ready' as const, games: [] }],
  };
  const draw = (home: Partial<typeof initialFocusState.home>, zone: typeof initialFocusState.zone = 'tiles') =>
    renderToStaticMarkup(
      <Placeholder
        userName="Ola"
        apps={[tile]}
        focus={{ ...initialFocusState, zone, activeTab: 'game', focusedAppId: tile.appId, sessionTitle: 'TEST-GAME-1', moonlight, home: { ...initialFocusState.home, ...home } }}
        shellOsk={false}
      />,
    );

  it('says under the tile what did not close', () => {
    expect(draw({ error: { appId: tile.appId, hostId: 'host-1', kind: 'client' } })).toContain('Nie udało się zamknąć aplikacji TEST-GAME-1.');
    expect(draw({ error: { appId: tile.appId, hostId: 'host-1', kind: 'game' } })).toContain('Zakończ ją na komputerze TEST-PC-1.');
  });

  it.each(['tiles', 'tabs', 'settings'] as const)('has one focus under the dialog, also when the focus stood in %s', (zone) => {
    const html = draw({ dialog: { kind: 'otherGame', running: { gameId: 2, title: null }, gameId: 1, focus: 'back', appId: tile.appId, hostId: 'host-1' } }, zone);
    expect(html.match(/--focus(ed)?\b/g)).toHaveLength(1);
  });
});
