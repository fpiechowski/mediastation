import { describe, expect, it } from 'vitest';
import { NO_UPDATE, updateButtonView, type UpdateSnapshot } from './updateButton';

const offer = (phase: UpdateSnapshot['phase'], version: string | null = '1.4.0'): UpdateSnapshot => ({ available: true, version, phase });

describe('updateButtonView', () => {
  it('has no button and no status line without an offer', () => {
    expect(updateButtonView(NO_UPDATE)).toBeNull();
    expect(updateButtonView({ available: false, version: null, phase: 'failed' })).toBeNull();
  });

  it('idle: the download icon, the label and the version line', () => {
    expect(updateButtonView(offer('idle'))).toEqual({ phase: 'idle', icon: 'download', label: 'Zaktualizuj', status: 'Nowa wersja 1.4.0' });
  });

  it('downloading: the progress_activity icon, the downloading label and the version line', () => {
    expect(updateButtonView(offer('downloading'))).toEqual({
      phase: 'downloading',
      icon: 'progress_activity',
      label: 'Pobieram aktualizację…',
      status: 'Nowa wersja 1.4.0',
    });
  });

  it('applying: the progress_activity icon, the applying label and the version line', () => {
    expect(updateButtonView(offer('applying'))).toEqual({
      phase: 'applying',
      icon: 'progress_activity',
      label: 'Uruchamiam nową wersję…',
      status: 'Nowa wersja 1.4.0',
    });
  });

  it('failed: the error icon, the retry label and the error line of EXPERIENCE.md', () => {
    expect(updateButtonView(offer('failed'))).toEqual({
      phase: 'failed',
      icon: 'error',
      label: 'Zaktualizuj',
      status: 'Nie udało się pobrać aktualizacji. Wciśnij OK, żeby spróbować jeszcze raz.',
    });
  });

  it('the version has no "v" prefix', () => {
    expect(updateButtonView(offer('idle', 'v2.0.1'))?.status).toBe('Nowa wersja 2.0.1');
  });
});
