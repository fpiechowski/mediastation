import { useCallback, useEffect, useRef, useState } from 'react';
import type { ShellSettings } from '../../contracts/generated/shell-settings';
import type { ConfigRecoveryAction, ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { connectBridge, sendFocusIntent, sendIntent } from './bridge';
import type { ShellLearning } from '../../contracts/generated/shell-learning';
import { ComputerScreen } from './ComputerScreen';
import { applyConfigErrorAction, applyConfigErrorClick, type ConfigErrorStep } from './configErrorNav';
import { ConfigErrorScreen } from './ConfigErrorScreen';
import { applyAction, applyClick, applyGameResult, applyMoonlight, applySnapshot, initialFocusState, shownComputer, viewOf, type ActionResult, type ClickTarget, type FocusState } from './focus';
import { learningArrived } from './learningNav';
import { LearningScreen } from './LearningScreen';
import { Placeholder } from './Placeholder';
import {
  applySettingResult,
  applyTextInput,
  applyTextMessage,
  applyTextSelect,
  expireSaved,
  learningEnded,
  programsArrived,
  settingsArrived,
  type SettingsStep,
} from './settingsNav';
import { SettingsScreen } from './SettingsScreen';
import { DEFAULT_LANGUAGE } from './text';
import type { FieldText } from './textField';
import { NO_UPDATE } from './updateButton';
import { forgetFailedImages } from './useImage';

/** How long the line "saved" stays (AD-26). */
const SAVED_MS = 3000;

export function App() {
  const [snapshot, setSnapshot] = useState<ShellSnapshot | null>(null);
  const [settings, setSettings] = useState<ShellSettings | null>(null);
  const [focus, setFocus] = useState<FocusState>(initialFocusState);

  // Stan fokusu i lista kafelków w refach: Actions przychodzą spoza Reacta, a reduktor ma widzieć najnowszy stan.
  const focusRef = useRef<FocusState>(initialFocusState);
  const appsRef = useRef<ShellSnapshot['apps']>([]);
  const updateRef = useRef<ShellSnapshot['update']>(NO_UPDATE);
  const settingsRef = useRef<ShellSettings | null>(null);
  const shellOskRef = useRef(false);
  // The config error screen has its own two buttons; the home logic never sees its Actions and clicks.
  const snapshotRef = useRef<ShellSnapshot | null>(null);
  const [errorFocus, setErrorFocus] = useState(0);
  const errorFocusRef = useRef(0);

  const runConfigError = useCallback((step: ConfigErrorStep) => {
    errorFocusRef.current = step.focus;
    setErrorFocus(step.focus);
    if (step.intent) sendIntent('configRecovery', { action: step.intent });
  }, []);

  const show = useCallback((state: FocusState) => {
    focusRef.current = state;
    setFocus(state);
  }, []);

  const run = useCallback(
    (result: ActionResult) => {
      show(result.state);
      if (result.intent) sendFocusIntent(result.intent);
    },
    [show],
  );

  // A step of the settings navigation alone: a message of the text field, or a physical keyboard in it.
  const runSettings = useCallback(
    (step: SettingsStep) => run({ state: { ...focusRef.current, settings: step.nav }, intent: step.intent }),
    [run],
  );

  useEffect(
    () =>
      connectBridge(
        (next) => {
          snapshotRef.current = next;
          appsRef.current = next.apps;
          updateRef.current = next.update;
          shellOskRef.current = next.shellOsk;
          show(applySnapshot(focusRef.current, next, performance.now()));
          setSnapshot(next);
        },
        (action) => {
          const current = snapshotRef.current;
          if (current?.screen === 'configError') {
            runConfigError(applyConfigErrorAction(errorFocusRef.current, current.configRecovery, action));
          } else {
            run(applyAction(focusRef.current, appsRef.current, action, updateRef.current, settingsRef.current, performance.now()));
          }
        },
        (next) => {
          const previous = settingsRef.current;
          settingsRef.current = next;
          setSettings(next);
          show({ ...focusRef.current, settings: settingsArrived(focusRef.current.settings, previous, next) });
        },
        (result) => show({ ...focusRef.current, settings: applySettingResult(focusRef.current.settings, result, settingsRef.current) }),
        (message) => runSettings(applyTextMessage(focusRef.current.settings, message)),
        (programs) => {
          forgetFailedImages();
          show({ ...focusRef.current, settings: programsArrived(focusRef.current.settings, programs) });
        },
        // No `forgetFailedImages` here: a cover without a file is asked once (AD-29).
        (moonlight) => show(applyMoonlight(focusRef.current, moonlight, appsRef.current, performance.now())),
        (result) => show(applyGameResult(focusRef.current, result, performance.now())),
        (message: ShellLearning) => {
          const { nav, ended } = learningArrived(focusRef.current.learning, message);
          const settingsNav = focusRef.current.settings;
          show({ ...focusRef.current, learning: nav, settings: ended ? learningEnded(settingsNav, ended) : settingsNav });
        },
      ),
    [run, runConfigError, runSettings, show],
  );

  // The host asks the computers of Moonlight only while they are on the screen (AD-29): the view goes once after the first snapshot and then at each change.
  const shown = snapshot !== null;
  const { view, tab, hostId } = viewOf(focus);
  useEffect(() => {
    if (shown) sendIntent('viewChanged', { view, ...(tab != null && { tab }), ...(hostId != null && { hostId }) });
  }, [shown, view, tab, hostId]);

  // One timer for each line "saved": an older timer does not remove a newer line.
  const notice = focus.settings.notice;
  const savedId = notice?.kind === 'saved' ? notice.changeId : null;
  useEffect(() => {
    if (savedId === null) return;
    const timer = setTimeout(() => show({ ...focusRef.current, settings: expireSaved(focusRef.current.settings, savedId) }), SAVED_MS);
    return () => clearTimeout(timer);
  }, [savedId, show]);

  const click = useCallback(
    (target: ClickTarget) =>
      run(applyClick(focusRef.current, appsRef.current, target, updateRef.current, settingsRef.current, shellOskRef.current, performance.now())),
    [run],
  );

  const textInput = useCallback(
    (text: FieldText) => runSettings(applyTextInput(focusRef.current.settings, text)),
    [runSettings],
  );
  const textSelect = useCallback(
    (text: FieldText) => show({ ...focusRef.current, settings: applyTextSelect(focusRef.current.settings, text) }),
    [show],
  );

  const clickConfigError = useCallback(
    (action: ConfigRecoveryAction) => runConfigError(applyConfigErrorClick(errorFocusRef.current, snapshotRef.current, action)),
    [runConfigError],
  );

  if (snapshot === null) {
    // Przed pierwszym snapshotem: samo tło ground, bez migania treści.
    return <div className="screen" />;
  }

  const language = settings?.language ?? DEFAULT_LANGUAGE;
  // The learning screen covers every screen; the focus under it stays, so it comes back to the same row.
  if (focus.learning.screen !== null) {
    return (
      <LearningScreen
        language={language}
        learning={focus.learning.screen}
        focused={snapshot.shellOsk ? null : focus.learning.button}
        clock={settings?.clock}
        onClick={(button) => click({ kind: 'trialButton', button })}
      />
    );
  }
  const computer = shownComputer(focus);
  switch (snapshot.screen) {
    case 'placeholder':
      if (focus.computer !== null && computer !== undefined) {
        return (
          <ComputerScreen
            language={language}
            clock={settings?.clock}
            computer={computer}
            nav={focus.computer}
            moonlight={focus.moonlight}
            shellOsk={snapshot.shellOsk}
            onClick={click}
          />
        );
      }
      return focus.settings.open ? (
        <SettingsScreen
          language={language}
          values={settings}
          nav={focus.settings}
          moonlight={focus.moonlight}
          shellOsk={snapshot.shellOsk}
          onClick={click}
          onTextInput={textInput}
          onTextSelect={textSelect}
        />
      ) : (
        <Placeholder
          clock={settings?.clock}
          userName={snapshot.userName}
          apps={snapshot.apps}
          computersUnreadable={snapshot.computersUnreadable}
          focus={focus}
          shellOsk={snapshot.shellOsk}
          update={snapshot.update}
          language={language}
          onClick={click}
        />
      );
    case 'configError':
      return (
        <ConfigErrorScreen
          errors={snapshot.configErrors}
          recovery={snapshot.configRecovery}
          focus={errorFocus}
          shellOsk={snapshot.shellOsk}
          onClick={clickConfigError}
        />
      );
    default: {
      // Nowy ShellScreen bez przypadku tutaj nie skompiluje się (F16).
      const unreachable: never = snapshot.screen;
      return unreachable;
    }
  }
}
