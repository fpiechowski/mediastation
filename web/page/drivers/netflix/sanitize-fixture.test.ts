// @vitest-environment jsdom
// Plik jest poza `tsc` (tsconfig.json: exclude), bo importuje skrypt `.mjs` bez deklaracji typów. Treści „z konta” są tu zmyślone.
import { describe, expect, it } from 'vitest';
import { CARD_KINDS, CONTROLS, KEPT_UIA, MAX_PANEL_ITEMS, PANEL_LIST_CURRENT, PANEL_LIST_ITEMS, sanitizeFixture } from '../../../scripts/sanitize-fixture.mjs';
import { netflixDriver } from './driver';
import { findForbidden } from './fixture-guard';
import panelFixture from './fixtures/watch-audio-subtitle.html?raw';

const TITLE = 'Tajny Film Zeta';
const PROFILE = 'Ania Kowalska';
const VIDEO_ID = '81234567';
const PROFILE_ID = 'QWERTYUIOPASDFGH';
const SECRETS = [TITLE, PROFILE, VIDEO_ID, PROFILE_ID, 'Tajny', 'Kowalska', 'sekret'];

// Każdy atrybut i każdy tekst niesie sekret, także na elementach, które zostają.
const everywhere = `class="${TITLE}" id="${TITLE}" title="${TITLE}" alt="${TITLE}" aria-labelledby="${TITLE}" aria-description="${TITLE}" data-x="${TITLE}" name="${TITLE}" value="${TITLE}" placeholder="${TITLE}" dir="${TITLE}" lang="${TITLE}" src="https://sekret.test/${VIDEO_ID}" srcset="${TITLE}" style="color: red" poster="${TITLE}" onclick="${TITLE}"`;

const dump = `<!doctype html>
<html lang="en-PL" class="${TITLE}">
<head><title>${TITLE}</title><meta name="x" content="${TITLE}"><style>.a { content: '${TITLE}'; }</style><script data-uia="https://sekret.test/${VIDEO_ID}">var a = '${TITLE}';</script></head>
<body class="${TITLE}" style="overflow: hidden">
  <!-- ${TITLE} -->
  <nav data-uia="navigation" ${everywhere}>${TITLE}
    <a data-uia="nav-home" href="/browse?sekret=${VIDEO_ID}" aria-label="${TITLE}" ${everywhere}>${TITLE}</a>
    <a data-uia="navigation+profile-menu+switch-profile-${PROFILE_ID}" href="/account/profile/transfer/${PROFILE_ID}">${PROFILE}</a>
    <a data-uia="${TITLE} footer-link" href="/${TITLE}">${TITLE}</a>
  </nav>
  <div data-uia="profile-gate-screen">
    <div data-uia="profile-selector">
      <button data-uia="profile-selector+tile-${PROFILE_ID}" aria-label="${PROFILE}" type="button" tabindex="0">${PROFILE}</button>
      <button data-uia="profile-selector+tile-B" aria-label="${PROFILE}">${PROFILE}</button>
      <button data-uia="profile-selector+tile-C" aria-label="${PROFILE}">${PROFILE}</button>
      <button data-uia="profile-selector+tile-D" aria-label="${PROFILE}">${PROFILE}</button>
      <button data-uia="profile-selector+tile-E" aria-label="${PROFILE}">${PROFILE}</button>
    </div>
  </div>
  <div class="wrapper">
    <div data-uia="browse-page-sections">
      ${[1, 2, 3, 4]
        .map(
          (row) => `<section data-uia="carousel-row-section-${row}" aria-labelledby="${TITLE}"><h2>${TITLE}</h2>
            <div data-uia="carousel-scroller"><button data-uia="carousel-hawkins-left-button" aria-label="${TITLE}" tabindex="-1" type="${TITLE}"></button>
            ${Array.from({ length: 10 }, () => `<div class="${TITLE}"><a data-uia="standard-card" href="/title/${VIDEO_ID}" aria-label="${TITLE}" tabindex="0" ${everywhere}>${TITLE}<img alt="${TITLE}" src="https://sekret.test/a.png"></a></div>`).join('')}
            </div></section>`,
        )
        .join('')}
    </div>
  </div>
  <section data-uia="gallery">
    ${Array.from({ length: 10 }, () => `<a data-uia="cloud-game-card" href="/search?q=${TITLE}&jbv=${VIDEO_ID}" aria-label="${TITLE}"></a>`).join('')}
    <a data-uia="${TITLE}-card" href="/title/${VIDEO_ID}" aria-label="${TITLE}"></a>
  </section>
  <div data-uia="modal-motion-container-DETAIL_MODAL" role="dialog" aria-modal="true" aria-labelledby="${TITLE}" tabindex="-1">
    <a data-uia="play-button" href="/watch/${VIDEO_ID}" aria-label="${TITLE}" role="${TITLE}">${TITLE}</a>
    <span data-uia="previewModal-closebtn" role="button" aria-label="${TITLE}" title="${TITLE}"></span>
    <p data-uia="preview-modal-synopsis">${TITLE}</p>
  </div>
  <div data-uia="watch-video"><div data-uia="control-play-pause-pause" aria-label="${TITLE}"><svg data-uia="control-play-pause-pause"><title>${TITLE}</title></svg></div><video src="https://sekret.test/${VIDEO_ID}" aria-label="${TITLE}" poster="${TITLE}"></video></div>
  <input data-uia="field-userLoginId" type="email" value="osoba@sekret.test" name="${TITLE}">
  <input data-uia="field-password" type="password" value="${TITLE}">
  <iframe src="https://sekret.test/"></iframe>
</body>
</html>`;

const sanitize = (html: string = dump) => sanitizeFixture(window, html, { screen: 'browse', date: '2026-10-31' });
const parse = (html: string) => new DOMParser().parseFromString(html, 'text/html');

describe('sanitizeFixture', () => {
  it('wynik nie ma żadnego ciągu ze zrzutu i przechodzi strażnika', () => {
    const fixture = sanitize();

    for (const secret of SECRETS) expect(fixture).not.toContain(secret);
    expect(findForbidden(fixture)).toEqual([]);
  });

  it('pierwszy węzeł to komentarz ze znacznikiem, a html ma lang="pl"', () => {
    const document = parse(sanitize());

    expect(document.firstChild?.nodeType).toBe(Node.COMMENT_NODE);
    expect(document.firstChild?.nodeValue?.trim()).toBe('Zrzut oczyszczony: browse, 2026-10-31.');
    expect(document.documentElement.getAttribute('lang')).toBe('pl');
    expect(document.documentElement.getAttributeNames()).toEqual(['lang']);
    expect(document.compatMode).toBe('CSS1Compat');
  });

  it('tekst wypada w całości', () => {
    expect(parse(sanitize()).documentElement.textContent?.trim()).toBe('');
  });

  it('elementy spoza listy wypadają, a ich wybrane dzieci idą do najbliższego wybranego przodka', () => {
    const document = parse(sanitize());

    expect(document.querySelector('.wrapper, img, h2, iframe, svg, script, style, meta, title, p')).toBeNull();
    const card = document.querySelector('a[data-uia="standard-card"]')!;
    expect(card.parentElement?.getAttribute('data-uia')).toBe('carousel-scroller');
    expect(document.querySelector('[data-uia="browse-page-sections"]')!.parentElement?.localName).toBe('body');
  });

  it('data-uia spoza listy wypada, także z sufiksem profilu i z tytułem', () => {
    const values = [...parse(sanitize()).querySelectorAll('[data-uia]')].map((element) => element.getAttribute('data-uia'));

    expect(values).not.toContain('preview-modal-synopsis');
    expect(values.filter((value) => value!.includes('switch-profile') || value!.includes('footer-link'))).toEqual([]);
  });

  it('limity: 3 wiersze, 8 kart w wierszu, 8 kart galerii, 4 kafelki', () => {
    const document = parse(sanitize());

    const rows = [...document.querySelectorAll('[data-uia^="carousel-row-section-"]')];
    expect(rows.map((row) => row.getAttribute('data-uia'))).toEqual(['carousel-row-section-1', 'carousel-row-section-2', 'carousel-row-section-3']);
    for (const row of rows) expect(row.querySelectorAll('a[data-uia$="-card"]')).toHaveLength(8);
    expect(document.querySelectorAll('[data-uia="gallery"] a[data-uia$="-card"]')).toHaveLength(8);
    expect(document.querySelectorAll('button[data-uia^="profile-selector+tile-"]')).toHaveLength(4);
  });

  it('limit obejmuje też titleCard--container, liczone w modalu, i ucina karty razem z ich zawartością', () => {
    const titleCard = '<div data-uia="titleCard--container" role="button" tabindex="0"><button data-uia="add-to-my-list"></button></div>';
    const html = `<div data-uia="modal-motion-container-DETAIL_MODAL">${titleCard.repeat(12)}<button data-uia="section-expand"></button></div>`;
    const document = parse(sanitize(html));

    expect(document.querySelectorAll('[data-uia="titleCard--container"]')).toHaveLength(8);
    expect(document.querySelectorAll('[data-uia="add-to-my-list"]')).toHaveLength(8);
    expect(document.querySelector('[data-uia="section-expand"]')).not.toBeNull();
  });

  it('modal ma własny kubełek kart: samotne karty poza wierszem go nie zjadają', () => {
    const titleCard = '<div data-uia="titleCard--container"></div>';
    const loneCards = '<a data-uia="standard-card"></a>'.repeat(10);
    const document = parse(sanitize(`${loneCards}<div data-uia="modal-motion-container-DETAIL_MODAL">${titleCard.repeat(9)}</div>`));

    expect(document.querySelectorAll('a[data-uia="standard-card"]')).toHaveLength(8);
    expect(document.querySelectorAll('[data-uia="titleCard--container"]')).toHaveLength(8);
  });

  it('menu sezonów przechodzi z otwartym stanem: `aria-expanded` i role menu, a strażnik je przyjmuje', () => {
    const html = '<div data-uia="modal-motion-container-DETAIL_MODAL"><button data-uia="dropdown-toggle" aria-expanded="true"></button><ul data-uia="dropdown-menu" role="menu"><li data-uia="dropdown-menu-item" role="menuitem" tabindex="0"></li></ul></div>';
    const output = sanitize(html);
    const document = parse(output);

    expect(document.querySelector('[data-uia="dropdown-toggle"]')!.getAttribute('aria-expanded')).toBe('true');
    expect(document.querySelector('[data-uia="dropdown-menu"]')!.getAttribute('role')).toBe('menu');
    expect(document.querySelector('[data-uia="dropdown-menu-item"]')!.getAttribute('role')).toBe('menuitem');
    expect(findForbidden(output)).toEqual([]);
  });

  it('the episode panel keeps `role` option and `aria-selected` from the closed sets (13.7), and other values are dropped', () => {
    const html = '<div data-uia="selector-episode"><div data-uia="season-pane"><div data-uia="season-pane-item-8123" role="option" aria-selected="true"></div></div><div data-uia="episode-pane"><div data-uia="episode-pane-item" role="listbox" aria-selected="maybe"></div></div></div>';
    const output = sanitize(html);
    const document = parse(output);

    expect(document.querySelector('[data-uia="season-pane-item-1"]')!.getAttribute('role')).toBe('option');
    expect(document.querySelector('[data-uia="season-pane-item-1"]')!.getAttribute('aria-selected')).toBe('true');
    expect(document.querySelector('[data-uia="episode-pane-item"]')!.hasAttribute('role')).toBe(false);
    expect(document.querySelector('[data-uia="episode-pane-item"]')!.hasAttribute('aria-selected')).toBe(false);
    expect(findForbidden(output)).toEqual([]);
  });

  it('kafelek traci identyfikator i dostaje numer', () => {
    const tiles = [...parse(sanitize()).querySelectorAll('button[data-uia^="profile-selector+tile-"]')];

    expect(tiles.map((tile) => tile.getAttribute('data-uia'))).toEqual(Array(4).fill('profile-selector+tile-'));
    expect(tiles.map((tile) => tile.getAttribute('aria-label'))).toEqual(['Profil 1', 'Profil 2', 'Profil 3', 'Profil 4']);
  });

  it('karta dostaje kolejny numer zamiast id, a przycisk odtwarzania /watch/<n>', () => {
    const document = parse(sanitize());
    const cards = [...document.querySelectorAll('[data-uia^="carousel-row-section-"] a[data-uia$="-card"]')];

    expect(cards.slice(0, 3).map((card) => card.getAttribute('href'))).toEqual(['/browse?jbv=1', '/browse?jbv=2', '/browse?jbv=3']);
    expect(cards.slice(0, 3).map((card) => card.getAttribute('aria-label'))).toEqual(['Tytuł 1', 'Tytuł 2', 'Tytuł 3']);
    expect(document.querySelector('[data-uia="play-button"]')!.getAttribute('href')).toBe('/watch/1');
  });

  it('inne elementy nie mają href, a etykiety to Wiersz i Przycisk', () => {
    const document = parse(sanitize());

    expect(document.querySelector('[data-uia="nav-home"]')!.hasAttribute('href')).toBe(false);
    expect(document.querySelector('[data-uia="carousel-row-section-2"]')!.getAttribute('aria-label')).toBe('Wiersz 2');
    expect(document.querySelector('[data-uia="previewModal-closebtn"]')!.getAttribute('aria-label')).toMatch(/^Przycisk \d+$/);
    expect(document.querySelector('[data-uia="nav-home"]')!.getAttribute('aria-label')).toMatch(/^Przycisk \d+$/);
  });

  it('nieznany rodzaj karty traci nazwę, a karta zostaje', () => {
    const html = `<a data-uia="tajny-film-card" aria-label="${TITLE}"></a><a data-uia="ranked-card"></a>`;
    const cards = [...parse(sanitize(html)).querySelectorAll('a')];

    expect(cards.map((card) => card.getAttribute('data-uia'))).toEqual(['standard-card', 'ranked-card']);
  });

  it('przycisk odtwarzacza spoza zmierzonej listy wypada', () => {
    const fixture = sanitize('<button data-uia="control-tajny-film"></button><button data-uia="control-play-pause-play"></button>');
    const values = [...parse(fixture).querySelectorAll('[data-uia]')].map((element) => element.getAttribute('data-uia'));

    expect(values).toEqual(['control-play-pause-play']);
    expect(findForbidden(fixture)).toEqual([]);
  });

  describe('audio and subtitle panel (ticket 12.9)', () => {
    const LANGUAGE = 'Tajny Język [Oryginał]';
    const items = (column: string, count: number, selected: number) =>
      Array.from({ length: count }, (_, index) => `<li data-uia="${column}-item-${index === selected ? 'selected-' : ''}${LANGUAGE} ${index}" tabindex="0"><div><svg data-uia="audio-selected"></svg><div>${LANGUAGE}</div></div></li>`).join('<div></div>');
    const dump = (audio: number, subtitles: number, selected: number) =>
      `<div data-uia="watch-video"><ul><li>${LANGUAGE}</li></ul><div data-uia="selector-audio-subtitle" tabindex="0"><div><h3>${LANGUAGE}</h3><ul>${items('audio', audio, 0)}</ul></div><div><h3>${LANGUAGE}</h3><ul><li data-uia="subtitle-item-Off" tabindex="0"></li>${items('subtitle', subtitles, selected)}</ul></div></div></div>`;

    it('item names lose the language: a number per column, `Off` stays, and the guard passes it', () => {
      const output = sanitize(dump(3, 3, 1));
      const document = parse(output);

      expect(output).not.toContain('Tajny');
      expect(findForbidden(output)).toEqual([]);
      const names = [...document.querySelectorAll('[data-uia="selector-audio-subtitle"] li')].map((li) => li.getAttribute('data-uia'));
      expect(names).toEqual(['audio-item-selected-1', 'audio-item-2', 'audio-item-3', 'subtitle-item-Off', 'subtitle-item-1', 'subtitle-item-selected-2', 'subtitle-item-3']);
      expect(document.querySelector('[data-uia="selector-audio-subtitle"] li')!.getAttribute('tabindex')).toBe('0');
    });

    it('`ul` and `h3` stay only inside the panel, without their text', () => {
      const document = parse(sanitize(dump(1, 1, 0)));

      expect(document.querySelectorAll('ul')).toHaveLength(2);
      for (const list of document.querySelectorAll('ul')) expect(list.closest('[data-uia="selector-audio-subtitle"]')).not.toBeNull();
      expect(document.querySelectorAll('[data-uia="selector-audio-subtitle"] h3')).toHaveLength(2);
      expect(document.documentElement.textContent?.trim()).toBe('');
    });

    it(`at most ${MAX_PANEL_ITEMS} items per column besides the selected one, which is kept even past the limit`, () => {
      const document = parse(sanitize(dump(30, 30, 25)));
      const [audio, subtitles] = [...document.querySelectorAll('ul')];

      expect(audio!.querySelectorAll('li')).toHaveLength(MAX_PANEL_ITEMS + 1);
      expect(subtitles!.querySelectorAll('li')).toHaveLength(MAX_PANEL_ITEMS + 1);
      expect(subtitles!.querySelector('li:last-child')!.getAttribute('data-uia')).toBe(`subtitle-item-selected-${MAX_PANEL_ITEMS}`);
    });

    it('the checked-in fixture has both columns, both selection markers and at least 8 subtitle items', () => {
      const document = parse(panelFixture);
      const panel = document.querySelector('[data-uia="selector-audio-subtitle"]')!;

      expect(panel.querySelectorAll('ul')).toHaveLength(2);
      expect(panel.querySelectorAll('li[data-uia^="audio-item-selected-"]')).toHaveLength(1);
      expect(panel.querySelectorAll('li[data-uia^="subtitle-item-selected-"]')).toHaveLength(1);
      expect(panel.querySelectorAll('li[data-uia^="audio-item-"]').length).toBeGreaterThanOrEqual(2);
      expect(panel.querySelectorAll('li[data-uia^="subtitle-item-"]').length).toBeGreaterThanOrEqual(8);
      expect(document.querySelector('[data-uia="control-audio-subtitle"]')).not.toBeNull();
    });
  });

  describe('control bar and panels (ticket 13.1)', () => {
    const SEASON = 'Tajny Sezon';
    const season = (index: number) => `<div data-uia="season-pane-item-${81000000 + index}" aria-label="${SEASON}">${SEASON}</div>`;
    const episode = `<div data-uia="episode-pane-item" aria-label="${SEASON}"><div data-uia="episode-pane-item-number">${SEASON}</div></div>`;
    const dump = (seasons: number, episodes: number) =>
      `<div data-uia="watch-video"><div data-uia="selector-episode"><div data-uia="season-pane"><div data-uia="season-pane-title">${SEASON}</div>${Array.from({ length: seasons }, (_, i) => season(i)).join('')}</div><div data-uia="episode-pane">${episode.repeat(episodes)}</div></div><div data-uia="watch-video-volume-content"><div data-uia="scrubber" role="slider" aria-valuenow="0.5" class="${SEASON}"></div></div></div>`;

    it('season items lose the id of the season: a number per list, and the guard passes it', () => {
      const output = sanitize(dump(3, 2));
      const names = [...parse(output).querySelectorAll('[data-uia^="season-pane-item-"]')].map((element) => element.getAttribute('data-uia'));

      expect(output).not.toContain('Tajny');
      expect(output).not.toContain('81000000');
      expect(names).toEqual(['season-pane-item-1', 'season-pane-item-2', 'season-pane-item-3']);
      expect(findForbidden(output)).toEqual([]);
    });

    // Lists of DW-367 (ticket 13.15): the current item and the first four others, the current one at position 3.
    const selectedSeason = (index: number, selected: boolean) => `<div data-uia="season-pane-item-${81000000 + index}" role="option" aria-selected="${selected}" aria-label="${SEASON}">${SEASON}</div>`;
    const seasons = (count: number, current: number | null) => Array.from({ length: count }, (_, i) => selectedSeason(i, i + 1 === current)).join('');
    const episodeItem = (state: 'closed' | 'playing' | 'preview-open', marker: string) =>
      `<div data-uia="episode-pane-item" data-x="${marker}" aria-label="${SEASON}" role="option" aria-selected="${state !== 'closed'}"><div data-uia="episode-pane-item-number">${SEASON}</div>${state === 'closed' ? '' : `<div data-uia="episode-pane-item-${state === 'playing' ? 'now-playing' : 'preview-open'}"></div>`}</div>`;
    const episodes = (count: number, playingAt: number | null, state: 'playing' | 'preview-open' = 'playing') =>
      Array.from({ length: count }, (_, i) => episodeItem(i + 1 === playingAt ? state : 'closed', String(i + 1))).join('');
    const panel = (seasonItems: string, episodeItems: string) =>
      `<div data-uia="watch-video"><div data-uia="selector-episode"><div data-uia="season-pane">${seasonItems}</div><div data-uia="episode-pane">${episodeItems}</div></div></div>`;
    const buttons = (document: Document) => [...document.querySelectorAll('[aria-label^="Przycisk "]')].map((element) => element.getAttribute('aria-label'));

    it('the list constants are 5 items and position 3', () => {
      expect([PANEL_LIST_ITEMS, PANEL_LIST_CURRENT]).toEqual([5, 3]);
    });

    it('a list of 11 seasons with the 11th selected keeps 5 items, the selected one at position 3', () => {
      const output = sanitize(panel(seasons(11, 11), ''));
      const items = [...parse(output).querySelectorAll('[data-uia^="season-pane-item-"]')];

      expect(items.map((element) => element.getAttribute('data-uia'))).toEqual([1, 2, 3, 4, 5].map((n) => `season-pane-item-${n}`));
      expect(items.map((element) => element.getAttribute('aria-selected'))).toEqual(['false', 'false', 'true', 'false', 'false']);
      expect(output).not.toContain('Tajny');
      expect(output).not.toContain('81000000');
      expect(findForbidden(output)).toEqual([]);
    });

    it('a list of 12 episodes with the 8th playing keeps 5 items, the playing one at position 3', () => {
      const items = [...parse(sanitize(panel('', episodes(12, 8)))).querySelectorAll('[data-uia="episode-pane-item"]')];

      expect(items).toHaveLength(PANEL_LIST_ITEMS);
      expect(items.map((element) => element.querySelector('[data-uia="episode-pane-item-now-playing"]') !== null)).toEqual([false, false, true, false, false]);
    });

    it('an episode with its preview open counts as the playing one', () => {
      const items = [...parse(sanitize(panel('', episodes(12, 10, 'preview-open')))).querySelectorAll('[data-uia="episode-pane-item"]')];

      expect(items.map((element) => element.querySelector('[data-uia="episode-pane-item-preview-open"]') !== null)).toEqual([false, false, true, false, false]);
    });

    it('the kept items are the current one and the first four others, in DOM order around it', () => {
      const html = `<div data-uia="watch-video"><div data-uia="episode-pane">${Array.from({ length: 9 }, (_, i) => `<div data-uia="episode-pane-item"><div data-uia="episode-pane-item-number" role="${i === 6 ? 'slider' : 'button'}"></div>${i === 6 ? '<div data-uia="episode-pane-item-now-playing"></div>' : ''}</div>`).join('')}</div></div>`;
      const roles = [...parse(sanitize(html)).querySelectorAll('[data-uia="episode-pane-item-number"]')].map((element) => element.getAttribute('role'));

      // Slots 1-2 are the first two others, slot 3 the playing one (7th in DOM), slots 4-5 the third and fourth others.
      expect(roles).toEqual(['button', 'button', 'slider', 'button', 'button']);
    });

    it('a short list keeps all items, the current one at position min(3, count)', () => {
      const document = parse(sanitize(panel(seasons(2, 2), episodes(2, 2))));

      expect([...document.querySelectorAll('[data-uia^="season-pane-item-"]')].map((element) => element.getAttribute('aria-selected'))).toEqual(['false', 'true']);
      expect([...document.querySelectorAll('[data-uia="episode-pane-item"]')]).toHaveLength(2);
      expect(document.querySelector('[data-uia="episode-pane-item"]:nth-of-type(2) [data-uia="episode-pane-item-now-playing"]')).not.toBeNull();
    });

    it('a list without a current item keeps the first 5 items in DOM order', () => {
      const document = parse(sanitize(panel(seasons(11, null), episodes(12, null))));

      expect([...document.querySelectorAll('[data-uia^="season-pane-item-"]')].map((element) => element.getAttribute('aria-selected'))).toEqual(['false', 'false', 'false', 'false', 'false']);
      expect(document.querySelectorAll('[data-uia="episode-pane-item"]')).toHaveLength(5);
      expect(document.querySelectorAll('[data-uia="episode-pane-item-now-playing"]')).toHaveLength(0);
    });

    it('a current item inside the first four also ends at position 3, and the list has 5 items', () => {
      const names = [...parse(sanitize(panel(seasons(11, 2), ''))).querySelectorAll('[data-uia^="season-pane-item-"]')].map((element) => element.getAttribute('aria-selected'));

      expect(names).toEqual(['false', 'false', 'true', 'false', 'false']);
    });

    it('the button numbers have no gaps, in document order, after items leave the list', () => {
      const labels = buttons(parse(sanitize(panel(seasons(11, 11), episodes(12, 8)))));

      expect(labels).toEqual(Array.from({ length: labels.length }, (_, i) => `Przycisk ${i + 1}`));
      expect(labels).toHaveLength(10);
    });

    it('an episode that is only `aria-selected`, with no playing marker, is the current one', () => {
      const items = Array.from({ length: 12 }, (_, i) => `<div data-uia="episode-pane-item" role="option" aria-selected="${i === 7}" aria-label="${SEASON}"><div data-uia="episode-pane-item-number" role="${i === 7 ? 'slider' : 'button'}"></div></div>`).join('');
      const roles = [...parse(sanitize(panel('', items))).querySelectorAll('[data-uia="episode-pane-item-number"]')].map((element) => element.getAttribute('role'));

      expect(roles).toEqual(['button', 'button', 'slider', 'button', 'button']);
    });

    it('the episode that plays now is the current one, also when an earlier item has its preview open', () => {
      const item = (inner: string, role: string) => `<div data-uia="episode-pane-item"><div data-uia="episode-pane-item-number" role="${role}"></div>${inner}</div>`;
      const html = [item('<div data-uia="episode-pane-item-preview-open"></div>', 'link'), item('', 'button'), item('', 'button'), item('', 'button'), item('', 'button'), item('<div data-uia="episode-pane-item-now-playing"></div>', 'slider')].join('');
      const roles = [...parse(sanitize(panel('', html))).querySelectorAll('[data-uia="episode-pane-item-number"]')].map((element) => element.getAttribute('role'));

      expect(roles).toEqual(['link', 'button', 'slider', 'button', 'button']);
    });

    it('wrapped season items: the current one moves to position 3, and no wrapper is left in the output', () => {
      const wrapped = Array.from({ length: 11 }, (_, i) => `<div class="${SEASON}">${selectedSeason(i, i === 10)}</div>`).join('');
      const output = sanitize(`<div data-uia="watch-video"><div data-uia="season-pane">${wrapped}</div></div>`);
      const items = [...parse(output).querySelectorAll('[data-uia^="season-pane-item-"]')];

      expect(items.map((element) => element.getAttribute('data-uia'))).toEqual([1, 2, 3, 4, 5].map((n) => `season-pane-item-${n}`));
      expect(items.map((element) => element.getAttribute('aria-selected'))).toEqual(['false', 'false', 'true', 'false', 'false']);
      expect(output).not.toContain(SEASON);
    });

    it('season items are numbered per list also when each one has a wrapper of its own', () => {
      const wrapped = [0, 1, 2].map((i) => `<div>${season(i)}</div>`).join('');
      const names = [...parse(sanitize(`<div data-uia="watch-video"><div data-uia="season-pane">${wrapped}</div></div>`)).querySelectorAll('[data-uia^="season-pane-item-"]')].map((element) => element.getAttribute('data-uia'));

      expect(names).toEqual(['season-pane-item-1', 'season-pane-item-2', 'season-pane-item-3']);
    });

    it('the slider keeps its role and loses its value and class', () => {
      const slider = parse(sanitize(dump(1, 1))).querySelector('[data-uia="scrubber"]')!;

      expect(slider.getAttributeNames().sort()).toEqual(['data-uia', 'role']);
    });
  });

  it('atrybuty budowy tylko z zamkniętych zbiorów', () => {
    const document = parse(sanitize());
    const modal = document.querySelector('[data-uia="modal-motion-container-DETAIL_MODAL"]')!;

    expect(modal.getAttributeNames().sort()).toEqual(['aria-modal', 'data-uia', 'role', 'tabindex']);
    expect(document.querySelector('[data-uia="play-button"]')!.hasAttribute('role')).toBe(false);
    expect(document.querySelector('[data-uia="carousel-hawkins-left-button"]')!.hasAttribute('type')).toBe(false);
    expect(document.querySelector('[data-uia="field-userLoginId"]')!.getAttributeNames()).toEqual(['data-uia']);
    expect(document.querySelector('[data-uia="field-password"]')!.getAttribute('type')).toBe('password');
    expect(document.querySelector('[data-uia="field-password"]')!.hasAttribute('value')).toBe(false);
  });

  it('video zostaje bez atrybutów', () => {
    const video = parse(sanitize()).querySelector('video')!;

    expect(video.parentElement?.getAttribute('data-uia')).toBe('watch-video');
    expect(video.getAttributeNames()).toEqual([]);
  });

  // Fixture regenerowany po zmianie DOM (AD-13) ma dać ten sam ekran, więc tu idzie świeży wynik oczyszczania, a nie plik z dysku.
  it.each([
    ['profiles', '/browse', '<div data-uia="profile-gate-screen"><div data-uia="profile-selector"><button data-uia="profile-selector+tile-A"></button></div></div>', { name: 'profiles', root: true }],
    ['browse', '/browse', '<a data-uia="nav-home" href="/x"></a><div data-uia="browse-page-sections"></div>', { name: 'browse', root: true }],
    ['modal', '/browse', '<a data-uia="nav-home"></a><div data-uia="modal-motion-container-DETAIL_MODAL"></div>', { name: 'modal', root: false }],
    ['title', '/title/1', '<a data-uia="nav-home"></a><div data-uia="modal-motion-container-DETAIL_MODAL"></div>', { name: 'title', root: false }],
    ['search', '/search', '<a data-uia="nav-home"></a><div data-uia="search-page"></div>', { name: 'search', root: false }],
    ['watch', '/watch/1', '<div data-uia="watch-video"><video></video></div>', { name: 'watch', root: false }],
  ])('driver rozpoznaje %s po oczyszczeniu', (_screen, pathname, html, expected) => {
    expect(netflixDriver.recognizeScreen({ document: parse(sanitize(html)), location: { pathname } })).toEqual(expected);
  });

  it('logowanie po oczyszczeniu to nadal brak rozpoznania', () => {
    const html = '<input data-uia="field-userLoginId"><input data-uia="field-password"><button data-uia="continue-button"></button>';
    expect(netflixDriver.recognizeScreen({ document: parse(sanitize(html)), location: { pathname: '/login' } })).toBeNull();
  });

  // Listy są dwie, tu i w strażniku: wartość, którą zostawia oczyszczanie, a strażnik zna tylko ze świeżego zrzutu, też ma przejść.
  it.each([...KEPT_UIA, ...CONTROLS, ...CARD_KINDS, 'carousel-row-section-1', 'profile-selector+tile-A', 'season-pane-item-81234567'])('strażnik przyjmuje wartość, którą zostawia oczyszczanie: %s', (uia) => {
    const fixture = sanitize(`<div data-uia="${uia}"></div>`);

    expect(parse(fixture).querySelector('[data-uia]')).not.toBeNull();
    expect(findForbidden(fixture)).toEqual([]);
  });

  it.each([
    [{ screen: 'Tajny Film', date: '2026-10-31' }],
    [{ screen: 'browse', date: 'Tajny Film' }],
  ])('zły ekran albo data nie trafiają do komentarza: %j', (options) => {
    expect(() => sanitizeFixture(window, '<div></div>', options)).toThrow();
  });
});
