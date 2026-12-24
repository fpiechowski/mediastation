// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

// The entry module renders the application and registers its listeners on import; the cursor timer is one of them (UX-13).
vi.mock('./App', () => ({ App: () => null }));

describe('the cursor of the shell (UX-13)', () => {
  beforeEach(() => {
    document.body.innerHTML = '<div id="root"></div>';
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('shows the cursor on a mouse move and hides it after 3 s without one', async () => {
    await import('./main');
    const root = document.documentElement;
    expect(root.classList.contains('pointer-active')).toBe(false);

    window.dispatchEvent(new MouseEvent('mousemove'));
    expect(root.classList.contains('pointer-active')).toBe(true);

    vi.advanceTimersByTime(2999);
    expect(root.classList.contains('pointer-active')).toBe(true);
    vi.advanceTimersByTime(1);
    expect(root.classList.contains('pointer-active')).toBe(false);

    // A second move starts the 3 s again.
    window.dispatchEvent(new MouseEvent('mousemove'));
    vi.advanceTimersByTime(2000);
    window.dispatchEvent(new MouseEvent('mousemove'));
    vi.advanceTimersByTime(2999);
    expect(root.classList.contains('pointer-active')).toBe(true);
    vi.advanceTimersByTime(1);
    expect(root.classList.contains('pointer-active')).toBe(false);
  });
});
