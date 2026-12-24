import type { DialogButton } from './settingsNav';
import { text, type Language } from './text';

export interface DialogProps {
  language: Language;
  /** The name of the tile that the dialog closes. */
  name: string;
  /** `null` while the on-screen keyboard has the focus. */
  button: DialogButton | null;
  onClick: (button: DialogButton) => void;
}

/** components.dialog of DESIGN.md: the question, one sentence of the effect and the buttons one under the other; the safe one is first. */
export function Dialog({ language, name, button, onClick }: DialogProps) {
  const buttons: readonly [DialogButton, string][] = [
    ['cancel', text(language, 'dialog.hide.cancel')],
    ['confirm', text(language, 'dialog.hide.confirm')],
  ];
  return (
    <>
      <div className="scrim" />
      <div className="dialog" role="dialog">
        <h2 className="dialog__title">{text(language, 'dialog.hide.title')}</h2>
        <p className="dialog__body">{text(language, 'dialog.hide.body', { name })}</p>
        <ul className="dialog__buttons">
          {buttons.map(([id, label]) => (
            <li key={id} className={id === button ? 'dialog__button dialog__button--focused' : 'dialog__button'} onClick={() => onClick(id)}>
              {label}
            </li>
          ))}
        </ul>
      </div>
    </>
  );
}
