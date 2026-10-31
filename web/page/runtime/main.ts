// Wejście bundla IIFE (esbuild, AD-6): bez eksportów i bez globalnej nazwy. Host owija plik w funkcję
// z parametrem `__msPageConfig` (BrowserLaunch.BuildInitScript), więc jedyną globalną stroną zostaje binding hosta.
// Tu jest rejestr ServiceDriverów: runtime wybiera driver po `config.service`, a esbuild dołącza go do pliku.
import { netflixDriver } from '../drivers/netflix/driver';
import { start as startRuntime, type PageConfig, type PageWindow } from './runtime';

declare const __msPageConfig: PageConfig;

// Nie usuwać: `Page_config_parameter_matches_the_bundle_entry` w BrowserHostTests.Launch.cs wymaga dosłownie wiersza `start(__msPageConfig, window);`.
const start = (config: PageConfig, win: PageWindow) => startRuntime(config, win, { netflix: netflixDriver });

start(__msPageConfig, window);
