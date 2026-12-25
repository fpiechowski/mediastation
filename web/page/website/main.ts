// Entry of the script of an own website tile (AD-31, ticket 2.3): the only MediaStation code in a page that is not ours. The host registers
// it in an isolated world, so the page cannot see the binding or call it. It sends `hello` and `textFocus` and nothing else, and it receives nothing.
// The host wraps the file in a function with the parameter `__msPageConfig` (BrowserLaunch.BuildWebsiteScript), so it adds no global name.
import { createBridge } from '../runtime/bridge';
import { watchTextFocus, type TextFocusWindow } from '../runtime/text-focus';

interface WebsiteConfig {
  /** The name of the binding of the host in the isolated world. */
  binding: string;
}

/** The part of `window` that the script uses. */
interface WebsiteWindow extends TextFocusWindow {
  readonly top: unknown;
  readonly navigator: { readonly webdriver?: boolean };
}

declare const __msPageConfig: WebsiteConfig;

/**
 * How long the script waits after a return from the back/forward cache before it speaks. The restored world still has the function of the
 * binding, but a call is lost without an error until the host adds the binding again for the navigation (measured in headless Edge, ticket 2.3).
 */
const RESTORE_DELAY_MS = 500;

function start(config: WebsiteConfig, win: WebsiteWindow): void {
  // A field in an embedded part of the page opens no keyboard by itself; the Keyboard button works there (AD-31).
  if (win.top !== win) return;

  const { bridge, restartWaiting } = createBridge(win, config.binding);
  const hello = (): void => bridge.send('hello', { service: 'website', driverVersion: null, webdriver: win.navigator.webdriver === true });

  // `hello` goes first: the fact of a field comes from an event of the document, which cannot fire before this script ends.
  hello();

  // Each field that gets the focus is a fact of its own: the user can close the keyboard over one field and then click the next one, and no message
  // of the host tells the script that the keyboard is closed. This listener goes before the one of the watcher, which then sends `true` again. The
  // same element again is no new field: the window gives the focus back to it when the user returns from Home.
  let last: unknown = null;
  win.addEventListener(
    'focusin',
    (event) => {
      const { target } = event as FocusEvent;
      if (target === last) return;
      last = target;
      if (textFocus.isFieldActive()) textFocus.pageHidden();
    },
    true,
  );
  const textFocus = watchTextFocus(win, (active) => bridge.send('textFocus', { active }), false);

  // Back/forward cache: the document comes back with the same focus, and the host must get it again.
  win.addEventListener('pagehide', () => textFocus.pageHidden());
  win.addEventListener('pageshow', (event) => {
    if ((event as { persisted?: boolean }).persisted !== true) return;
    setTimeout(() => {
      restartWaiting();
      hello();
      // Sends the fact again, also when a focus event of the wait was lost: `hello` makes the host forget it.
      textFocus.pageHidden();
      textFocus.flush();
    }, RESTORE_DELAY_MS);
  });
}

start(__msPageConfig, window);
