// The rows of the Moonlight section (AD-29) with no DOM and no React. It does not know the section list, so the wizard can use it too. The program,
// the computers and their states come only from the `moonlight` message.
import type { ShellMoonlight } from '../../contracts/generated/shell-moonlight';

/** A row of the section: `update` while the program is outdated, `website` and `locate` while it is missing. */
export type MoonlightRow = 'program' | 'update' | 'add' | 'refresh' | 'website' | 'locate' | `pc:${string}`;

export const computerRow = (hostId: string): MoonlightRow => `pc:${hostId}`;

/** The `hostId` of the row of a computer, or `null` for every other row. */
export const hostOfRow = (row: MoonlightRow): string | null => (row.startsWith('pc:') ? row.slice(3) : null);

export const isMissing = (moonlight: ShellMoonlight | null): boolean => moonlight?.program?.state === 'missing';

/** The rows from the top; without a message and while the program is unknown they are those of a found program. */
export function moonlightRows(moonlight: ShellMoonlight | null): readonly MoonlightRow[] {
  if (isMissing(moonlight)) return ['website', 'locate'];
  const update: MoonlightRow[] = moonlight?.program?.state === 'outdated' ? ['update'] : [];
  return ['program', ...update, ...(moonlight?.computers.map((computer) => computerRow(computer.hostId)) ?? []), 'add', 'refresh'];
}

/** The row with the focus: the remembered one, else the first. */
export function focusedRow(moonlight: ShellMoonlight | null, row: MoonlightRow | null): MoonlightRow {
  const rows = moonlightRows(moonlight);
  return row !== null && rows.includes(row) ? row : rows[0]!;
}

/**
 * The row that takes the focus when a new message has no `row` any more: the computer at the same place or the last one, "Add a computer" when no
 * computer is left, and else the first row.
 */
export function neighbourRow(previous: ShellMoonlight | null, next: ShellMoonlight, row: MoonlightRow): MoonlightRow {
  const rows = moonlightRows(next);
  if (rows.includes(row)) return row;
  if (hostOfRow(row) === null || isMissing(next)) return rows[0]!;
  const at = moonlightRows(previous)
    .filter((candidate) => hostOfRow(candidate) !== null)
    .indexOf(row);
  const computers = rows.filter((candidate) => hostOfRow(candidate) !== null);
  return computers[Math.min(Math.max(0, at), computers.length - 1)] ?? 'add';
}

/** The window of another application that this screen opened: the Home and the end of that window keep the screen (AD-26). */
export type OpenedWindow = 'moonlight' | 'link' | null;

/** Why the Moonlight window did not open after the OK on this screen, or `null`; `after` is the number of the failure that was there at that OK. */
export function openFailureOf(moonlight: ShellMoonlight | null, after: number | null): NonNullable<ShellMoonlight['openFailure']>['reason'] | null {
  const failure = moonlight?.openFailure;
  return after !== null && failure && failure.seq > after ? failure.reason : null;
}

/** The number of the last failure, to remember at an OK that opens the window. */
export const failureSeq = (moonlight: ShellMoonlight | null): number => moonlight?.openFailure?.seq ?? 0;
