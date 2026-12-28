import { describe, expect, it } from 'vitest';
import type { Action } from '../../contracts/generated/action';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import type { ShellSettings } from '../../contracts/generated/shell-settings';
import { initialSettingsNav, openSettings, type SettingsNav } from './settingsNav';
import type { UpdateSnapshot } from './updateButton';
import {
  CATEGORIES,
  applyAction,
  applyClick,
  applyFocusRequest,
  applySnapshot,
  initialFocusState,
  reconcileMenu,
  reconcileUpdate,
  tilesOf,
  viewOf,
  type ClickTarget,
  type FocusState,
} from './focus';

type AppTile = ShellSnapshot['apps'][number];

const tile = (
  appId: string,
  state: AppTile['state'] = 'notRunning',
  category: AppTile['category'] = 'video',
): AppTile => ({
  appId,
  category,
  state,
  title: appId.toUpperCase(),
  icon: null,
  type: 'web',
  contentTitle: null,
  unavailableReason: null,
  computer: null,
  otherGameTitle: null,
  pinnedGame: null,
});

const snapshot = (apps: AppTile[], focusRequest: ShellSnapshot['focusRequest'], rev = 1): ShellSnapshot => ({
  rev,
  screen: 'placeholder',
  configErrors: [],
  apps,
  focusRequest,
  shellOsk: false,
  update: { available: false, version: null, phase: 'idle' },
  userName: 'Ola',
  computersUnreadable: false,
  configRecovery: null,
});

const action = (kind: Action['kind'], phase: Action['phase'] = 'press'): Action => ({
  kind,
  phase,
  source: 'keyboard',
  tsMono: 1,
});

const apps = [tile('a'), tile('b'), tile('c')];
const focused = (focusedAppId: string): FocusState => ({
  ...initialFocusState,
  focusedAppId,
  memory: { video: focusedAppId },
  appliedSeq: 1,
});
const tabsState = (activeTab: FocusState['activeTab'], memory: FocusState['memory'] = {}): FocusState => ({
  ...initialFocusState,
  zone: 'tabs',
  activeTab,
  memory,
  appliedSeq: 1,
});
const mixed = [tile('netflix', 'notRunning', 'video'), tile('moonlight', 'notRunning', 'game'), tile('plex', 'notRunning', 'video')];
const press = (state: FocusState, list: AppTile[], kind: Action['kind']) => applyAction(state, list, action(kind)).state;

describe('applyFocusRequest', () => {
  it('default ustawia fokus na pierwszym kafelku', () => {
    const state = applyFocusRequest(initialFocusState, snapshot(apps, { target: 'default', seq: 1 }));
    expect(state).toMatchObject({ zone: 'tiles', activeTab: 'video', focusedAppId: 'a', appliedSeq: 1 });
  });

  it('appId ustawia fokus na tym kafelku', () => {
    const state = applyFocusRequest(initialFocusState, snapshot(apps, { target: 'c', seq: 2 }));
    expect(state).toMatchObject({ focusedAppId: 'c', appliedSeq: 2 });
  });

  it('stosuje seq tylko raz', () => {
    const first = applyFocusRequest(initialFocusState, snapshot(apps, { target: 'default', seq: 1 }));
    const moved = applyAction(first, apps, action('right')).state;
    const again = applyFocusRequest(moved, snapshot(apps, { target: 'default', seq: 1 }, 2));
    expect(again.focusedAppId).toBe('b');
  });

  it('nowy seq zastosuje się ponownie', () => {
    const moved = applyAction(focused('a'), apps, action('right')).state;
    const state = applyFocusRequest(moved, snapshot(apps, { target: 'default', seq: 2 }));
    expect(state).toMatchObject({ focusedAppId: 'a', appliedSeq: 2 });
  });

  it('nieznany appId zostawia fokus', () => {
    const state = applyFocusRequest(focused('b'), snapshot(apps, { target: 'zzz', seq: 2 }));
    expect(state).toMatchObject({ focusedAppId: 'b', appliedSeq: 2 });
  });

  it('brak focusRequest nic nie zmienia', () => {
    const before = focused('b');
    expect(applyFocusRequest(before, snapshot(apps, null))).toBe(before);
  });
});

describe('applyAction', () => {
  it('Right i Left przesuwają fokus na sąsiedni appId', () => {
    expect(applyAction(focused('a'), apps, action('right')).state.focusedAppId).toBe('b');
    expect(applyAction(focused('c'), apps, action('left')).state.focusedAppId).toBe('b');
    expect(applyAction(focused('b'), apps, action('right', 'repeat')).state.focusedAppId).toBe('c');
  });

  it('na krańcach fokus zostaje', () => {
    expect(applyAction(focused('a'), apps, action('left')).state.focusedAppId).toBe('a');
    expect(applyAction(focused('c'), apps, action('right')).state.focusedAppId).toBe('c');
  });

  it('przesunięcie listy nie zmienia fokusu na appId', () => {
    const shifted = [tile('z'), ...apps];
    const result = applyAction(focused('b'), shifted, action('right'));
    expect(result.state.focusedAppId).toBe('c');
    expect(applyAction(focused('b'), shifted, action('left')).state.focusedAppId).toBe('a');
  });

  it('OK na notRunning i background wysyła launchApp', () => {
    const list = [tile('a', 'notRunning'), tile('b', 'background')];
    expect(applyAction(focused('a'), list, action('ok')).intent).toEqual({ type: 'launchApp', appId: 'a' });
    expect(applyAction(focused('b'), list, action('ok')).intent).toEqual({ type: 'launchApp', appId: 'b' });
  });

  it('OK na innym stanie nic nie robi', () => {
    for (const state of ['starting', 'foreground', 'stopping', 'failed', 'unavailable'] as const) {
      const list = [tile('a', state)];
      expect(applyAction(focused('a'), list, action('ok')).intent).toBeUndefined();
    }
  });

  it('OK long i pozostałe Actions są bez skutku', () => {
    const before = focused('a');
    expect(applyAction(before, apps, action('ok', 'long'))).toEqual({ state: before });
    for (const kind of ['down', 'back', 'home', 'keyboard'] as const) {
      expect(applyAction(before, apps, action(kind))).toEqual({ state: before });
    }
  });

  it('bez fokusu strzałka ustawia pierwszy kafelek, a OK nic nie wysyła', () => {
    expect(applyAction(initialFocusState, apps, action('right')).state.focusedAppId).toBe('a');
    expect(applyAction(initialFocusState, apps, action('ok')).intent).toBeUndefined();
  });
});

describe('zakładki i category', () => {
  it('grupuje po category z zachowaniem kolejności snapshotu', () => {
    expect(tilesOf(mixed, 'video').map((a) => a.appId)).toEqual(['netflix', 'plex']);
    expect(tilesOf(mixed, 'audio')).toEqual([]);
    expect(tilesOf(mixed, 'game').map((a) => a.appId)).toEqual(['moonlight']);
  });

  it('zakładki są zawsze trzy w stałej kolejności', () => {
    expect(CATEGORIES).toEqual(['video', 'audio', 'game']);
  });

  it('Lewo/Prawo w tabs zmieniają aktywną zakładkę, na krańcu zostają', () => {
    expect(press(tabsState('video'), mixed, 'right').activeTab).toBe('audio');
    expect(press(tabsState('audio'), mixed, 'right').activeTab).toBe('game');
    expect(press(tabsState('game'), mixed, 'right').activeTab).toBe('game');
    expect(press(tabsState('video'), mixed, 'left').activeTab).toBe('video');
    expect(press(tabsState('game'), mixed, 'left').zone).toBe('tabs');
  });

  it('Lewo/Prawo na kafelkach zostają w aktywnej zakładce', () => {
    const state = press(focused('netflix'), mixed, 'right');
    expect(state.focusedAppId).toBe('plex');
    expect(press(state, mixed, 'right').focusedAppId).toBe('plex');
  });

  it('Góra z kafelka przechodzi na zakładkę, Dół wraca na pierwszy kafelek bez pamięci', () => {
    const up = press(focused('plex'), mixed, 'up');
    expect(up).toMatchObject({ zone: 'tabs', activeTab: 'video', focusedAppId: null });
    expect(up.memory.video).toBe('plex');
    expect(press(tabsState('game'), mixed, 'down')).toMatchObject({ zone: 'tiles', focusedAppId: 'moonlight' });
    expect(press(tabsState('video'), mixed, 'down').focusedAppId).toBe('netflix');
  });

  it('Dół z zapamiętanym appId, który zniknął z zakładki, idzie na pierwszy kafelek', () => {
    expect(press(tabsState('video', { video: 'gone' }), mixed, 'down').focusedAppId).toBe('netflix');
  });

  it('Dół w tiles i OK w tabs są bez skutku', () => {
    const tabs = tabsState('video', { video: 'netflix' });
    expect(applyAction(tabs, mixed, action('ok'))).toEqual({ state: tabs });
    const tiles = focused('netflix');
    expect(applyAction(tiles, mixed, action('down'))).toEqual({ state: tiles });
  });

  it('pamięć per zakładka po appId przeżywa przestawienie wpisów', () => {
    let state = focused('plex');
    for (const kind of ['up', 'right', 'right', 'left', 'left'] as const) state = press(state, mixed, kind);
    expect(state).toMatchObject({ zone: 'tabs', activeTab: 'video' });
    const reordered = [mixed[2]!, mixed[1]!, mixed[0]!];
    expect(press(state, reordered, 'down').focusedAppId).toBe('plex');
  });

  it('pusta zakładka Audio: Dół nic nie robi, brak kafelka fokusowalnego', () => {
    const tabs = tabsState('audio');
    const result = applyAction(tabs, mixed, action('down'));
    expect(result).toEqual({ state: tabs });
    expect(tilesOf(mixed, 'audio')).toHaveLength(0);
    expect(result.state.focusedAppId).toBeNull();
  });

  it('focusRequest z appId z innej zakładki ustawia też zakładkę', () => {
    const state = applyFocusRequest(initialFocusState, snapshot(mixed, { target: 'moonlight', seq: 1 }));
    expect(state).toMatchObject({ zone: 'tiles', activeTab: 'game', focusedAppId: 'moonlight' });
  });

  it('focusRequest default wybiera pierwszy kafelek Video', () => {
    const list = [tile('m', 'notRunning', 'game'), tile('v', 'notRunning', 'video')];
    const state = applyFocusRequest(initialFocusState, snapshot(list, { target: 'default', seq: 1 }));
    expect(state).toMatchObject({ activeTab: 'video', focusedAppId: 'v' });
  });

  it('bez kafelków Video default stawia fokus na jedynym kafelku Game, a OK go uruchamia (DW-48)', () => {
    const list = [tile('m', 'notRunning', 'game')];
    const state = applyFocusRequest(initialFocusState, snapshot(list, { target: 'default', seq: 1 }));
    expect(state).toMatchObject({ zone: 'tiles', activeTab: 'game', focusedAppId: 'm', appliedSeq: 1 });
    expect(state.memory).toEqual({ game: 'm' });
    expect(applyAction(state, list, action('ok')).intent).toEqual({ type: 'launchApp', appId: 'm' });
  });

  it('bez kafelków Video default wybiera pierwszą niepustą zakładkę w kolejności zakładek', () => {
    const list = [tile('m', 'notRunning', 'game'), tile('s', 'notRunning', 'audio'), tile('t', 'notRunning', 'audio')];
    const state = applyFocusRequest(initialFocusState, snapshot(list, { target: 'default', seq: 1 }));
    expect(state).toMatchObject({ zone: 'tiles', activeTab: 'audio', focusedAppId: 's' });
    expect(applyAction(state, list, action('ok')).intent).toEqual({ type: 'launchApp', appId: 's' });
  });

  it.each([
    ['Video', [tile('v', 'notRunning', 'video'), tile('m', 'notRunning', 'game')], 'video', 'v'],
    ['pierwszą niepustą zakładkę', [tile('s', 'notRunning', 'audio'), tile('m', 'notRunning', 'game')], 'audio', 's'],
  ] as const)('wybudzenie z zakładki Game wraca na %s, nie zostaje na bieżącej zakładce', (_name, list, activeTab, focusedAppId) => {
    const onGame = applyFocusRequest(initialFocusState, snapshot([...list], { target: 'm', seq: 1 }));
    expect(onGame).toMatchObject({ activeTab: 'game', focusedAppId: 'm' });
    const woken = applyFocusRequest(onGame, snapshot([...list], { target: 'default', seq: 2 }));
    expect(woken).toMatchObject({ zone: 'tiles', activeTab, focusedAppId });
  });

  it('wybudzenie (nowy seq default) wraca na kafelek Game także z zakładek, a ten sam seq nic nie zmienia', () => {
    const list = [tile('m', 'notRunning', 'game')];
    const inTabs = press(applyFocusRequest(initialFocusState, snapshot(list, { target: 'default', seq: 1 })), list, 'up');
    expect(inTabs).toMatchObject({ zone: 'tabs', activeTab: 'game', focusedAppId: null });
    expect(applyFocusRequest(inTabs, snapshot(list, { target: 'default', seq: 1 }, 2))).toBe(inTabs);
    const woken = applyFocusRequest(inTabs, snapshot(list, { target: 'default', seq: 2 }, 3));
    expect(woken).toMatchObject({ zone: 'tiles', activeTab: 'game', focusedAppId: 'm', appliedSeq: 2 });
  });

  it('bez żadnych kafelków default zużywa seq i nie ustawia fokusu', () => {
    const state = applyFocusRequest(initialFocusState, snapshot([], { target: 'default', seq: 1 }));
    expect(state).toEqual({ ...initialFocusState, zone: 'settings', appliedSeq: 1 });
    expect(applyAction(state, [], action('ok')).intent).toBeUndefined();
  });
});

describe('focusRequest i powrót na ostatni kafelek (AD-16)', () => {
  const atFirst = (list: AppTile[], seq = 1) =>
    applyFocusRequest(initialFocusState, snapshot(list, { target: 'default', seq }));

  it('snapshot z tym samym seq i nowym rev nie rusza fokusu', () => {
    let state = atFirst(apps);
    state = press(state, apps, 'right');
    const next = applyFocusRequest(state, snapshot(apps, { target: 'default', seq: 1 }, 7));
    expect(next).toBe(state);
    expect(next.focusedAppId).toBe('b');
  });

  it('nowy seq z appId przestawia fokus raz, także z zakładek', () => {
    const inTabs = press(focused('a'), apps, 'up');
    const request = snapshot(apps, { target: 'c', seq: 2 });
    const state = applyFocusRequest(inTabs, request);
    expect(state).toMatchObject({ zone: 'tiles', focusedAppId: 'c', appliedSeq: 2 });
    const moved = press(state, apps, 'left');
    expect(applyFocusRequest(moved, request)).toBe(moved);
  });

  it('fokus po appId przeżywa przestawienie kafelków', () => {
    const state = applyFocusRequest(initialFocusState, snapshot(apps, { target: 'b', seq: 1 }));
    const reordered = [apps[2]!, apps[1]!, apps[0]!];
    expect(press(state, reordered, 'right').focusedAppId).toBe('a');
    const again = applyFocusRequest(state, snapshot(reordered, { target: 'b', seq: 2 }));
    expect(again.focusedAppId).toBe('b');
    expect(applyFocusRequest(state, snapshot(reordered, { target: 'b', seq: 1 }, 9))).toBe(state);
  });

  it('powrót z aplikacji (Home, Back) zostawia fokus na ostatnim kafelku', () => {
    let state = press(atFirst(apps), apps, 'right');
    const launch = applyAction(state, apps, action('ok'));
    expect(launch.intent).toEqual({ type: 'launchApp', appId: 'b' });
    state = launch.state;
    const launched = apps.map((app) => (app.appId === 'b' ? { ...app, state: 'foreground' as const } : app));
    state = applyFocusRequest(state, snapshot(launched, { target: 'default', seq: 1 }, 2));
    for (const kind of ['home', 'back'] as const) {
      expect(applyAction(state, launched, action(kind)).state).toEqual(state);
    }
    const back = applyFocusRequest(state, snapshot(apps, { target: 'default', seq: 1 }, 3));
    expect(back).toMatchObject({ zone: 'tiles', focusedAppId: 'b' });
    expect(press(back, apps, 'right').focusedAppId).toBe('c');
  });

  it('zmiana stanu kafelka pod fokusem nie przenosi fokusu', () => {
    const state = press(atFirst(apps), apps, 'right');
    for (const next of ['starting', 'foreground', 'background', 'failed', 'notRunning', 'unavailable'] as const) {
      const list = apps.map((app) => (app.appId === 'b' ? { ...app, state: next } : app));
      expect(applyFocusRequest(state, snapshot(list, null, 5))).toBe(state);
      expect(applyFocusRequest(state, snapshot(list, { target: 'default', seq: 1 }, 6))).toBe(state);
      expect(applyAction(state, list, action('left')).state.focusedAppId).toBe('a');
      expect(applyAction(state, list, action('right')).state.focusedAppId).toBe('c');
    }
  });

  it('awaria aplikacji z innej zakładki przenosi fokus na jej kafelek i zakładkę (seq nowy)', () => {
    const state = applyFocusRequest(atFirst(mixed), snapshot(mixed, { target: 'moonlight', seq: 2 }, 2));
    expect(state).toMatchObject({ zone: 'tiles', activeTab: 'game', focusedAppId: 'moonlight', appliedSeq: 2 });
    expect(state.memory).toMatchObject({ video: 'netflix', game: 'moonlight' });
  });
});

describe('AppMenu', () => {
  const act = (state: FocusState, list: AppTile[], kind: Action['kind'], phase: Action['phase'] = 'press') =>
    applyAction(state, list, action(kind, phase));
  const open = (_list: AppTile[], id: string): FocusState => ({ ...focused(id), menu: { appId: id, item: 'restart' } });

  it.each(['background', 'failed'] as const)('długie OK na %s otwiera menu na pozycji 0', (state) => {
    const result = act(focused('a'), [tile('a', state)], 'ok', 'long');
    expect(result.state.menu).toEqual({ appId: 'a', item: 'restart' });
    expect(result.intent).toBeUndefined();
  });

  it.each(['notRunning', 'starting', 'stopping', 'foreground', 'unavailable'] as const)('długie OK na %s nic nie robi', (state) => {
    const before = focused('a');
    expect(act(before, [tile('a', state)], 'ok', 'long')).toEqual({ state: before });
  });

  it('OK na failed otwiera menu bez Intentu', () => {
    const result = act(focused('a'), [tile('a', 'failed')], 'ok');
    expect(result.state.menu).toEqual({ appId: 'a', item: 'restart' });
    expect(result.intent).toBeUndefined();
  });

  it('OK na background wysyła launchApp i nie otwiera menu; na starting nic', () => {
    const result = act(focused('a'), [tile('a', 'background')], 'ok');
    expect(result.intent).toEqual({ type: 'launchApp', appId: 'a' });
    expect(result.state.menu).toBeNull();
    const before = focused('a');
    expect(act(before, [tile('a', 'starting')], 'ok')).toEqual({ state: before });
  });

  it('Up/Down przesuwają pozycję i zostają na krańcu, Left/Right nic', () => {
    const list = [tile('a', 'failed')];
    let state = open(list, 'a');
    state = act(state, list, 'up').state;
    expect(state.menu?.item).toBe('restart');
    state = act(state, list, 'down').state;
    expect(state.menu?.item).toBe('close');
    state = act(state, list, 'down', 'repeat').state;
    expect(state.menu?.item).toBe('close');
    expect(act(state, list, 'left')).toEqual({ state });
    expect(act(state, list, 'right')).toEqual({ state });
    expect(act(state, list, 'up').state.menu?.item).toBe('restart');
  });

  it('OK na pozycji 0 i 1 wysyła restartApp / closeApp i zamyka menu', () => {
    const list = [tile('a', 'failed')];
    const restart = act(open(list, 'a'), list, 'ok');
    expect(restart.intent).toEqual({ type: 'restartApp', appId: 'a' });
    expect(restart.state.menu).toBeNull();
    const close = act({ ...open(list, 'a'), menu: { appId: 'a', item: 'close' } }, list, 'ok');
    expect(close.intent).toEqual({ type: 'closeApp', appId: 'a' });
    expect(close.state.menu).toBeNull();
  });

  it('Back zamyka menu, fokus zostaje na tym kafelku; Home też zamyka', () => {
    const list = [tile('a', 'failed'), tile('b')];
    for (const kind of ['back', 'home'] as const) {
      const result = act(open(list, 'a'), list, kind);
      expect(result.state).toMatchObject({ menu: null, zone: 'tiles', focusedAppId: 'a' });
      expect(result.intent).toBeUndefined();
    }
  });

  it('reconcileMenu zamyka menu przy zmianie stanu, zniknięciu aplikacji i foreground', () => {
    const state = open([], 'a');
    expect(reconcileMenu(state, [tile('a', 'failed')], false)).toBe(state);
    expect(reconcileMenu(state, [tile('a', 'background')], false)).toBe(state);
    for (const next of ['starting', 'stopping', 'notRunning', 'foreground', 'unavailable'] as const) {
      expect(reconcileMenu(state, [tile('a', next)], false).menu).toBeNull();
    }
    expect(reconcileMenu(state, [tile('b')], false).menu).toBeNull();
    expect(reconcileMenu(state, [tile('a', 'failed'), tile('b', 'foreground')], false).menu).toBeNull();
  });

  it('reconcileMenu zamyka menu, gdy nad ekranem głównym stoi klawiatura (shellOsk)', () => {
    const state = open([], 'a');
    expect(reconcileMenu(state, [tile('a', 'failed')], true).menu).toBeNull();
    expect(reconcileMenu(state, [tile('a', 'background')], true).menu).toBeNull();
  });

  it('snapshot z shellOsk zamyka menu i nie rusza reszty fokusu; po false fokus stoi na tym samym elemencie', () => {
    const list = [tile('a', 'failed'), tile('b')];
    const state = open(list, 'a');
    const withOsk = applySnapshot(state, { ...snapshot(list, null, 2), shellOsk: true });
    expect(withOsk).toEqual({ ...state, menu: null });
    const after = applySnapshot(withOsk, { ...snapshot(list, null, 3), shellOsk: false });
    expect(after).toBe(withOsk);
    expect(after).toMatchObject({ zone: 'tiles', focusedAppId: 'a', activeTab: 'video' });
  });

  it('nowy seq zamyka menu i stosuje fokus; ten sam seq zostawia menu', () => {
    const list = [tile('a', 'failed'), tile('b')];
    const state = open(list, 'a');
    const same = applySnapshot(state, snapshot(list, { target: 'default', seq: 1 }));
    expect(same.menu).toEqual({ appId: 'a', item: 'restart' });
    const next = applySnapshot(state, snapshot(list, { target: 'b', seq: 2 }));
    expect(next).toMatchObject({ menu: null, focusedAppId: 'b', appliedSeq: 2 });
  });
});

describe('update button (zone update)', () => {
  const offer = (phase: UpdateSnapshot['phase'] = 'idle'): UpdateSnapshot => ({ available: true, version: '1.4.0', phase });
  const none: UpdateSnapshot = { available: false, version: null, phase: 'idle' };
  const onButton = (): FocusState => ({ ...tabsState('video', { video: 'netflix' }), zone: 'update' });
  const act = (state: FocusState, kind: Action['kind'], update: UpdateSnapshot, phase: Action['phase'] = 'press') =>
    applyAction(state, mixed, action(kind, phase), update);

  it('an offer or a new snapshot never moves the focus to the button (tiles, tabs, with and without a focusRequest)', () => {
    const withOffer = (extra: Partial<ShellSnapshot>, rev: number): ShellSnapshot => ({
      ...snapshot(mixed, null, rev),
      update: offer(),
      ...extra,
    });
    for (const start of [focused('netflix'), tabsState('video', { video: 'netflix' })]) {
      let state = start;
      state = applySnapshot(state, withOffer({}, 2));
      state = applySnapshot(state, withOffer({ update: offer('downloading') }, 3));
      state = applySnapshot(state, withOffer({ update: offer('failed') }, 4));
      state = applySnapshot(state, withOffer({ focusRequest: { target: 'default', seq: 1 } }, 5));
      expect(state).toMatchObject({ zone: start.zone, focusedAppId: start.focusedAppId });
    }
  });

  it('Up from tabs goes to the settings button, with or without an offer', () => {
    const tabs = tabsState('video', { video: 'netflix' });
    for (const update of [offer(), none]) {
      expect(act(tabs, 'up', update)).toEqual({ state: { ...tabs, zone: 'settings' } });
    }
  });

  it('Up from a tile goes to tabs, not to the button', () => {
    expect(act(focused('netflix'), 'up', offer()).state).toMatchObject({ zone: 'tabs', focusedAppId: null });
  });

  it('Down from the button goes back to the tab row (the active tab), and from there to the remembered tile', () => {
    const back = act(onButton(), 'down', offer()).state;
    expect(back).toMatchObject({ zone: 'tabs', activeTab: 'video' });
    expect(act(back, 'down', offer()).state).toMatchObject({ zone: 'tiles', focusedAppId: 'netflix' });
  });

  it('Right on the button goes to the settings button', () => {
    expect(act(onButton(), 'right', offer())).toEqual({ state: { ...onButton(), zone: 'settings' } });
  });

  it('Left, Back and Home on the button change nothing and send no Intent', () => {
    for (const kind of ['left', 'back', 'home'] as const) {
      expect(act(onButton(), kind, offer())).toEqual({ state: onButton() });
    }
  });

  it('OK press in idle and failed gives the Intent installUpdate, and the state stays on the button', () => {
    for (const phase of ['idle', 'failed'] as const) {
      expect(act(onButton(), 'ok', offer(phase))).toEqual({ state: onButton(), intent: { type: 'installUpdate' } });
    }
  });

  it('OK in downloading and applying, and long and repeat, send nothing', () => {
    for (const phase of ['downloading', 'applying'] as const) {
      expect(act(onButton(), 'ok', offer(phase))).toEqual({ state: onButton() });
    }
    expect(act(onButton(), 'ok', offer('idle'), 'long')).toEqual({ state: onButton() });
    expect(act(onButton(), 'ok', offer('idle'), 'repeat')).toEqual({ state: onButton() });
  });

  it('Up and OK on the button without an offer (a late Action) send nothing', () => {
    expect(act(onButton(), 'ok', none).intent).toBeUndefined();
    expect(act(onButton(), 'up', offer())).toEqual({ state: onButton() });
  });

  it('an offer that goes away under the focus on the button moves the focus to the settings button', () => {
    const state = applySnapshot(onButton(), snapshot(mixed, null, 2));
    expect(state).toMatchObject({ zone: 'settings', activeTab: 'video' });
    expect(reconcileUpdate(onButton(), offer())).toEqual(onButton());
    expect(reconcileUpdate(focused('netflix'), none)).toEqual(focused('netflix'));
  });

  it('a new focusRequest with the focus on the button puts the focus on a tile as at a cold start', () => {
    const state = applySnapshot(onButton(), { ...snapshot(mixed, { target: 'default', seq: 2 }, 3), update: offer() });
    expect(state).toMatchObject({ zone: 'tiles', focusedAppId: 'netflix', appliedSeq: 2 });
  });

  it('a snapshot with shellOsk does not touch the zone update', () => {
    const state = applySnapshot(onButton(), { ...snapshot(mixed, null, 2), update: offer(), shellOsk: true });
    expect(state.zone).toBe('update');
  });
});

describe('the settings button and the settings (E01-REQ-09, E01-REQ-10)', () => {
  const onSettings = (): FocusState => ({ ...tabsState('video', { video: 'netflix' }), zone: 'settings' });
  const openState = (): FocusState => applyAction(onSettings(), mixed, action('ok')).state;

  it('OK press opens the settings; Down goes to the tab row; Left does nothing without an offer', () => {
    expect(openState().settings).toMatchObject({ open: true, view: 'list' });
    expect(applyAction(onSettings(), mixed, action('ok', 'long')).state).toEqual(onSettings());
    expect(applyAction(onSettings(), mixed, action('down')).state).toEqual({ ...onSettings(), zone: 'tabs' });
    expect(applyAction(onSettings(), mixed, action('left')).state).toEqual(onSettings());
    const offer: UpdateSnapshot = { available: true, version: '1.4.0', phase: 'idle' };
    expect(applyAction(onSettings(), mixed, action('left'), offer).state).toEqual({ ...onSettings(), zone: 'update' });
  });

  it('after Back and after Home the focus is on the settings button again', () => {
    for (const kind of ['back', 'home'] as const) {
      const closed = applyAction(openState(), mixed, action(kind)).state;
      expect(closed).toMatchObject({ zone: 'settings' });
      expect(closed.settings.open).toBe(false);
    }
  });

  it('a new focusRequest closes the settings', () => {
    const state = applySnapshot(openState(), snapshot(mixed, { target: 'default', seq: 7 }, 2));
    expect(state.settings.open).toBe(false);
    expect(state.zone).toBe('tiles');
  });

  it('a focused tile that left the snapshot gives the first tile of the tab, else the tab row', () => {
    const without = (...ids: string[]) => snapshot(mixed.filter((app) => !ids.includes(app.appId)), null, 2);
    expect(applySnapshot(focused('netflix'), without('netflix'))).toMatchObject({ zone: 'tiles', focusedAppId: 'plex' });
    const videos = mixed.filter((app) => app.category === 'video').map((app) => app.appId);
    expect(applySnapshot(focused('netflix'), without(...videos))).toMatchObject({ zone: 'tabs', focusedAppId: null });
  });
});

describe('a left click (E01-REQ-14)', () => {
  const start = (): FocusState => focused('netflix');
  const offer: UpdateSnapshot = { available: true, version: '1.4.0', phase: 'idle' };
  const click = (state: FocusState, target: ClickTarget, shellOsk = false, apps = mixed) =>
    applyClick(state, apps, target, offer, null, shellOsk);

  it('on a tab, a tile, the settings button and the update button does what OK does there', () => {
    expect(click(start(), { kind: 'tab', category: 'game' }).state).toMatchObject({ zone: 'tabs', activeTab: 'game', focusedAppId: null });
    const tileClick = click(start(), { kind: 'tile', appId: 'plex' });
    expect(tileClick).toEqual(applyAction(focused('plex'), mixed, action('ok')));
    expect(tileClick.intent).toEqual({ type: 'launchApp', appId: 'plex' });
    expect(click(start(), { kind: 'settingsButton' }).state).toMatchObject({ zone: 'settings', settings: { open: true } });
    expect(click(start(), { kind: 'update' })).toMatchObject({ state: { zone: 'update' }, intent: { type: 'installUpdate' } });
  });

  it('on an item of the menu runs that item, and an element under the menu gets nothing', () => {
    const failed = mixed.map((app) => (app.appId === 'netflix' ? { ...app, state: 'failed' as const } : app));
    const menu = click(start(), { kind: 'tile', appId: 'netflix' }, false, failed).state;
    expect(menu.menu).toEqual({ appId: 'netflix', item: 'restart' });
    expect(click(menu, { kind: 'menuItem', item: 'close' }, false, failed).intent).toEqual(
      applyAction({ ...menu, menu: { appId: 'netflix', item: 'close' } }, failed, action('ok')).intent,
    );
    for (const target of [{ kind: 'tile', appId: 'plex' }, { kind: 'settingsButton' }, { kind: 'tab', category: 'game' }] as const) {
      expect(click(menu, target, false, failed)).toEqual({ state: menu });
    }
  });

  const withFailed = mixed.map((app) => (app.appId === 'netflix' ? { ...app, state: 'failed' as const } : app));
  const openedMenu = (item: 'restart' | 'close'): FocusState => ({ ...start(), menu: { appId: 'netflix', item } });

  it('beside the open menu closes it as Back does and sends nothing (E02-REQ-23)', () => {
    for (const item of ['restart', 'close'] as const) {
      const menu = openedMenu(item);
      const closed = click(menu, { kind: 'menuBackdrop' }, false, withFailed);
      expect(closed).toEqual({ state: { ...menu, menu: null } });
      expect(closed).toEqual(applyAction(menu, withFailed, action('back')));
    }
  });

  it('beside the menu does nothing with the on-screen keyboard, in the settings and after the menu closed (E02-REQ-23)', () => {
    const menu = openedMenu('restart');
    for (const target of [{ kind: 'menuBackdrop' }, { kind: 'menuItem', item: 'close' }] as const) {
      expect(click(menu, target, true, withFailed)).toEqual({ state: menu });
    }
    const settings = click(start(), { kind: 'settingsButton' }).state;
    expect(click(settings, { kind: 'menuBackdrop' })).toEqual({ state: settings });
    // A late click: the menu closed before the click arrived.
    const closed = start();
    expect(click(closed, { kind: 'menuBackdrop' })).toEqual({ state: closed });
  });

  it('on the row "Change the order" of the tile page lifts the tile (ticket 1.6)', () => {
    const values: ShellSettings = { rev: 1, language: 'pl', languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null }, tiles: [{ appId: 'netflix', category: 'video', kind: 'service', title: 'Netflix', hidden: false, url: null, own: false, programName: null, elevated: false }], userName: '', remote: [] };
    const settings: SettingsNav = { ...openSettings(initialSettingsNav), view: 'tile', row: 'netflix' };
    const result = applyClick({ ...start(), zone: 'settings', settings }, mixed, { kind: 'order' }, offer, values);
    expect(result.state.settings).toMatchObject({ view: 'pane', row: 'netflix', move: { category: 'video', appIds: ['netflix'] } });
    expect(result.intent).toBeUndefined();
  });

  it('on a text row of the settings asks for its field (E01-REQ-12)', () => {
    const values: ShellSettings = { rev: 1, language: 'pl', languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null }, tiles: [{ appId: 'netflix', category: 'video', kind: 'service', title: 'Netflix', hidden: false, url: null, own: false, programName: null, elevated: false }], userName: 'Ala', remote: [] };
    const open = openSettings(initialSettingsNav);
    for (const [settings, target, intent] of [
      [open, { kind: 'userName' }, { type: 'openTextField', field: 'userName', appId: null }],
      [{ ...open, view: 'tile', row: 'netflix' }, { kind: 'name' }, { type: 'openTextField', field: 'tileTitle', appId: 'netflix' }],
    ] as const) {
      const result = applyClick({ ...start(), zone: 'settings', settings }, mixed, target, offer, values);
      expect(result.intent).toEqual(intent);
      expect(result.state.settings.edit).not.toBeNull();
    }
  });

  it('does nothing with the on-screen keyboard, or on the home screen while the settings are open', () => {
    const state = start();
    expect(click(state, { kind: 'tile', appId: 'plex' }, true)).toEqual({ state });
    const open = click(state, { kind: 'settingsButton' }).state;
    expect(click(open, { kind: 'tile', appId: 'plex' })).toEqual({ state: open });
  });
});

describe('a tile of a computer of Moonlight (AD-29)', () => {
  const pc: AppTile = { ...tile('host-1', 'notRunning', 'game'), type: 'moonlight', computer: { state: 'on', game: null } };
  const onPc: FocusState = { ...initialFocusState, activeTab: 'game', zone: 'tiles', focusedAppId: 'host-1', memory: { game: 'host-1' } };

  // The screen of the computer opens only with the `moonlight` message (computerNav.test.ts).
  it.each(['press', 'long'] as const)('OK (%s) sends no Intent and opens no menu', (phase) => {
    expect(applyAction(onPc, [pc], action('ok', phase))).toEqual({ state: onPc });
  });

  it('a click sends no Intent', () => {
    expect(applyClick(onPc, [pc], { kind: 'tile', appId: 'host-1' }).intent).toBeUndefined();
  });

  it('the view that the host gets is the tab of the home screen, or the settings', () => {
    expect(viewOf(onPc)).toEqual({ view: 'home', tab: 'game' });
    expect(viewOf(initialFocusState)).toEqual({ view: 'home', tab: 'video' });
    expect(viewOf({ ...onPc, settings: openSettings(initialSettingsNav) })).toEqual({ view: 'settings' });
  });
});
