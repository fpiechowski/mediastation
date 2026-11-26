// View of the update button (DESIGN.md → update-button, update-button-*, update-status; EXPERIENCE.md → Voice and Tone):
// all texts and icons in one place, a pure function of the snapshot with no DOM and no React.
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';

export type UpdateSnapshot = ShellSnapshot['update'];
export type UpdatePhase = UpdateSnapshot['phase'];

/** The "no offer" state: the default value of `applyAction` and the base snapshot of the tests. */
export const NO_UPDATE: UpdateSnapshot = { available: false, version: null, phase: 'idle' };

/** Icon (Material Symbols Rounded ligature) and label of the button in each phase; the `progress_activity` icons are static. */
export const UPDATE_BUTTON_FACES: Record<UpdatePhase, { icon: string; label: string }> = {
  idle: { icon: 'download', label: 'Zaktualizuj' },
  downloading: { icon: 'progress_activity', label: 'Pobieram aktualizację…' },
  applying: { icon: 'progress_activity', label: 'Uruchamiam nową wersję…' },
  failed: { icon: 'error', label: 'Zaktualizuj' },
};

/** The line under the button in the phase `failed`, with no error colour. */
export const UPDATE_FAILED_STATUS = 'Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.';

export interface UpdateButtonView {
  phase: UpdatePhase;
  icon: string;
  label: string;
  /** The `update-status` line. */
  status: string;
}

/** `null` without an offer (no button and no line); otherwise the icon, label and line of the phase. The version is semver without "v". */
export function updateButtonView(update: UpdateSnapshot): UpdateButtonView | null {
  if (!update.available) return null;
  const face = UPDATE_BUTTON_FACES[update.phase];
  const version = update.version === null ? '' : ` ${update.version.replace(/^v/i, '')}`;
  const status = update.phase === 'failed' ? UPDATE_FAILED_STATUS : `Nowa wersja${version}`;
  return { phase: update.phase, icon: face.icon, label: face.label, status };
}
