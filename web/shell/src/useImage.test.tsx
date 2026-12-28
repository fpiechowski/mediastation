// @vitest-environment jsdom
// A picture that does not load (E02-REQ-22): the fallback, no second request for the same file, and a new try for another file.
import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { AppSnapshot } from '../../contracts/generated/shell-snapshot';
import { SettingRow } from './SettingRow';
import { Tile } from './Tile';
import { forgetFailedImages } from './useImage';

const tile = (file: string): AppSnapshot => ({
  appId: 'program-0a1b2c3d',
  category: 'video',
  state: 'notRunning',
  title: 'Amp',
  icon: { host: 'images', file },
  type: 'native',
  contentTitle: null,
  unavailableReason: null,
  computer: null,
  otherGameTitle: null,
  pinnedGame: null,
});

describe('a picture that does not load', () => {
  let container: HTMLDivElement;
  let root: Root;

  beforeEach(() => {
    vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
    container = document.createElement('div');
    document.body.append(container);
    root = createRoot(container);
  });

  afterEach(() => {
    act(() => root.unmount());
    container.remove();
    vi.unstubAllGlobals();
  });

  const image = () => container.querySelector('img');
  const fail = () => act(() => void image()!.dispatchEvent(new Event('error')));

  it('gives the name on a tile, also for the next snapshot with the same file; another file is loaded', () => {
    const draw = (file: string) => act(() => root.render(<Tile app={tile(file)} focused={false} language="pl" />));

    draw('lost.png');
    fail();
    expect(image()).toBeNull();
    expect(container.querySelector('.tile__mark')!.textContent).toBe('Amp');

    draw('lost.png');
    expect(image()).toBeNull();

    draw('new.png');
    expect(image()!.getAttribute('src')).toBe('https://images.mediastation.example/new.png');
  });

  it('is loaded once more after a new program list, because App wrote the lost file again', () => {
    const draw = () => act(() => root.render(<Tile app={tile('back.png')} focused={false} language="pl" />));

    draw();
    fail();
    expect(image()).toBeNull();

    forgetFailedImages();
    draw();
    expect(image()!.getAttribute('src')).toBe('https://images.mediastation.example/back.png');
  });

  it('gives the symbol in a row, also after the row is drawn again', () => {
    const draw = (key: number) =>
      act(() =>
        root.render(<SettingRow key={key} label="Amp" value="" icon="web_asset" image={{ host: 'images', file: 'lost-row.png' }} focused={false} onClick={() => {}} />),
      );

    draw(1);
    fail();
    expect(image()).toBeNull();
    expect(container.querySelector('.material-symbols')!.textContent).toBe('web_asset');

    draw(2);
    expect(image()).toBeNull();
  });
});
