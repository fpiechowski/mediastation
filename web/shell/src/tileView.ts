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
const UNAVAILABLE_LINES: Record<UnavailableReason, 'tile.line.programMissing' | 'tile.line.edgeMissing'> = {
  programMissing: 'tile.line.programMissing',
  edgeMissing: 'tile.line.edgeMissing',
};

/** Chip i linia stanu ze `state` i `type`; `notRunning` i `foreground` nie mają żadnego z nich. Tytuł treści wchodzi tylko do linii `web` w tle. */
export function tileStatus(
  app: Pick<AppSnapshot, 'state' | 'type' | 'contentTitle' | 'unavailableReason'>,
  language: Language,
): TileStatus {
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
