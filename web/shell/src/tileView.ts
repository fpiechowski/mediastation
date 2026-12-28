// Widok stanu kafelka bez DOM (DESIGN.md → Components → „Stany kafelka: chip + linia stanu”).
import type { AppSnapshot, ImageHost, ImageRef, UnavailableReason } from '../../contracts/generated/shell-snapshot';
import { text, type Language } from './text';

/** The origins of the images, as the host maps them (AD-11, AD-26): `config/icons/` and `data/images/`. The CSP allows `img-src` from them only. */
export const IMAGE_ORIGINS: Record<ImageHost, string> = {
  icons: 'https://icons.mediastation.example',
  images: 'https://images.mediastation.example',
};

export interface TileChip {
  /** Nazwa ligatury z Material Symbols Rounded. */
  icon: string;
  label: string;
}

export interface TileLine {
  text: string;
  /** Kropka `state-dot` przed tekstem (tylko Background). */
  dot: boolean;
  /** Części `text` przy tytule treści: ucina się tylko `title`, więc `lead` i `tail` są zawsze widoczne. */
  titled?: { lead: string; title: string; tail: string };
}

export interface TileStatus {
  chip: TileChip | null;
  line: TileLine | null;
}

const NONE: TileStatus = { chip: null, line: null };

/** Linia `web` w tle: z tytułem nazywa wstrzymaną treść (R14), a bez niego zostaje ogólna. */
function pausedLine(contentTitle: string | null): TileLine {
  if (contentTitle === null) return { text: 'W tle · wstrzymane', dot: true };
  const titled = { lead: 'W tle · ', title: contentTitle, tail: ', wstrzymane' };
  return { text: `${titled.lead}${titled.title}${titled.tail}`, dot: true, titled };
}

/** The line that says what a tile misses (AD-31). */
const UNAVAILABLE_LINES: Record<
  UnavailableReason,
  'tile.line.programMissing' | 'tile.line.edgeMissing' | 'tile.line.moonlightMissing' | 'tile.line.hostMissing'
> = {
  programMissing: 'tile.line.programMissing',
  edgeMissing: 'tile.line.edgeMissing',
  moonlightMissing: 'tile.line.moonlightMissing',
  hostMissing: 'tile.line.hostMissing',
};

/** A line with the name of a game: only the name is cut, the words around it stay visible. */
function gameLine(language: Language, key: 'tile.line.inBackground' | 'tile.line.running' | 'computer.bar.otherGame', title: string, dot: boolean): TileLine {
  const [lead = '', tail = ''] = text(language, key, { game: '\0' }).split('\0');
  return { text: `${lead}${title}${tail}`, dot, titled: { lead, title, tail } };
}

/**
 * The chip and the line of a computer of Moonlight (AD-29, DESIGN.md `host-tile`). A computer that is on has no chip, unless a game runs. A
 * session in the background says so before the state of the computer (AD-30).
 */
function computerStatus(computer: NonNullable<AppSnapshot['computer']>, language: Language): TileStatus {
  const line = (value: string): TileLine => ({ text: value, dot: false });
  if (computer.session) {
    const chip = { icon: 'volume_off', label: text(language, 'tile.chip.muted') };
    const { title, gameEnded } = computer.session;
    if (gameEnded || !title) return { chip, line: { text: text(language, 'tile.line.backgroundMuted'), dot: true } };
    return { chip, line: gameLine(language, 'tile.line.inBackground', title, true) };
  }
  switch (computer.state) {
    case 'checking':
      return { chip: null, line: line(text(language, 'tile.line.checking')) };
    case 'off':
      return {
        chip: { icon: 'power_settings_new', label: text(language, 'tile.chip.computerOff') },
        line: line(text(language, 'tile.line.computerOff')),
      };
    case 'unpaired':
      return {
        chip: { icon: 'link_off', label: text(language, 'tile.chip.unpaired') },
        line: line(text(language, 'tile.line.unpaired')),
      };
    case 'on': {
      const on = line(text(language, 'tile.line.computerOn'));
      if (computer.game === null) return { chip: null, line: on };
      const chip = { icon: 'play_arrow', label: text(language, 'tile.chip.gameRunning') };
      const title = computer.game.title;
      if (title === null) return { chip, line: on };
      return { chip, line: gameLine(language, 'tile.line.running', title, false) };
    }
  }
}

/**
 * The chip and the line of the tile of a pinned game: the states of a tile of an app in the language of the settings. A game that runs on its
 * computer has the chip "In game" and no line, and a computer that is off or unpaired says so as its own tile does.
 */
function pinnedStatus(app: TileStatusSource, game: NonNullable<AppSnapshot['pinnedGame']>, language: Language): TileStatus {
  const line = (value: string): TileLine => ({ text: value, dot: false });
  switch (app.state) {
    case 'starting':
      return { chip: { icon: 'progress_activity', label: text(language, 'computer.starting') }, line: line(text(language, 'tile.line.starting')) };
    case 'background':
      return {
        chip: { icon: 'volume_off', label: text(language, 'tile.chip.muted') },
        line: { text: text(language, 'tile.line.backgroundMuted'), dot: true },
      };
    case 'stopping':
      return { chip: { icon: 'close', label: text(language, 'computer.bar.ending') }, line: null };
    case 'failed':
      return {
        chip: { icon: 'error', label: text(language, 'tile.chip.notResponding') },
        line: app.otherGameTitle ? gameLine(language, 'computer.bar.otherGame', app.otherGameTitle, false) : line(text(language, 'tile.line.stuck')),
      };
    case 'notRunning': {
      if (game.computer === 'off' || game.computer === 'unpaired') {
        return computerStatus({ state: game.computer, game: null }, language);
      }
      const running = game.computer === 'on' && game.running;
      return running ? { chip: { icon: 'play_arrow', label: text(language, 'tile.chip.gameRunning') }, line: null } : NONE;
    }
    default:
      return NONE;
  }
}

type TileStatusSource = Pick<AppSnapshot, 'state' | 'type' | 'contentTitle' | 'unavailableReason' | 'computer'> &
  Partial<Pick<AppSnapshot, 'pinnedGame' | 'otherGameTitle'>>;

/** Chip i linia stanu ze `state` i `type`; `notRunning` i `foreground` nie mają żadnego z nich. Tytuł treści wchodzi tylko do linii `web` w tle. */
export function tileStatus(app: TileStatusSource, language: Language): TileStatus {
  // A computer says that Moonlight is missing before it says its own state (AD-29).
  if (app.computer !== null && app.state !== 'unavailable') return computerStatus(app.computer, language);
  if (app.pinnedGame && app.state !== 'unavailable') return pinnedStatus(app, app.pinnedGame, language);
  switch (app.state) {
    case 'starting':
      return {
        chip: { icon: 'progress_activity', label: 'Uruchamiam…' },
        line: { text: 'Chwilka…', dot: false },
      };
    case 'background':
      // AD-5 pauzuje przy wyjściu tylko aplikacje `web`; Moonlight i natywne grają dalej, wyciszone.
      return app.type === 'web'
        ? { chip: { icon: 'pause', label: 'Wstrzymane' }, line: pausedLine(app.contentTitle) }
        : { chip: { icon: 'volume_off', label: 'Wyciszony' }, line: { text: 'W tle · wyciszony', dot: true } };
    case 'stopping':
      return { chip: { icon: 'close', label: 'Zamykam…' }, line: null };
    case 'failed':
      return {
        chip: { icon: 'error', label: 'Nie odpowiada' },
        line: { text: 'Coś się zacięło. Wciśnij OK', dot: false },
      };
    case 'unavailable':
      // A plain statement, not a failure, and no hint to press OK: the program or the browser is missing (AD-31), or the app type has no host in this
      // version (AD-10, no reason).
      return {
        chip: { icon: 'block', label: text(language, 'tile.chip.unavailable') },
        line: {
          text: app.unavailableReason === null ? 'Jeszcze nie w tej wersji' : text(language, UNAVAILABLE_LINES[app.unavailableReason]),
          dot: false,
        },
      };
    default:
      return NONE;
  }
}

/** The address of an image; `file` is only the name of a file in the folder of its host. */
export function imageUrl(image: NonNullable<ImageRef>): string {
  return `${IMAGE_ORIGINS[image.host]}/${encodeURIComponent(image.file)}`;
}
