// @vitest-environment jsdom
// Rozpoznawanie ekranów (AD-7, wpis 8) na fixture'ach z realnych zrzutów: każdy ekran i `root`, oraz wiersze macierzy planu,
// których fixture nie pokazuje. Ścieżka jest parametrem, bo `recognizeScreen` czyta ją z przekazanego okna.
import { describe, expect, it } from 'vitest';
import type { PageScreen } from '../../../contracts/generated/page-screen';
import { netflixDriver } from './driver';
import browse from './fixtures/browse.html?raw';
import error from './fixtures/error.html?raw';
import limit from './fixtures/limit.html?raw';
import login from './fixtures/login.html?raw';
import modal from './fixtures/modal.html?raw';
import profiles from './fixtures/profiles.html?raw';
import search from './fixtures/search.html?raw';
import title from './fixtures/title.html?raw';
import watch from './fixtures/watch.html?raw';

const page = (body: string) => `<!doctype html><html lang="pl"><body>${body}</body></html>`;

function recognize(html: string, pathname: string): PageScreen | null {
  return netflixDriver.recognizeScreen({ document: new DOMParser().parseFromString(html, 'text/html'), location: { pathname } });
}

const NAV_HOME = '<a data-uia="nav-home"></a>';
const MODAL = '<div data-uia="modal-motion-container-DETAIL_MODAL"></div>';
const GATE = '<div data-uia="profile-gate-screen"></div>';
const WATCH_VIEW = '<div data-uia="watch-video"></div>';
const LOADING_VIEW = '<div data-uia="watch-video"><div data-uia="watch-video-loading-view"></div></div>';
const POLISH_LIMIT = 'Zbyt wiele osób korzysta teraz z Twojego konta.';
const ENGLISH_LIMIT = 'Too many people are using your account right now.';

const PROFILES = { name: 'profiles', root: true };
const BROWSE = { name: 'browse', root: true };
const MODAL_SCREEN = { name: 'modal', root: false };
const TITLE = { name: 'title', root: false };
const SEARCH = { name: 'search', root: false };
const WATCH = { name: 'watch', root: false };
const LIMIT = { name: 'limit', root: true };
const ERROR = { name: 'error', root: true };

describe('recognizeScreen na fixture’ach: ekran i root', () => {
  it.each([
    ['profiles.html', profiles, '/browse', PROFILES],
    ['browse.html', browse, '/browse', BROWSE],
    ['modal.html', modal, '/browse', MODAL_SCREEN],
    ['title.html', title, '/title/1', TITLE],
    ['search.html', search, '/search', SEARCH],
    ['watch.html', watch, '/watch/1', WATCH],
    ['limit.html', limit, '/watch/1', LIMIT],
    ['error.html', error, '/watch/1', ERROR],
  ])('%s', (_name, html, path, expected) => {
    expect(recognize(html, path)).toEqual(expected);
  });

  it('login.html: null, bo logowania nie ma na liście ekranów, a fallback należy do runtime', () => {
    expect(recognize(login, '/pl/login')).toBeNull();
  });

  it('root jest prawdą dokładnie dla browse, profiles, limit i error', () => {
    const screens = [recognize(profiles, '/browse'), recognize(browse, '/browse'), recognize(modal, '/browse'), recognize(title, '/title/1'), recognize(search, '/search'), recognize(watch, '/watch/1'), recognize(limit, '/watch/1'), recognize(error, '/watch/1')];

    expect(screens.filter((screen) => screen?.root).map((screen) => screen!.name).sort()).toEqual(['browse', 'error', 'limit', 'profiles']);
    expect(screens.filter((screen) => screen?.root === false).map((screen) => screen!.name).sort()).toEqual(['modal', 'search', 'title', 'watch']);
  });
});

describe('recognizeScreen: strony członka', () => {
  it.each(['/browse', '/browse/genre/83', '/browse/my-list', '/latest', '/games', '/browse/'])('%s z nav-home to browse', (path) => {
    expect(recognize(page(NAV_HOME), path)).toEqual(BROWSE);
  });

  it.each(['/browsers', '/gamesx', '/latest-x', '/', '/account', '/NotFound'])('%s z nav-home to nieznana ścieżka', (path) => {
    expect(recognize(page(NAV_HOME), path)).toBeNull();
  });

  it('/browse bez nav-home i bez bramki to ładowanie', () => {
    expect(recognize(page('<nav data-uia="navigation"></nav>'), '/browse')).toBeNull();
  });

  it('search bez nav-home to ładowanie, a /searches to nie wyszukiwanie', () => {
    expect(recognize(page('<div data-uia="search-page"></div>'), '/search')).toBeNull();
    expect(recognize(page(NAV_HOME), '/searches')).toBeNull();
  });
});

describe('recognizeScreen: modal i karta tytułu', () => {
  it.each(['/browse', '/search', '/browse/my-list', '/latest'])('modal nad %s', (path) => {
    expect(recognize(page(NAV_HOME + MODAL), path)).toEqual(MODAL_SCREEN);
  });

  it('modal bez nav-home to nadal modal', () => {
    expect(recognize(page(MODAL), '/browse')).toEqual(MODAL_SCREEN);
  });

  it('/title z modalem, z samym nav-home i bez obu', () => {
    expect(recognize(page(NAV_HOME + MODAL), '/title/1')).toEqual(TITLE);
    expect(recognize(page(MODAL), '/title/1')).toEqual(TITLE);
    expect(recognize(page(NAV_HOME), '/title/1')).toEqual(TITLE);
    expect(recognize(page('<div></div>'), '/title/1')).toBeNull();
  });

  it('/titles z modalem to modal, nie karta tytułu', () => {
    expect(recognize(page(MODAL), '/titles')).toEqual(MODAL_SCREEN);
  });
});

describe('recognizeScreen: odtwarzacz', () => {
  it('widok ładowania to watch', () => {
    expect(recognize(page(LOADING_VIEW), '/watch/1')).toEqual(WATCH);
  });

  it('samo watch-video poza /watch nie jest odtwarzaczem', () => {
    expect(recognize(page(WATCH_VIEW), '/browse')).toBeNull();
    expect(recognize(page(WATCH_VIEW), '/watchlist')).toBeNull();
  });

  it('/watch bez watch-video to ładowanie', () => {
    expect(recognize(page('<div></div>'), '/watch/1')).toBeNull();
  });
});

describe('recognizeScreen: limit', () => {
  const errorView = (text: string) => `<div class="error-page player"><h1>${text}</h1></div>`;

  it.each([
    POLISH_LIMIT,
    ENGLISH_LIMIT,
    'Zbyt dużo urządzeń',
    'Your account is in use on too many devices',
    'Limit ekranów',
    'Limit urządzeń',
    'Konto jest używane na zbyt wielu urządzeniach.',
    'Zbyt wiele ekranów',
    'Too many screens',
    'Upgrade to watch on more screens',
    'Your account is in use on another device',
  ])('tekst w widoku błędu: %s', (text) => {
    expect(recognize(page(errorView(text)), '/watch/1')).toEqual(LIMIT);
  });

  it.each([POLISH_LIMIT, ENGLISH_LIMIT])('sam tekst w body na /watch bez video: %s', (text) => {
    expect(recognize(page(`${LOADING_VIEW}<p>${text}</p>`), '/watch/1')).toEqual(LIMIT);
  });

  it.each(['script', 'style', 'noscript'])('zdanie limitu w %s na /watch bez video to nie limit', (tag) => {
    expect(recognize(page(`${LOADING_VIEW}<${tag}>${POLISH_LIMIT}</${tag}>`), '/watch/1')).toEqual(WATCH);
  });

  it('tekst w body na /watch z video to odtwarzacz', () => {
    expect(recognize(page(`<div data-uia="watch-video"><video></video></div><p>${POLISH_LIMIT}</p>`), '/watch/1')).toEqual(WATCH);
  });

  it('tekst w body poza /watch nie jest limitem', () => {
    expect(recognize(page(`${NAV_HOME}<p>${POLISH_LIMIT}</p>`), '/browse')).toEqual(BROWSE);
  });

  it('inny tekst w widoku błędu to error', () => {
    expect(recognize(page(errorView('Akcja 1')), '/watch/1')).toEqual(ERROR);
  });

  it.each(['script', 'style', 'noscript'])('zdanie limitu w %s w widoku błędu to error', (tag) => {
    expect(recognize(page(errorView(`<${tag}>${POLISH_LIMIT}</${tag}>`)), '/watch/1')).toEqual(ERROR);
  });
});

describe('recognizeScreen: błąd', () => {
  it.each(['<div class="error-page not-found"></div>', '<div class="nfp-fatal-error-view"></div>', '<div class="watch-video--error-view"></div>'])('%s', (html) => {
    expect(recognize(page(html), '/NotFound')).toEqual(ERROR);
  });

  it('grecaptcha-error na logowaniu nie jest błędem', () => {
    expect(recognize(page('<div class="grecaptcha-error"></div>'), '/login')).toBeNull();
  });

  it('błąd wygrywa z bramką, modalem i odtwarzaczem', () => {
    expect(recognize(page(`<div class="error-page"></div>${GATE}`), '/browse')).toEqual(ERROR);
    expect(recognize(page(`<div class="error-page"></div>${MODAL}`), '/browse')).toEqual(ERROR);
    expect(recognize(page(`<div class="error-page"></div>${WATCH_VIEW}`), '/watch/1')).toEqual(ERROR);
  });

  it('limit w body na /watch wygrywa z bramką, a bramka z odtwarzaczem i modalem', () => {
    expect(recognize(page(`${GATE}<p>${POLISH_LIMIT}</p>`), '/watch/1')).toEqual(LIMIT);
    expect(recognize(page(GATE + WATCH_VIEW), '/watch/1')).toEqual(PROFILES);
    expect(recognize(page(GATE + MODAL), '/browse')).toEqual(PROFILES);
  });

  it('odtwarzacz wygrywa z kartą tytułu i modalem', () => {
    expect(recognize(page(WATCH_VIEW + MODAL), '/watch/1')).toEqual(WATCH);
  });
});

describe('recognizeScreen: prefiks języka', () => {
  it.each([
    ['/pl/browse', NAV_HOME, BROWSE],
    ['/pl-pl/browse', NAV_HOME, BROWSE],
    ['/PL/latest', NAV_HOME, BROWSE],
    ['/pl/search', NAV_HOME, SEARCH],
    ['/pl/title/1', NAV_HOME, TITLE],
    ['/pl-pl/watch/1', WATCH_VIEW, WATCH],
  ])('%s jak bez prefiksu', (path, html, expected) => {
    expect(recognize(page(html), path)).toEqual(expected);
  });

  it('sam prefiks to pusta ścieżka', () => {
    expect(recognize(page(NAV_HOME), '/pl')).toBeNull();
  });

  it.each(['/plx/browse', '/pl-plx/browse', '/p/browse'])('%s to nie prefiks', (path) => {
    expect(recognize(page(NAV_HOME), path)).toBeNull();
  });
});

describe('recognizeScreen: wielkość liter w ścieżce', () => {
  it.each([
    ['/Browse', NAV_HOME, BROWSE],
    ['/LATEST', NAV_HOME, BROWSE],
    ['/Search', NAV_HOME, SEARCH],
    ['/Title/1', NAV_HOME, TITLE],
    ['/Watch/1', WATCH_VIEW, WATCH],
    ['/PL/WATCH/1', WATCH_VIEW, WATCH],
  ])('%s jak małymi literami', (path, html, expected) => {
    expect(recognize(page(html), path)).toEqual(expected);
  });
});

describe('recognizeScreen: bramka', () => {
  it.each(['<div data-uia="profile-gate-screen"></div>', '<div data-uia="profile-selector"></div>'])('%s', (html) => {
    expect(recognize(page(html), '/browse')).toEqual(PROFILES);
  });

  it('bramka nie patrzy na ścieżkę', () => {
    expect(recognize(page(GATE), '/')).toEqual(PROFILES);
  });
});
