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

  it('takes a snapshot with an image or null as icon and with type, and drops one without them', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});
    const app = { appId: 'netflix', category: 'video', state: 'notRunning', title: 'Netflix', icon: { host: 'icons', file: 'netflix.png' }, type: 'web', contentTitle: null, unavailableReason: null, computer: null, otherGameTitle: null, pinnedGame: null };
    const snapshot = (apps: unknown[], rev: number) => ({
      v: 1,
      type: 'snapshot',
      payload: { rev, screen: 'placeholder', configErrors: [], apps, focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola', computersUnreadable: false, configRecovery: null },
    });

    emit(snapshot([app], 1));
    emit(snapshot([{ ...app, icon: null }], 2));
    expect(onSnapshot).toHaveBeenCalledTimes(2);

    const { type: _type, ...withoutType } = app;
    emit(snapshot([withoutType], 3));
    emit(snapshot([{ ...app, icon: 5 }], 4));
    emit(snapshot([{ ...app, icon: 'netflix.png' }], 4));
    emit(snapshot([{ ...app, icon: { host: 'other', file: 'netflix.png' } }], 4));
    emit(snapshot([{ ...app, icon: { host: 'images' } }], 4));
    emit(snapshot([{ ...app, icon: { file: 'netflix.png' } }], 4));
    emit(snapshot([{ ...app, icon: { host: 'covers', file: 'netflix.png' } }], 4));
    emit(snapshot([{ ...app, icon: undefined }], 5));
    emit(snapshot([{ ...app, type: 'foo' }], 6));
    expect(onSnapshot).toHaveBeenCalledTimes(2);
    // Ticket 2.1: one own website tile must not make the Shell drop the whole snapshot.
    emit(snapshot([app, { ...app, appId: 'site-0a1b2c3d', icon: null, type: 'website' }], 7));
    expect(onSnapshot).toHaveBeenCalledTimes(3);
  });

  it('przyjmuje snapshot z shellOsk (boolean), a odrzuca bez niego lub z innym typem', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});
    const payload = { rev: 1, screen: 'placeholder', configErrors: [], apps: [], focusRequest: null, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola', computersUnreadable: false, configRecovery: null };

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
    const payload = { screen: 'placeholder', configErrors: [], apps: [], focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, computersUnreadable: false, configRecovery: null };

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
    const { update: _update, ...withoutUpdate } = { rev: 1, screen: 'placeholder', configErrors: [], apps: [], focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola', computersUnreadable: false, configRecovery: null };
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
    const app = { appId: 'netflix', category: 'video', state: 'background', title: 'Netflix', icon: null, type: 'web', contentTitle: 'X', unavailableReason: null, computer: null, otherGameTitle: null, pinnedGame: null };
    const snapshot = (apps: unknown[], rev: number) => ({
      v: 1,
      type: 'snapshot',
      payload: { rev, screen: 'placeholder', configErrors: [], apps, focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola', computersUnreadable: false, configRecovery: null },
    });

    emit(snapshot([app], 1));
    emit(snapshot([{ ...app, contentTitle: null }], 2));
    expect(onSnapshot).toHaveBeenCalledTimes(2);

    const { contentTitle: _contentTitle, ...withoutTitle } = app;
    emit(snapshot([withoutTitle], 3));
    emit(snapshot([{ ...app, contentTitle: 5 }], 4));
    expect(onSnapshot).toHaveBeenCalledTimes(2);
  });

  it('accepts a snapshot with a known unavailableReason or null, and rejects one without the field or with another value', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});
    const app = { appId: 'netflix', category: 'video', state: 'unavailable', title: 'Netflix', icon: null, type: 'web', contentTitle: null, unavailableReason: 'edgeMissing', computer: null, otherGameTitle: null, pinnedGame: null };
    const snapshot = (apps: unknown[], rev: number) => ({
      v: 1,
      type: 'snapshot',
      payload: { rev, screen: 'placeholder', configErrors: [], apps, focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola', computersUnreadable: false, configRecovery: null },
    });

    emit(snapshot([app], 1));
    emit(snapshot([{ ...app, unavailableReason: 'programMissing' }], 2));
    emit(snapshot([{ ...app, unavailableReason: null }], 3));
    expect(onSnapshot).toHaveBeenCalledTimes(3);

    const { unavailableReason: _reason, ...withoutReason } = app;
    emit(snapshot([withoutReason], 4));
    emit(snapshot([{ ...app, unavailableReason: 'gameMissing' }], 5));
    emit(snapshot([{ ...app, unavailableReason: 'toString' }], 6));
    emit(snapshot([{ ...app, unavailableReason: 1 }], 7));
    expect(onSnapshot).toHaveBeenCalledTimes(3);
  });

  it('logs a bad snapshot with no computer name and no game title (AD-29)', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});

    const app = {
      appId: 'host-1', category: 'game', state: 'notRunning', title: 'TEST-PC-1', icon: null, type: 'moonlight', contentTitle: null, unavailableReason: null,
      computer: { state: 'sleeping', game: { title: 'TEST-GAME-1' } },
    };
    emit({ v: 1, type: 'snapshot', payload: { rev: 1, screen: 'placeholder', configErrors: [], apps: [app], focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: 'Ola', computersUnreadable: false, configRecovery: null } });

    expect(onSnapshot).not.toHaveBeenCalled();
    expect(warn).toHaveBeenCalledTimes(1);
    expect(JSON.stringify(warn.mock.calls)).not.toContain('TEST-');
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
    languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null },
    tiles: [{ appId: 'netflix', category: 'video', kind: 'service', title: 'Netflix', hidden: false, url: null, own: false, programName: null, elevated: false }],
    userName: 'Ala',
    remote: [{ function: 'ok', learned: true }],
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
    send({ ...settings, rev: 2, languageChoice: 'system' });
    send({ ...settings, rev: 2, windowsLanguage: null });
    send({ ...settings, rev: 2, clock: 'h13' });
    send({ ...settings, rev: 2, autostart: null });
    send({ ...settings, rev: 2, autostart: { enabled: 'yes', problem: null } });
    send({ ...settings, rev: 2, autostart: { enabled: null, problem: 'gone' } });
    send({ ...settings, rev: 3, tiles: null });
    send({ ...settings, rev: 4, tiles: [{ ...settings.tiles[0], hidden: 'no' }] });
    send({ ...settings, rev: 5, tiles: [{ ...settings.tiles[0], kind: 'other' }] });
    send({ ...settings, rev: 6, userName: null });
    send({ ...settings, rev: 6, remote: undefined });
    send({ ...settings, rev: 6, remote: [{ function: 'volumeUp', learned: true }] });
    send({ ...settings, rev: 6, remote: [{ function: 'ok', learned: 'yes' }] });
    send(null);
    expect(onSettings).toHaveBeenCalledTimes(1);

    // Ticket 2.1: the kind of an own website tile is a known one.
    const site = { ...settings, rev: 7, tiles: [{ appId: 'site-0a1b2c3d', category: 'video', kind: 'website', title: 'Kino', hidden: false, url: null, own: true, programName: null, elevated: false }] };
    send(site);
    expect(onSettings).toHaveBeenLastCalledWith(site);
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

describe('the messages of a website tile (AD-26, AD-27)', () => {
  const settings = { rev: 1, language: 'en', languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null }, userName: 'Ala', remote: [] };
  const site = { appId: 'site-0a1b2c3d', category: 'video', kind: 'website', title: 'Kino', hidden: false, url: null, own: true, programName: null, elevated: false };

  it('passes the address of a tile as a string or null, and logs no bad message with it', () => {
    const { emit } = stubWebview();
    const onSettings = vi.fn();
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, onSettings);

    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [{ ...site, url: 'https://example.com' }] } });
    emit({ v: 1, type: 'settings', payload: { ...settings, rev: 2, tiles: [{ ...site, url: null }] } });
    emit({ v: 1, type: 'settings', payload: { ...settings, rev: 3, tiles: [{ ...site, url: 'https://secret.example', hidden: 'no' }] } });
    emit({ v: 1, type: 'settings', payload: { ...settings, rev: 4, tiles: [{ ...site, url: 7 }] } });
    // The contract writes an explicit null: a tile with no url field is refused (AD-26).
    const { url: _url, ...without } = { ...site };
    emit({ v: 1, type: 'settings', payload: { ...settings, rev: 5, tiles: [without] } });

    expect(onSettings).toHaveBeenCalledTimes(2);
    expect(warn).toHaveBeenCalledTimes(3);
    expect(JSON.stringify(warn.mock.calls)).not.toContain('secret');
  });

  it('refuses a tile with no own flag or with one of another type (ticket 2.4)', () => {
    const { emit } = stubWebview();
    const onSettings = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, onSettings);
    const { own: _own, ...without } = { ...site };

    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [without] } });
    emit({ v: 1, type: 'settings', payload: { ...settings, rev: 2, tiles: [{ ...site, own: 'yes' }] } });
    expect(onSettings).not.toHaveBeenCalled();
    emit({ v: 1, type: 'settings', payload: { ...settings, rev: 3, tiles: [{ ...site, own: false }] } });
    expect(onSettings).toHaveBeenCalledTimes(1);
  });

  it('passes the check-only answers of a text field and a settingResult with invalidAddress', () => {
    const { emit } = stubWebview();
    const onText = vi.fn();
    const onResult = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, () => {}, onResult, onText);
    const answer = { showId: 4, ok: true, errorCode: null, url: 'https://netflix.com', suggestedTitle: 'netflix.com', knownService: 'netflix' };

    emit({ v: 1, type: 'textOpen', payload: { showId: 4, field: 'siteAddress' } });
    emit({ v: 1, type: 'textResult', payload: answer });
    emit({ v: 1, type: 'textResult', payload: { showId: 4, ok: false, errorCode: 'invalidAddress', url: null, suggestedTitle: null, knownService: null } });
    emit({ v: 1, type: 'textResult', payload: { ...answer, url: 1 } });
    emit({ v: 1, type: 'settingResult', payload: { changeId: 's1', ok: false, errorCode: 'invalidAddress', args: null } });

    expect(onText).toHaveBeenCalledTimes(3);
    expect(onText).toHaveBeenNthCalledWith(2, { ...answer, type: 'textResult' });
    expect(onResult).toHaveBeenCalledOnce();
  });
});

describe('the messages of a text field (AD-27)', () => {
  const messages = [
    { type: 'textOpen', payload: { showId: 4, field: 'userName' } },
    { type: 'textInsert', payload: { showId: 4, text: 'a' } },
    { type: 'textDelete', payload: { showId: 4 } },
    { type: 'textFinish', payload: { showId: 4 } },
    { type: 'textResult', payload: { showId: 4, ok: false, errorCode: 'textTooLong' } },
    { type: 'textClose', payload: { showId: 4, reason: 'cancelled' } },
  ];

  it('passes each good message in order, and rejects a bad one with no text in the log', () => {
    const { emit } = stubWebview();
    const onText = vi.fn();
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, () => {}, () => {}, onText);

    for (const { type, payload } of messages) emit({ v: 1, type, payload });
    expect(onText.mock.calls.map(([message]) => message)).toEqual(messages.map(({ type, payload }) => ({ ...payload, type })));

    for (const bad of [
      { type: 'textOpen', payload: { showId: 4, field: 'other' } },
      { type: 'textInsert', payload: { showId: 4, text: 1 } },
      { type: 'textInsert', payload: { showId: '4', text: 'secret' } },
      { type: 'textResult', payload: { showId: 4, ok: true, errorCode: 'other' } },
      { type: 'textClose', payload: { showId: 4, reason: 'other' } },
      { type: 'textDelete', payload: null },
    ]) {
      emit({ v: 1, ...bad });
    }
    expect(onText).toHaveBeenCalledTimes(messages.length);
    expect(JSON.stringify(warn.mock.calls)).not.toContain('secret');
  });

  it('sends the four Intents of a field; the user name has no appId', () => {
    const { postMessage } = stubWebview();
    sendFocusIntent({ type: 'openTextField', field: 'userName', appId: null });
    sendFocusIntent({ type: 'openTextField', field: 'tileTitle', appId: 'plex' });
    sendFocusIntent({ type: 'openTextField', field: 'siteAddress', appId: null, length: 12 });
    sendFocusIntent({ type: 'commitText', showId: 4, changeId: 's1', field: 'userName', appId: null, value: 'Ala' });
    sendFocusIntent({ type: 'commitText', showId: 5, changeId: 's2', field: 'tileTitle', appId: 'plex', value: 'Kino' });
    sendFocusIntent({ type: 'cancelText', showId: 4 });
    sendFocusIntent({ type: 'textTyped', showId: 4 });
    expect(postMessage.mock.calls.map(([envelope]) => [envelope.type, envelope.payload])).toStrictEqual([
      ['openTextField', { field: 'userName' }],
      ['openTextField', { field: 'tileTitle', appId: 'plex' }],
      ['openTextField', { field: 'siteAddress', length: 12 }],
      ['commitText', { showId: 4, changeId: 's1', field: 'userName', value: 'Ala' }],
      ['commitText', { showId: 5, changeId: 's2', field: 'tileTitle', value: 'Kino', appId: 'plex' }],
      ['cancelText', { showId: 4 }],
      ['textTyped', { showId: 4 }],
    ]);
  });
});

describe('the program list (AD-26)', () => {
  const amp = { programKey: 'a', name: 'Secret amp', icon: { host: 'images', file: 'abc.png' }, tileAppId: null };

  it('passes a good programs message and rejects a bad one, and logs no name', () => {
    const { emit } = stubWebview();
    const onPrograms = vi.fn();
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, () => {}, () => {}, () => {}, onPrograms);
    const send = (payload: unknown) => emit({ v: 1, type: 'programs', payload });

    send({ programs: [amp, { ...amp, icon: null, tileAppId: 'program-0a1b2c3d' }], moonlightProgramKey: 'a' });
    send({ programs: [], moonlightProgramKey: null });
    expect(onPrograms).toHaveBeenCalledTimes(2);

    for (const bad of [
      null,
      { programs: null, moonlightProgramKey: null },
      { programs: [amp] },
      { programs: [amp], moonlightProgramKey: 1 },
      { programs: [{ ...amp, programKey: 1 }], moonlightProgramKey: null },
      { programs: [{ ...amp, name: null }], moonlightProgramKey: null },
      { programs: [{ ...amp, icon: 'abc.png' }], moonlightProgramKey: null },
      { programs: [{ ...amp, icon: { host: 'covers', file: 'abc.png' } }], moonlightProgramKey: null },
      { programs: [{ ...amp, icon: { file: 'abc.png' } }], moonlightProgramKey: null },
      { programs: [{ ...amp, icon: { host: 'images' } }], moonlightProgramKey: null },
      { programs: [{ ...amp, tileAppId: undefined }], moonlightProgramKey: null },
    ]) {
      send(bad);
    }
    expect(onPrograms).toHaveBeenCalledTimes(2);
    expect(JSON.stringify(warn.mock.calls)).not.toContain('Secret');
  });

  it('refuses settings without programName and takes the error unknownProgram', () => {
    const { emit } = stubWebview();
    const onSettings = vi.fn();
    const onResult = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, onSettings, onResult);
    const settings = { rev: 1, language: 'en', languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null }, userName: '', remote: [] };
    const tile = { appId: 'program-0a1b2c3d', category: 'video', kind: 'program', title: 'Radio', hidden: false, url: null, own: true, programName: 'Radio', elevated: false };

    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [{ ...tile, programName: undefined }] } });
    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [{ ...tile, programName: 5 }] } });
    expect(onSettings).not.toHaveBeenCalled();
    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [tile] } });
    expect(onSettings).toHaveBeenCalledOnce();

    emit({ v: 1, type: 'settingResult', payload: { changeId: 's1', ok: false, errorCode: 'unknownProgram', args: null } });
    expect(onResult).toHaveBeenCalledOnce();
  });

  it('refuses settings whose tile has no boolean elevated', () => {
    const { emit } = stubWebview();
    const onSettings = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, onSettings, () => {});
    const settings = { rev: 1, language: 'en', languageChoice: 'pl', windowsLanguage: 'pl', clock: 'h24', autostart: { enabled: true, problem: null }, userName: '', remote: [] };
    const tile = { appId: 'program-0a1b2c3d', category: 'video', kind: 'program', title: 'Radio', hidden: false, url: null, own: true, programName: 'Radio', elevated: true };

    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [{ ...tile, elevated: undefined }] } });
    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [{ ...tile, elevated: null }] } });
    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [{ ...tile, elevated: 'true' }] } });
    expect(onSettings).not.toHaveBeenCalled();
    emit({ v: 1, type: 'settings', payload: { ...settings, tiles: [tile] } });
    expect(onSettings).toHaveBeenCalledOnce();
  });

  it('sends requestPrograms with an empty payload, and the two changes of a program', () => {
    const { postMessage } = stubWebview();
    sendFocusIntent({ type: 'requestPrograms' });
    sendFocusIntent({ type: 'changeSetting', changeId: 's1', change: { kind: 'addProgram', programKey: 'a' } });
    sendFocusIntent({ type: 'changeSetting', changeId: 's2', change: { kind: 'setProgram', appId: 'program-0a1b2c3d', programKey: 'a' } });
    expect(postMessage.mock.calls.map(([envelope]) => [envelope.type, envelope.payload])).toStrictEqual([
      ['requestPrograms', {}],
      ['changeSetting', { changeId: 's1', change: { kind: 'addProgram', programKey: 'a' } }],
      ['changeSetting', { changeId: 's2', change: { kind: 'setProgram', appId: 'program-0a1b2c3d', programKey: 'a' } }],
    ]);
  });
});

describe('the recovery part of a snapshot (AD-24)', () => {
  const recovery = { language: 'en', folder: 'C:\\data\\config', firstAction: 'restore', restarting: false };
  const snapshot = (rev: number, root: object) => ({
    v: 1,
    type: 'snapshot',
    payload: {
      rev, screen: 'configError', configErrors: [], apps: [], focusRequest: null, shellOsk: false,
      update: { available: false, version: null, phase: 'idle' }, userName: '', computersUnreadable: false, ...root,
    },
  });

  it('takes a part or null, and drops a broken one or a snapshot without the member', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});

    const good = [null, recovery, { ...recovery, language: 'pl', firstAction: 'startOver', restarting: true }];
    good.forEach((configRecovery, index) => emit(snapshot(index + 1, { configRecovery })));
    expect(onSnapshot).toHaveBeenCalledTimes(good.length);

    const bad = [undefined, {}, 'on', { ...recovery, language: 'de' }, { ...recovery, folder: 5 }, { ...recovery, firstAction: 'reset' }, { ...recovery, restarting: 'no' }];
    bad.forEach((configRecovery, index) => emit(snapshot(index + 10, { configRecovery })));
    emit(snapshot(30, {}));
    expect(onSnapshot).toHaveBeenCalledTimes(good.length);
  });

  it('sends configRecovery with the action', () => {
    const { postMessage } = stubWebview();

    sendIntent('configRecovery', { action: 'startOver' });

    expect(postMessage).toHaveBeenCalledExactlyOnceWith({ v: 1, type: 'configRecovery', payload: { action: 'startOver' } });
  });
});

describe('the computers of Moonlight in a snapshot (AD-29)', () => {
  const tile = {
    appId: 'host-00000000-0000-4000-8000-000000000001', category: 'game', state: 'notRunning', title: 'TEST-PC-1',
    icon: null, type: 'moonlight', contentTitle: null, unavailableReason: null,
  };
  const snapshot = (computer: unknown, rev: number, root: object = { computersUnreadable: false, configRecovery: null }) => ({
    v: 1,
    type: 'snapshot',
    payload: {
      rev, screen: 'placeholder', configErrors: [], apps: [{ ...tile, computer, otherGameTitle: null, pinnedGame: null }], focusRequest: null, shellOsk: false,
      update: { available: false, version: null, phase: 'idle' }, userName: 'Ola', configRecovery: null, ...root,
    },
  });

  it('takes a computer or null, and drops a broken one or a snapshot without the two members', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});

    const good = [null, { state: 'checking', game: null }, { state: 'on', game: { title: 'TEST-GAME-1' } }, { state: 'unpaired', game: { title: null } }, { state: 'off', game: null }];
    good.forEach((computer, index) => emit(snapshot(computer, index + 1)));
    expect(onSnapshot).toHaveBeenCalledTimes(good.length);

    const bad = [undefined, {}, 'on', { state: 'asleep', game: null }, { state: 'on' }, { state: 'on', game: {} }, { state: 'on', game: { title: 5 } }];
    bad.forEach((computer, index) => emit(snapshot(computer, index + 10)));
    emit(snapshot(null, 30, {}));
    emit(snapshot(null, 31, { computersUnreadable: 'no' }));
    expect(onSnapshot).toHaveBeenCalledTimes(good.length);
  });

  it('sends viewChanged with the tab of home, or with the settings only', () => {
    const { postMessage } = stubWebview();

    sendIntent('viewChanged', { view: 'home', tab: 'game' });
    sendIntent('viewChanged', { view: 'settings' });

    expect(postMessage.mock.calls.map(([envelope]) => [envelope.type, envelope.payload])).toStrictEqual([
      ['viewChanged', { view: 'home', tab: 'game' }],
      ['viewChanged', { view: 'settings' }],
    ]);
  });
});

describe('learning (AD-28)', () => {
  const step = { rev: 2, learnId: 1, stage: 'step', function: 'home', secondsLeft: 10, note: null, result: null };
  const connect = () => {
    const stub = stubWebview();
    const onLearning = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, () => {}, () => {}, () => {}, () => {}, () => {}, () => {}, onLearning);
    return { ...stub, onLearning, send: (payload: unknown) => stub.emit({ v: 1, type: 'learning', payload }) };
  };

  it('passes a good message, and drops an older rev and a bad one', () => {
    const { send, onLearning } = connect();

    send(step);
    send({ ...step, rev: 1 });
    expect(onLearning).toHaveBeenCalledExactlyOnceWith(step);

    send({ ...step, rev: 3, stage: 'other' });
    send({ ...step, rev: 3, learnId: '1' });
    send({ ...step, rev: 3, function: 'volumeUp' });
    send({ ...step, rev: 3, secondsLeft: '10' });
    send({ ...step, rev: 3, note: { kind: 'other' } });
    send({ ...step, rev: 3, result: 'kept' });
    send(null);
    expect(onLearning).toHaveBeenCalledTimes(1);

    send({ rev: 4, learnId: 1, stage: 'trial', function: 'ok', secondsLeft: 20, note: { kind: 'works', function: 'back' } });
    send({ rev: 5, learnId: 1, stage: 'none', result: 'saved' });
    expect(onLearning).toHaveBeenCalledTimes(3);
  });

  it('sends startLearning and decideLearning', () => {
    const { postMessage } = stubWebview();
    sendFocusIntent({ type: 'startLearning', function: 'up' });
    sendFocusIntent({ type: 'decideLearning', learnId: 3, keep: true });
    expect(postMessage.mock.calls.map(([envelope]) => envelope)).toEqual([
      { v: 1, type: 'startLearning', payload: { function: 'up' } },
      { v: 1, type: 'decideLearning', payload: { learnId: 3, keep: true } },
    ]);
  });
});

describe('the computers of Moonlight and their games (AD-29)', () => {
  const game = { gameId: 1, title: 'TEST-GAME-1', cover: { host: 'images', file: 'a.png' }, pinnedAppId: null };
  const computer = { hostId: 'host-1', name: 'TEST-PC-1', state: 'on', listState: 'ready', games: [game, { ...game, gameId: 2, cover: null }] };
  const moonlight = (rev: number, part: object = {}, payload: object = {}) => ({
    v: 1,
    type: 'moonlight',
    payload: { rev, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: null, openFailure: null, computers: [{ ...computer, ...part }], ...payload },
  });

  const connect = () => {
    const { emit, postMessage } = stubWebview();
    const onMoonlight = vi.fn();
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, undefined, undefined, undefined, undefined, onMoonlight);
    return { emit, postMessage, onMoonlight, warn };
  };

  it('takes the message and drops an older rev', () => {
    const { emit, onMoonlight } = connect();

    emit(moonlight(2));
    emit(moonlight(1));
    emit(moonlight(3, {}, { moonlightAppId: null }));

    expect(onMoonlight.mock.calls.map(([message]) => message.rev)).toEqual([2, 3]);
  });

  it.each([
    ['an image without a host', { games: [{ ...game, cover: { file: 'a.png' } }] }],
    ['an image of an unknown host', { games: [{ ...game, cover: { host: 'covers', file: 'a.png' } }] }],
    ['a game without its cover member', { games: [{ gameId: 1, title: 'TEST-GAME-1' }] }],
    ['an unknown state', { state: 'asleep' }],
    ['an unknown list state', { listState: 'old' }],
    ['a computer without games', { games: undefined }],
    ['a computer without a name', { name: undefined }],
    ['a game without its pinnedAppId member', { games: [{ gameId: 1, title: 'TEST-GAME-1', cover: null }] }],
    ['a pinnedAppId of another type', { games: [{ ...game, pinnedAppId: 5 }] }],
  ])('drops a message with %s and logs no name', (_, part) => {
    const { emit, onMoonlight, warn } = connect();

    emit(moonlight(1, part));

    expect(onMoonlight).not.toHaveBeenCalled();
    expect(warn.mock.calls).toEqual([['bridge: invalid moonlight']]);
  });

  it.each([
    ['an unknown state of the program', { program: { state: 'old', version: null } }],
    ['a program without its version member', { program: { state: 'found' } }],
    ['an unknown reason of the failed window', { openFailure: { seq: 1, reason: 'gone' } }],
    ['a failure without a number', { openFailure: { seq: '1', reason: 'failed' } }],
    ['no flag of the refresh', { refreshing: undefined }],
    ['no member of the entry of the website', { linkAppId: undefined }],
  ])('drops a message with %s', (_, payload) => {
    const { emit, onMoonlight, warn } = connect();

    emit(moonlight(1, {}, payload));

    expect(onMoonlight).not.toHaveBeenCalled();
    expect(warn.mock.calls).toEqual([['bridge: invalid moonlight']]);
  });

  it('sends refreshHosts and openMoonlight', () => {
    const { postMessage } = stubWebview();

    sendFocusIntent({ type: 'refreshHosts', hostId: 'host-1' });
    sendFocusIntent({ type: 'openMoonlight' });

    expect(postMessage.mock.calls.map(([envelope]) => [envelope.type, envelope.payload])).toStrictEqual([
      ['refreshHosts', { hostId: 'host-1' }],
      ['openMoonlight', {}],
    ]);
  });

  it('takes an action with the app that Home left, and drops one with a wrong value', () => {
    const { emit } = stubWebview();
    const onAction = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, onAction);
    const home = { kind: 'home', phase: 'press', source: 'keyboard', tsMono: 1 };

    emit({ v: 1, type: 'action', payload: { ...home, fromAppId: 'moonlight' } });
    emit({ v: 1, type: 'action', payload: { ...home, fromAppId: null } });
    emit({ v: 1, type: 'action', payload: { ...home, fromAppId: 5 } });

    expect(onAction).toHaveBeenCalledTimes(2);
  });
});

describe('the game session (AD-30)', () => {
  const computer = { hostId: 'host-1', name: 'TEST-PC-1', state: 'on', listState: 'ready', games: [], running: { gameId: 2, title: null } };
  const payload = {
    rev: 1, moonlightAppId: 'moonlight', linkAppId: null, refreshing: false, program: null, openFailure: null, computers: [computer],
    startingGame: { hostId: 'host-1', gameId: 2 },
    session: { hostId: 'host-1', gameId: 2, title: 'TEST-GAME-2', background: true, gameEnded: false },
    lastOutcome: { hostId: 'host-1', gameId: 2, outcome: 'startFailed', otherGameTitle: null },
  };
  const result = { requestId: 'g1', action: 'launch', ok: false, errorCode: null, conflict: { gameId: 2, title: 'TEST-GAME-2' } };

  const connect = () => {
    const { emit, postMessage } = stubWebview();
    const onMoonlight = vi.fn();
    const onGameResult = vi.fn();
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(() => {}, () => {}, undefined, undefined, undefined, undefined, onMoonlight, onGameResult);
    return { emit, postMessage, onMoonlight, onGameResult, warn };
  };

  it('takes a message with a session, a game that starts and an outcome, and with all of them null', () => {
    const { emit, onMoonlight } = connect();

    emit({ v: 1, type: 'moonlight', payload });
    emit({ v: 1, type: 'moonlight', payload: { ...payload, rev: 2, startingGame: null, session: null, lastOutcome: null, computers: [{ ...computer, running: null }] } });

    expect(onMoonlight).toHaveBeenCalledTimes(2);
  });

  it.each([
    ['a session without its background', { session: { ...payload.session, background: undefined } }],
    ['an unknown outcome', { lastOutcome: { ...payload.lastOutcome, outcome: 'crashed' } }],
    ['a game that starts without a host', { startingGame: { gameId: 2 } }],
    ['a running game without a number', { computers: [{ ...computer, running: { title: 'TEST-GAME-2' } }] }],
  ])('drops a message with %s and logs no name', (_, part) => {
    const { emit, onMoonlight, warn } = connect();

    emit({ v: 1, type: 'moonlight', payload: { ...payload, ...part } });

    expect(onMoonlight).not.toHaveBeenCalled();
    expect(warn.mock.calls).toEqual([['bridge: invalid moonlight']]);
  });

  it('passes a good gameResult and rejects a bad one without its title', () => {
    const { emit, onGameResult, warn } = connect();

    emit({ v: 1, type: 'gameResult', payload: result });
    emit({ v: 1, type: 'gameResult', payload: { ...result, ok: true, conflict: null } });
    emit({ v: 1, type: 'gameResult', payload: { ...result, errorCode: 'other' } });
    emit({ v: 1, type: 'gameResult', payload: { ...result, requestId: 1 } });

    expect(onGameResult).toHaveBeenCalledTimes(2);
    expect(warn.mock.calls).toEqual([['bridge: invalid gameResult'], ['bridge: invalid gameResult']]);
  });

  it('sends launchGame with a game, and without it for the return to the live session', () => {
    const { postMessage } = stubWebview();

    sendFocusIntent({ type: 'launchGame', requestId: 'g1', hostId: 'host-1', gameId: 2 });
    sendFocusIntent({ type: 'launchGame', requestId: 'g2', hostId: 'host-1', gameId: null });

    expect(postMessage.mock.calls.map(([envelope]) => [envelope.type, envelope.payload])).toStrictEqual([
      ['launchGame', { requestId: 'g1', hostId: 'host-1', gameId: 2 }],
      ['launchGame', { requestId: 'g2', hostId: 'host-1' }],
    ]);
  });

  it('sends the end of a game, the disconnect and the start in place of the running game', () => {
    const { postMessage } = stubWebview();

    sendFocusIntent({ type: 'endGame', requestId: 'g1', hostId: 'host-1', gameId: 2 });
    sendFocusIntent({ type: 'disconnectGame', requestId: 'g2', hostId: 'host-1' });
    sendFocusIntent({ type: 'launchGame', requestId: 'g3', hostId: 'host-1', gameId: 3, replaceRunning: true });

    expect(postMessage.mock.calls.map(([envelope]) => [envelope.type, envelope.payload])).toStrictEqual([
      ['endGame', { requestId: 'g1', hostId: 'host-1', gameId: 2 }],
      ['disconnectGame', { requestId: 'g2', hostId: 'host-1' }],
      ['launchGame', { requestId: 'g3', hostId: 'host-1', gameId: 3, replaceRunning: true }],
    ]);
  });

  it('takes a message with a game that closes and the answers of the end and the disconnect', () => {
    const { emit, onMoonlight, onGameResult, warn } = connect();

    emit({ v: 1, type: 'moonlight', payload: { ...payload, endingGame: { hostId: 'host-1', gameId: null } } });
    emit({ v: 1, type: 'gameResult', payload: { requestId: 'g1', action: 'end', ok: false, errorCode: 'endFailed', conflict: null } });
    emit({ v: 1, type: 'gameResult', payload: { requestId: 'g2', action: 'disconnect', ok: true, errorCode: null, conflict: null } });
    emit({ v: 1, type: 'moonlight', payload: { ...payload, rev: 2, endingGame: { gameId: 2 } } });

    expect(onMoonlight).toHaveBeenCalledOnce();
    expect(onGameResult).toHaveBeenCalledTimes(2);
    expect(warn.mock.calls).toEqual([['bridge: invalid moonlight']]);
  });
});

describe('the tile of a pinned game in a snapshot (E03-REQ-18)', () => {
  const pinnedGame = { hostId: 'host-1', gameId: 1, computer: 'on', running: false, gameEnded: false };
  const tile = { appId: 'game-0000000a', category: 'game', state: 'notRunning', title: 'TEST-GAME-1', icon: null, type: 'moonlight', contentTitle: null, unavailableReason: null, computer: null, otherGameTitle: null, pinnedGame };
  const snapshot = (app: object, rev: number) => ({
    v: 1,
    type: 'snapshot',
    payload: { rev, screen: 'placeholder', configErrors: [], apps: [app], focusRequest: null, shellOsk: false, update: { available: false, version: null, phase: 'idle' }, userName: '', computersUnreadable: false, configRecovery: null },
  });

  it('takes the members of a pinned game and drops a tile with a broken or missing one', () => {
    const { emit } = stubWebview();
    const onSnapshot = vi.fn();
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    connectBridge(onSnapshot, () => {});

    emit(snapshot(tile, 1));
    emit(snapshot({ ...tile, otherGameTitle: 'TEST-GAME-2', state: 'failed' }, 2));
    emit(snapshot({ ...tile, pinnedGame: null }, 3));
    expect(onSnapshot).toHaveBeenCalledTimes(3);

    const bad = [
      { ...tile, pinnedGame: undefined },
      { ...tile, otherGameTitle: undefined },
      { ...tile, otherGameTitle: 5 },
      { ...tile, pinnedGame: {} },
      { ...tile, pinnedGame: { ...pinnedGame, computer: 'asleep' } },
      { ...tile, pinnedGame: { ...pinnedGame, running: undefined } },
      { ...tile, pinnedGame: { ...pinnedGame, gameId: '1' } },
    ];
    bad.forEach((app, index) => emit(snapshot(app, index + 4)));
    expect(onSnapshot).toHaveBeenCalledTimes(3);
  });

  it('sends launchGame from a tile with its appId, and without one from the computer screen', () => {
    const { postMessage } = stubWebview();

    sendFocusIntent({ type: 'launchGame', requestId: 'g1', hostId: 'host-1', gameId: 1, appId: 'game-0000000a' });
    sendFocusIntent({ type: 'launchGame', requestId: 'g2', hostId: 'host-1', gameId: 1 });

    expect(postMessage.mock.calls.map(([envelope]) => envelope.payload)).toEqual([
      { requestId: 'g1', hostId: 'host-1', gameId: 1, appId: 'game-0000000a' },
      { requestId: 'g2', hostId: 'host-1', gameId: 1 },
    ]);
  });
});
