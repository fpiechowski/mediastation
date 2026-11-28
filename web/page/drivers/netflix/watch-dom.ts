// DOM facts of the Netflix `watch` view shared by the driver and the audio and subtitle panel (AD-6): selectors, the overlay buttons and the
// scroll guard. A leaf module: it imports neither `driver.ts` nor the panel controller.
import type { PageActionResult } from '../../../contracts/generated/page-action-result';
import type { FocusEngine } from '../../runtime/focus';

export type ActionTarget = PageActionResult['target'];

export const WATCH_VIEW = '[data-uia="watch-video"]';
export const BUTTON = 'button, [role="button"]';
// Bez `control-next` i `control-episodes`, bo są widoczne przez cały odcinek, i bez `watch-credits-seamless-button`, bo OK ma przejść do następnego odcinka (pomiar).
export const PROMPTS = '[data-uia^="player-skip-"], [data-uia^="next-episode-seamless-button"]';
// Własne przyciski odtwarzacza ze zrzutów `watch*.html`. Struktury ekranów „Czy nadal oglądasz?” i końca serialu nikt nie zmierzył,
// więc nakładka to każdy inny pokazany przycisk w `WATCH_VIEW`. Napisy i wyjście są tu, bo przy nich OK ma dalej pauzować (7.14).
// Pasek kontrolek (`controls-*`) i oś czasu zmierzone na żywo 2026-11-06: suwak `timeline-knob` w `controls-standard` (dowody 20261106-013906).
export const PANEL = '[data-uia="selector-audio-subtitle"]';
// The roots of the episode and speed panels (ticket 13.7, D2): their items are `role="button"` or hold `button` elements, so without these roots
// in `CHROME` an open panel would count as an overlay (W6). The volume panel (ticket 13.8) holds only `div` elements, but its root is here too.
export const EPISODES_PANEL = '[data-uia="selector-episode"]';
export const SPEED_PANEL = '[data-uia="watch-video-speed-controls"]';
export const VOLUME_PANEL = '[data-uia="watch-video-volume-content"]';
/** The root of every panel of the control bar. */
export const PANELS = `${PANEL}, ${EPISODES_PANEL}, ${SPEED_PANEL}, ${VOLUME_PANEL}`;
export const CHROME = `[data-uia^="control-"], [data-uia^="controls-"], [data-uia="timeline"], [data-uia="nfplayer-exit"], ${PROMPTS}, [data-uia="watch-credits-seamless-button"], ${PANELS}`;
// Główna akcja nakładki: pierwszy przycisk z tym słowem w `data-uia`, a bez niego pierwszy przycisk.
const OVERLAY_MAIN = /continue/i;

/** Przycisk siedzi w DOM z `visibility: hidden`, dziedziczonym po kontenerze, zanim się pokaże (pomiar). Przy pokazaniu `opacity: 0` idzie razem z `hidden`, więc jej nie czytamy. */
export function shownOnWatch(document: Document, focus: FocusEngine, button: HTMLElement): boolean {
  return focus.isInView(button) && document.defaultView?.getComputedStyle(button).visibility !== 'hidden';
}

/** Pokazane przyciski nakładki w kolejności dokumentu; przycisk w środku przycisku odtwarzacza też jest odtwarzaczem. */
export function overlayButtons(document: Document, focus: FocusEngine): HTMLElement[] {
  const view = document.querySelector(WATCH_VIEW);
  if (view === null) return [];
  return Array.from(view.querySelectorAll<HTMLElement>(BUTTON)).filter((button) => button.closest(CHROME) === null && shownOnWatch(document, focus, button));
}

export function overlayMain(buttons: readonly HTMLElement[]): HTMLElement {
  return buttons.find((button) => OVERLAY_MAIN.test(button.getAttribute('data-uia') ?? '')) ?? buttons[0]!;
}

/**
 * `set` przewija do środka, a to przesuwało cały odtwarzacz o 45 px (pomiar, dowody 20261101-011545). Przyciski są już na ekranie,
 * więc na czas akcji ich `scrollIntoView` nic nie robi.
 */
export function withoutScroll(buttons: readonly HTMLElement[], action: () => void): void {
  for (const button of buttons) button.scrollIntoView = () => {};
  try {
    action();
  } finally {
    for (const button of buttons) delete (button as Partial<HTMLElement>).scrollIntoView;
  }
}

export const PLAYER = '[data-uia="player"]';

/**
 * Untrusted mouse events at the middle of `element`, as the measurement sent them (`enter`/`leave` do not bubble). `shift` moves the point by a few
 * pixels: the control bar did not wake for the same point twice (measurement 13.1).
 */
export function dispatchMouse(element: HTMLElement, types: readonly string[], shift: { readonly dx: number; readonly dy: number } = { dx: 0, dy: 0 }, buttons = 0): void {
  const { left, top, width, height } = element.getBoundingClientRect();
  dispatchMouseAt(element, types, { x: Math.round(left + width / 2) + shift.dx, y: Math.round(top + height / 2) + shift.dy }, buttons);
}

/** The same events as `dispatchMouse`, at the point (`clientX`, `clientY`) given: the slider takes its value from the point, not from the middle (AD-6 "Suwak"). */
function dispatchMouseAt(element: HTMLElement, types: readonly string[], point: { readonly x: number; readonly y: number }, buttons: number): void {
  const view = element.ownerDocument.defaultView;
  if (view === null) return;
  // Without `view`: React finds the window from the target, and jsdom rejects a window of another realm.
  const at = { clientX: point.x, clientY: point.y, cancelable: true, composed: true, buttons };
  // jsdom may lack `PointerEvent`: a mouse event of the same type is the fallback.
  const Pointer = (view as { PointerEvent?: typeof PointerEvent }).PointerEvent;
  for (const type of types) {
    const bubbles = !type.endsWith('enter') && !type.endsWith('leave');
    const event = type.startsWith('pointer') && Pointer !== undefined ? new Pointer(type, { ...at, bubbles, pointerType: 'mouse', isPrimary: true }) : new view.MouseEvent(type, { ...at, bubbles });
    element.dispatchEvent(event);
  }
}

/** The pointer arriving on `element` (AD-6 "OK na kontrolce", decision 13.3 D2): the events a mouse sends on the way in, with no button down. */
export const HOVER_EVENTS = ['pointerover', 'pointerenter', 'mouseover', 'mouseenter', 'pointermove', 'mousemove'];

/** The whole pointer sequence of a click at the middle of `element`: hover, `down` with the button held, `up`, `click` (`buttons: 1` only between `down` and `up`). */
export function pressPointer(element: HTMLElement): void {
  const { left, top, width, height } = element.getBoundingClientRect();
  pressPointerAt(element, { x: Math.round(left + width / 2), y: Math.round(top + height / 2) });
}

/** The pointer sequence of `pressPointer` at one point of `element`, with no move between `down` and `up`, so the press is never a drag (DW-366). */
export function pressPointerAt(element: HTMLElement, point: { readonly x: number; readonly y: number }): void {
  dispatchMouseAt(element, HOVER_EVENTS, point, 0);
  dispatchMouseAt(element, ['pointerdown', 'mousedown'], point, 1);
  dispatchMouseAt(element, ['pointerup', 'mouseup'], point, 0);
  dispatchMouseAt(element, ['click'], point, 0);
}
