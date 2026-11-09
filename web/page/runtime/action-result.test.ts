// Ticket 12.1 (AD-7): the page replies to every `action` handled by a ServiceDriver with `actionResult {target}`, under the action's `id`.
// A driver exception and a service without a driver send no reply; the host then has only the delivery result.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ServiceDriver } from './driver';
import { start, type PageConfig, type PageWindow } from './runtime';

const config: PageConfig = { binding: '__msBridge', deliverEvent: '__msDeliver', service: 'netflix', driverVersion: '0.0.0' };

interface FakeWindow extends PageWindow {
  [key: string]: unknown;
  info: string[];
}

function fakeWindow(): FakeWindow {
  const info: string[] = [];
  const win: FakeWindow = {
    top: null,
    navigator: {},
    console: { info: (message: string) => info.push(message) },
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

const action = (id: string, key: string) => JSON.stringify({ v: 1, type: 'action', id, payload: { key } });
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
});
