// The document scrollbar on `/watch` (ticket backlog-25). Netflix leaves the document scrollable while it plays, so the browser draws a bar at the right edge of
// the window. One constructed sheet, adopted like the sheets of `idle-cursor.ts` (no DOM node), hides the bar and leaves scrolling alone (the gutter of the bar goes with it; no `overflow` rule changes the layout).
// A leaf like `watch-dom.ts`: it does not import the driver; the driver says whether the address is `/watch`.

/** `:root` is the scroller of the window; `body` covers a page where `body` is the scroll container. Only the bar goes: no `overflow` rule. */
export const HIDE_SCROLLBAR = ':root, body { scrollbar-width: none !important; }';

// The bundle runs once per document; the map also keeps tests that start many runtimes on one window apart.
const sheets = new WeakMap<Document, CSSStyleSheet>();

function sheetOf(document: Document): CSSStyleSheet {
  const known = sheets.get(document);
  if (known !== undefined) return known;
  const Sheet = (document.defaultView as (Window & { CSSStyleSheet?: new () => CSSStyleSheet }) | null)?.CSSStyleSheet;
  const sheet = new Sheet!();
  sheet.replaceSync(HIDE_SCROLLBAR);
  sheets.set(document, sheet);
  return sheet;
}

/**
 * Makes the sheet follow the address: enabled and adopted on `/watch`, disabled elsewhere. It is built on the first `/watch` and kept for the document.
 * The page may replace `adoptedStyleSheets`, so an enabled sheet that is missing from the list goes back at the end; other sheets stay as they are.
 * A window without the API gets nothing and the scrollbar stays: this never throws, so the rest of the tick runs.
 */
export function syncScrollbar(document: Document, onWatch: boolean): void {
  try {
    const sheet = onWatch ? sheetOf(document) : sheets.get(document);
    if (sheet === undefined) return;
    sheet.disabled = !onWatch;
    if (onWatch && !document.adoptedStyleSheets.includes(sheet)) document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
  } catch {
    // No constructed sheets: the scrollbar stays visible.
  }
}
