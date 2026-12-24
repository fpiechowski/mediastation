import { afterEach, describe, expect, it, vi } from 'vitest';
import { connectBridge, sendFocusIntent, sendIntent } from './bridge';

type Listener = (event: { data: unknown }) => void;

function stubWebview() {
  let listener: Listener | undefined;
  const postMessage = vi.fn();
  vi.stubGlobal('window', {
    chrome: {
      webview: {
        postMessage,
        addEventListener: (_: string, l: Listener) => (listener = l),
        removeEventListener: () => {},
      },
    },
  });
  return { postMessage, emit: (data: unknown) => listener?.({ data }) };
}

afterEach(() => vi.unstubAllGlobals());

describe('bridge', () => {
  it('przekazuje poprawną action do onAction, a niepoprawną odrzuca', () => {
    const { emit } = stubWebview();
    const onAction = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, onAction);

    const valid = { kind: 'right', phase: 'press', source: 'keyboard', tsMono: 5 };
    emit({ v: 1, type: 'action', payload: valid });
    expect(onAction).toHaveBeenCalledExactlyOnceWith(valid);

    emit({ v: 1, type: 'action', payload: { ...valid, kind: 'nope' } });
    emit({ v: 1, type: 'action', payload: { ...valid, tsMono: 'x' } });
    emit({ v: 1, type: 'action', payload: null });
    emit({ v: 2, type: 'action', payload: valid });
    expect(onAction).toHaveBeenCalledTimes(1);
  });

  it('przyjmuje snapshot z icon (string albo null) i type, a odrzuca bez type lub z icon innego typu', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});
    const app = { appId: 'netflix', category: 'video', state: 'notRunning', title: 'Netflix', icon: 'netflix.png', type: 'web', contentTitle: null };
    const snapshot = (apps: unknown[], rev: number) => ({
      v: 1,
      type: 'snapshot',
      payload: { rev, screen: 'placeholder', configErrors: [], apps, focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola' },
    });

    emit(snapshot([app], 1));
    emit(snapshot([{ ...app, icon: null }], 2));
    expect(onSnapshot).toHaveBeenCalledTimes(2);

    const { type: _type, ...withoutType } = app;
    emit(snapshot([withoutType], 3));
    emit(snapshot([{ ...app, icon: 5 }], 4));
    emit(snapshot([{ ...app, icon: undefined }], 5));
    emit(snapshot([{ ...app, type: 'foo' }], 6));
    expect(onSnapshot).toHaveBeenCalledTimes(2);
  });

  it('przyjmuje snapshot z shellOsk (boolean), a odrzuca bez niego lub z innym typem', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});
    const payload = { rev: 1, screen: 'placeholder', configErrors: [], apps: [], focusRequest: null, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola' };

    emit({ v: 1, type: 'snapshot', payload: { ...payload, shellOsk: true } });
    emit({ v: 1, type: 'snapshot', payload: { ...payload, rev: 2, shellOsk: false } });
    expect(onSnapshot).toHaveBeenCalledTimes(2);

    emit({ v: 1, type: 'snapshot', payload: { ...payload, rev: 3 } });
    emit({ v: 1, type: 'snapshot', payload: { ...payload, rev: 4, shellOsk: 'true' } });
    emit({ v: 1, type: 'snapshot', payload: { ...payload, rev: 5, shellOsk: null } });
    expect(onSnapshot).toHaveBeenCalledTimes(2);
  });

  it('requires the text userName; an empty one means no name (AD-24)', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});
    const payload = { screen: 'placeholder', configErrors: [], apps: [], focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' } };

    emit({ v: 1, type: 'snapshot', payload: { ...payload, rev: 1 } });
    emit({ v: 1, type: 'snapshot', payload: { ...payload, rev: 2, userName: null } });
    expect(onSnapshot).toHaveBeenCalledTimes(0);
    emit({ v: 1, type: 'snapshot', payload: { ...payload, rev: 3, userName: '' } });
    expect(onSnapshot).toHaveBeenCalledTimes(1);
  });

  it('przyjmuje snapshot z update {available, version, phase}, a odrzuca bez niego lub z innym kształtem', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});
    const { update: _update, ...withoutUpdate } = { rev: 1, screen: 'placeholder', configErrors: [], apps: [], focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola' };
    const send = (rev: number, update: unknown) => emit({ v: 1, type: 'snapshot', payload: { ...withoutUpdate, rev, update } });

    send(1, { available: false, version: null, phase: 'idle' });
    send(2, { available: true, version: '0.0.1', phase: 'downloading' });
    send(3, { available: true, version: '0.0.1', phase: 'applying' });
    send(4, { available: true, version: '0.0.1', phase: 'failed' });
    expect(onSnapshot).toHaveBeenCalledTimes(4);

    emit({ v: 1, type: 'snapshot', payload: { ...withoutUpdate, rev: 5 } });
    send(6, null);
    send(7, { available: 'yes', version: null, phase: 'idle' });
    send(8, { available: true, version: 1, phase: 'idle' });
    send(9, { available: true, version: '0.0.1' });
    send(10, { available: true, version: '0.0.1', phase: 'installing' });
    expect(onSnapshot).toHaveBeenCalledTimes(4);
  });

  it('przyjmuje snapshot z contentTitle (string albo null), a odrzuca bez niego lub z innym typem', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});
    const app = { appId: 'netflix', category: 'video', state: 'background', title: 'Netflix', icon: null, type: 'web', contentTitle: 'X' };
    const snapshot = (apps: unknown[], rev: number) => ({
      v: 1,
      type: 'snapshot',
      payload: { rev, screen: 'placeholder', configErrors: [], apps, focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola' },
    });

    emit(snapshot([app], 1));
    emit(snapshot([{ ...app, contentTitle: null }], 2));
    expect(onSnapshot).toHaveBeenCalledTimes(2);

    const { contentTitle: _contentTitle, ...withoutTitle } = app;
    emit(snapshot([withoutTitle], 3));
    emit(snapshot([{ ...app, contentTitle: 5 }], 4));
    expect(onSnapshot).toHaveBeenCalledTimes(2);
  });

  it('sendIntent wysyła kopertę launchApp', () => {
    const { postMessage } = stubWebview();

    sendIntent('launchApp', { appId: 'netflix' });

    expect(postMessage).toHaveBeenCalledWith({ v: 1, type: 'launchApp', payload: { appId: 'netflix' } });
  });

  it('sendIntent posts the installUpdate envelope with an empty payload', () => {
    const { postMessage } = stubWebview();

    sendIntent('installUpdate', {});

    expect(postMessage).toHaveBeenCalledWith({ v: 1, type: 'installUpdate', payload: {} });
  });

  it('sendFocusIntent posts installUpdate with {} and the other Intents with their appId', () => {
    const { postMessage } = stubWebview();

    sendFocusIntent({ type: 'installUpdate' });
    sendFocusIntent({ type: 'launchApp', appId: 'netflix' });
    sendFocusIntent({ type: 'closeApp', appId: 'plex' });

    expect(postMessage.mock.calls.map((call) => call[0])).toEqual([
      { v: 1, type: 'installUpdate', payload: {} },
      { v: 1, type: 'launchApp', payload: { appId: 'netflix' } },
      { v: 1, type: 'closeApp', payload: { appId: 'plex' } },
    ]);
  });
});

describe('settings and settingResult (AD-16)', () => {
  const settings = {
    rev: 1,
    language: 'en',
    tiles: [{ appId: 'netflix', category: 'video', kind: 'service', title: 'Netflix', hidden: false }],
  };

  it('passes a good settings message, and rejects an older rev and a bad one', () => {
    const { emit } = stubWebview();
    const onSettings = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, onSettings);
    const send = (payload: unknown) => emit({ v: 1, type: 'settings', payload });

    send(settings);
    send({ ...settings, rev: 0 });
    expect(onSettings).toHaveBeenCalledExactlyOnceWith(settings);

    send({ ...settings, rev: 2, language: 'de' });
    send({ ...settings, rev: 3, tiles: null });
    send({ ...settings, rev: 4, tiles: [{ ...settings.tiles[0], hidden: 'no' }] });
    send({ ...settings, rev: 5, tiles: [{ ...settings.tiles[0], kind: 'other' }] });
    send(null);
    expect(onSettings).toHaveBeenCalledTimes(1);
  });

  it('passes a good settingResult and rejects a bad one', () => {
    const { emit } = stubWebview();
    const onResult = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, () => {}, onResult);
    const good = { changeId: 's1', ok: false, errorCode: 'appCloseFailed', args: { name: 'Netflix' } };

    emit({ v: 1, type: 'settingResult', payload: good });
    expect(onResult).toHaveBeenCalledExactlyOnceWith(good);

    emit({ v: 1, type: 'settingResult', payload: { ...good, changeId: 1 } });
    emit({ v: 1, type: 'settingResult', payload: { ...good, ok: 'false' } });
    emit({ v: 1, type: 'settingResult', payload: { ...good, errorCode: 'other' } });
    expect(onResult).toHaveBeenCalledTimes(1);
  });

  it('sends changeSetting with its changeId', () => {
    const { postMessage } = stubWebview();
    const change = { kind: 'setTileHidden', appId: 'netflix', hidden: true } as const;
    sendFocusIntent({ type: 'changeSetting', changeId: 's1', change });
    expect(postMessage).toHaveBeenCalledExactlyOnceWith({ v: 1, type: 'changeSetting', payload: { changeId: 's1', change } });
  });
});
