// Widok stanu kafelka bez DOM (DESIGN.md → Components → „Stany kafelka: chip + linia stanu”).
import type { AppSnapshot } from '../../contracts/generated/shell-snapshot';

/** Origin ikon kafelków: host mapuje `config/icons/` na ten adres (AD-11); CSP przepuszcza `img-src` tylko stąd. */
export const ICONS_ORIGIN = 'https://icons.mediastation.example';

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

/** Chip i linia stanu ze `state` i `type`; `notRunning` i `foreground` nie mają żadnego z nich. Tytuł treści wchodzi tylko do linii `web` w tle. */
export function tileStatus(app: Pick<AppSnapshot, 'state' | 'type' | 'contentTitle'>): TileStatus {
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
      // The app type has no host in this version (AD-10): a plain statement, not a failure, and no hint to press OK.
      return {
        chip: { icon: 'block', label: 'Niedostępne' },
        line: { text: 'Jeszcze nie w tej wersji', dot: false },
      };
    default:
      return NONE;
  }
}

/** Adres ikony kafelka; `icon` to sama nazwa pliku z `config/icons/`. */
export function iconUrl(icon: string): string {
  return `${ICONS_ORIGIN}/${encodeURIComponent(icon)}`;
}
