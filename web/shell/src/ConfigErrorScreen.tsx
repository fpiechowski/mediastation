import type { ConfigError, ConfigRecoveryAction, ConfigRecoverySnapshot } from '../../contracts/generated/shell-snapshot';
import { configErrorButtons } from './configErrorNav';
import { hiddenLabel, visibleErrors } from './configErrors';
import { Brand } from './Header';
import { DEFAULT_LANGUAGE, text, type Language } from './text';

const LABELS: Record<ConfigRecoveryAction, 'configError.restore' | 'configError.startOver' | 'configError.retry'> = {
  restore: 'configError.restore',
  startOver: 'configError.startOver',
  retry: 'configError.retry',
};

function Actions({
  recovery,
  language,
  focus,
  shellOsk,
  onClick,
}: {
  recovery: NonNullable<ConfigRecoverySnapshot>;
  language: Language;
  focus: number;
  shellOsk: boolean;
  onClick?: ((action: ConfigRecoveryAction) => void) | undefined;
}) {
  if (recovery.restarting) {
    return <p className="config-error__restarting">{text(language, 'configError.restarting')}</p>;
  }

  return (
    <div className="config-error__actions">
      {configErrorButtons(recovery).map((action, index) => (
        // A `<div>`, not a `<button>`: the focus is a state of the Shell, not of the DOM.
        <div
          key={action}
          className={!shellOsk && focus === index ? 'form-button form-button--focused' : 'form-button'}
          data-action={action}
          onClick={() => onClick?.(action)}
        >
          {text(language, LABELS[action])}
        </div>
      ))}
    </div>
  );
}

/** The config error screen (DESIGN.md → components.config-error and config-error-actions; EXPERIENCE.md → „Ekran błędu konfiguracji”). */
export function ConfigErrorScreen({
  errors,
  recovery,
  focus = 0,
  shellOsk = false,
  onClick,
}: {
  errors: ConfigError[];
  recovery: ConfigRecoverySnapshot;
  focus?: number;
  shellOsk?: boolean;
  onClick?: (action: ConfigRecoveryAction) => void;
}) {
  const { shown, hidden } = visibleErrors(errors);
  const language = recovery?.language ?? DEFAULT_LANGUAGE;
  return (
    <main className="screen config-error">
      <Brand />
      <div className="config-error__content">
        <h1>{text(language, 'configError.title')}</h1>
        {recovery !== null && <p className="config-error__hint">{text(language, 'configError.hint', { folder: recovery.folder })}</p>}
        <ul>
          {shown.map((error, i) => (
            <li key={`${error.file}:${error.path ?? ''}:${i}`}>
              <span className="config-error__where">
                <span className="config-error__file">{error.file}</span>
                {error.path !== null && <span className="config-error__path">{error.path}</span>}
              </span>
              <span className="config-error__reason">{error.reason}</span>
            </li>
          ))}
        </ul>
        {hidden > 0 && <p className="config-error__more">{hiddenLabel(hidden)}</p>}
        {recovery !== null && <Actions recovery={recovery} language={language} focus={focus} shellOsk={shellOsk} onClick={onClick} />}
      </div>
    </main>
  );
}
