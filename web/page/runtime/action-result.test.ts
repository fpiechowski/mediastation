// Ticket 12.1 (AD-7): the page replies to every `action` handled by a ServiceDriver with `actionResult {target}`, under the action's `id`.
// A driver exception and a service without a driver send no reply; the host then has only the delivery result.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServiceDriver } from './driver';
import { start, type PageConfig, type PageWindow } from './runtime';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

interface FakeWindow extends PageWindow {
  [key: string]: unknown;
  info: string[];
  warn: string[];
}

function fakeWindow(): FakeWindow {
  const info: string[] = [];
  const warn: string[] = [];
  const win: FakeWindow = {
    top: null,
    navigator: {},
    console: { info: (message: string) => info.push(message), warn: (message: string) => warn.push(message) },
    document: {} as Document,
    location: { pathname: '/browse', assign: () => {}, replace: () => {} },
    history: { length: 1, back: () => {} },
    MutationObserver: class {
      observe() {}
    } as unknown as typeof MutationObserver,
    innerWidth: 1920,
    performance: { now: () => 0 },
    getComputedStyle: () => ({}) as CSSStyleDeclaration,
    info,
    warn,
    addEventListener() {},
  };
  (win as { top: unknown }).top = win;
  return win;
}

type Envelope = { v: number; type: string; id: unknown; payload: unknown };

function attach(win: FakeWindow): Envelope[] {
  const sent: Envelope[] = [];
  win[config.binding] = (json: string) => sent.push(JSON.parse(json) as Envelope);
  return sent;
}

const action = (id: string, key: string) => JSON.stringify({ v: 1, type: 'action', id, payload: { key, repeat: false } });
const replies = (sent: readonly Envelope[]) => sent.filter((message) => message.type === 'actionResult');
const driverWith = (onAction: ServiceDriver['onAction']): ServiceDriver => ({ onAction, onBack: () => true, recognizeScreen: () => null, onScreen: () => {}, passesRawKeys: () => false });

beforeEach(() => vi.useFakeTimers());
afterEach(() => vi.useRealTimers());

describe('PageRuntime: `actionResult`', () => {
  it.each(['none', 'ring', 'card', 'header', 'player'] as const)('the target %s goes back under the id of the action', (target) => {
    const win = fakeWindow();
    const sent = attach(win);
    const runtime = start(config, win, { netflix: driverWith(() => target) })!;

    expect(runtime.deliver(action('x-a7', 'ok'))).toBe('handled');

    expect(replies(sent)).toEqual([{ v: 1, type: 'actionResult', id: 'x-a7', payload: { target } }]);
  });

  it('the reply follows what the driver sent while handling the key', () => {
    const win = fakeWindow();
    const sent = attach(win);
    const runtime = start(config, win, {
      netflix: driverWith((_key, api) => {
        api.trustedKey('Space');
        return 'player';
      }),
    })!;

    runtime.deliver(action('x-a8', 'ok'));

    expect(sent.slice(1).map((message) => message.type)).toEqual(['trustedKey', 'actionResult']);
  });

  it('each action has its own reply', () => {
    const win = fakeWindow();
    const sent = attach(win);
    const results = ['ring', 'card'] as const;
    let call = 0;
    const runtime = start(config, win, { netflix: driverWith(() => results[call++]!) })!;

    runtime.deliver(action('x-a1', 'ok'));
    runtime.deliver(action('x-a2', 'ok'));

    expect(replies(sent).map((message) => [message.id, (message.payload as { target: string }).target])).toEqual([
      ['x-a1', 'ring'],
      ['x-a2', 'card'],
    ]);
  });

  it('a driver exception gives error and no reply', () => {
    const win = fakeWindow();
    const sent = attach(win);
    const runtime = start(config, win, {
      netflix: driverWith(() => {
        throw new Error('driver');
      }),
    })!;

    expect(runtime.deliver(action('x-a3', 'ok'))).toBe('error');

    expect(replies(sent)).toEqual([]);
  });

  it('a service without a driver only logs on the page and sends no reply', () => {
    const win = fakeWindow();
    const sent = attach(win);
    const runtime = start({ ...config, service: 'browserhost-sample' }, win)!;

    expect(runtime.deliver(action('x-a4', 'ok'))).toBe('handled');

    expect(win.info).toEqual(['[MediaStation] action ok']);
    expect(replies(sent)).toEqual([]);
  });

  it('a bad payload and a duplicate id send no reply', () => {
    const win = fakeWindow();
    const sent = attach(win);
    const onAction = vi.fn<ServiceDriver['onAction']>(() => 'ring');
    const runtime = start(config, win, { netflix: driverWith(onAction) })!;

    expect(runtime.deliver(action('x-a5', 'back'))).toBe('error');
    expect(runtime.deliver(action('x-a6', 'ok'))).toBe('handled');
    expect(runtime.deliver(action('x-a6', 'ok'))).toBe('duplicate');

    expect(onAction).toHaveBeenCalledTimes(1);
    expect(replies(sent).map((message) => message.id)).toEqual(['x-a6']);
  });

  // AD-13, DW-207: the reply carries the value as it is, and the page writes one line that names the cause for the author of a hotfix.
  it('a target outside the Core list goes back as it is, with one console warning', () => {
    const win = fakeWindow();
    const sent = attach(win);
    const runtime = start(config, win, { netflix: driverWith(() => 'newTarget' as never) })!;

    expect(runtime.deliver(action('x-a9', 'ok'))).toBe('handled');

    expect(replies(sent)).toEqual([{ v: 1, type: 'actionResult', id: 'x-a9', payload: { target: 'newTarget' } }]);
    expect(win.warn).toEqual(["[MediaStation] actionResult: target outside the Core list; a driver hotfix returns 'other'"]);
  });

  it('a name of the prototype is not a target', () => {
    const win = fakeWindow();
    attach(win);
    const runtime = start(config, win, { netflix: driverWith(() => 'constructor' as never) })!;

    runtime.deliver(action('x-a10', 'ok'));

    expect(win.warn).toHaveLength(1);
  });

  it.each(['none', 'panel', 'other'] as const)('the known target %s gives no warning', (target) => {
    const win = fakeWindow();
    attach(win);
    const runtime = start(config, win, { netflix: driverWith(() => target) })!;

    runtime.deliver(action('x-a11', 'ok'));

    expect(win.warn).toEqual([]);
  });
});
