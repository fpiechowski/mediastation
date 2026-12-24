import { useCallback, useEffect, useRef, useState } from 'react';
import type { ShellSettings } from '../../contracts/generated/shell-settings';
import type { ShellSnapshot } from '../../contracts/generated/shell-snapshot';
import { connectBridge, sendFocusIntent } from './bridge';
import { ConfigErrorScreen } from './ConfigErrorScreen';
import { applyAction, applyClick, applySnapshot, initialFocusState, type ActionResult, type ClickTarget, type FocusState } from './focus';
import { Placeholder } from './Placeholder';
import { applySettingResult, expireSaved } from './settingsNav';
import { SettingsScreen } from './SettingsScreen';
import { DEFAULT_LANGUAGE } from './text';
import { NO_UPDATE } from './updateButton';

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

  useEffect(
    () =>
      connectBridge(
        (next) => {
          appsRef.current = next.apps;
          updateRef.current = next.update;
          shellOskRef.current = next.shellOsk;
          show(applySnapshot(focusRef.current, next));
          setSnapshot(next);
        },
        (action) => run(applyAction(focusRef.current, appsRef.current, action, updateRef.current, settingsRef.current)),
        (next) => {
          settingsRef.current = next;
          setSettings(next);
        },
        (result) => show({ ...focusRef.current, settings: applySettingResult(focusRef.current.settings, result) }),
      ),
    [run, show],
  );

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
      run(applyClick(focusRef.current, appsRef.current, target, updateRef.current, settingsRef.current, shellOskRef.current)),
    [run],
  );

  if (snapshot === null) {
    // Przed pierwszym snapshotem: samo tło ground, bez migania treści.
    return <div className="screen" />;
  }

  const language = settings?.language ?? DEFAULT_LANGUAGE;
  switch (snapshot.screen) {
    case 'placeholder':
      return focus.settings.open ? (
        <SettingsScreen language={language} values={settings} nav={focus.settings} shellOsk={snapshot.shellOsk} onClick={click} />
      ) : (
        <Placeholder
          userName={snapshot.userName}
          apps={snapshot.apps}
          focus={focus}
          shellOsk={snapshot.shellOsk}
          update={snapshot.update}
          language={language}
          onClick={click}
        />
      );
    case 'configError':
      return <ConfigErrorScreen errors={snapshot.configErrors} />;
    default: {
      // Nowy ShellScreen bez przypadku tutaj nie skompiluje się (F16).
      const unreachable: never = snapshot.screen;
      return unreachable;
    }
  }
}
