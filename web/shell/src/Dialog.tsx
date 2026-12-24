export interface DialogOption<Id extends string> {
  id: Id;
  label: string;
  /** The current value of a list of choices: the mark `check` at the end. */
  checked?: boolean;
}

export interface DialogProps<Id extends string> {
  title: string;
  /** One sentence under the title. */
  body?: string;
  options: readonly DialogOption<Id>[];
  /** `null` while the on-screen keyboard has the focus. */
  focused: Id | null;
  onClick: (id: Id) => void;
}

/** components.dialog of DESIGN.md: the title, maybe one sentence, and the options one under the other. It knows no screen. */
export function Dialog<Id extends string>({ title, body, options, focused, onClick }: DialogProps<Id>) {
  return (
    <>
      <div className="scrim" />
      <div className="dialog" role="dialog">
        <h2 className="dialog__title">{title}</h2>
        {body && <p className="dialog__body">{body}</p>}
        <ul className="dialog__buttons">
          {options.map(({ id, label, checked }) => (
            <li key={id} className={id === focused ? 'dialog__button dialog__button--focused' : 'dialog__button'} aria-current={checked || undefined} onClick={() => onClick(id)}>
              {label}
              {checked && (
                <span className="material-symbols dialog__check" aria-hidden="true">
                  check
                </span>
              )}
            </li>
          ))}
        </ul>
      </div>
    </>
  );
}
