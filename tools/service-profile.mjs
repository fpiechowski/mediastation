// The copy of the service profile for the Node tools (AD-19, ticket 12 of epic-kontrakt-strony-headless). Not product code.
// The live Netflix probes (`netflix-*`, `netflix-dump-screens.mjs`) and the helper `openServiceProfile` of `cdp.mjs` never touch
// `profiles\netflix`: they work on a copy without the caches, in a temp folder. This module is the one place of that copy; the values
// and the robocopy list moved here from `netflix-probe-common.mjs` without a change.
import { spawnSync } from 'node:child_process';
import { join } from 'node:path';

export const EDGE = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
export const dataRoot = join(process.env.LOCALAPPDATA ?? '.', 'MediaStation');
export const sourceProfile = join(dataRoot, 'profiles', 'netflix');
export const EXCLUDED_DIRS = ['Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache'];
export const EXCLUDED_FILES = ['lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket'];

// The arguments of `robocopy` for the copy: the whole tree, no junctions, no caches and no lock files of the running browser.
export function robocopyArguments(source, destination) {
  return [source, destination, '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD', ...EXCLUDED_DIRS, '/XF', ...EXCLUDED_FILES];
}

// Copies `source` to `destination`. The codes of robocopy below 8 mean success; `null` (the process did not run) and 8 or more throw.
export function copyServiceProfile(source, destination) {
  const robocopy = spawnSync('robocopy', robocopyArguments(source, destination), { stdio: 'ignore', windowsHide: true });
  if (robocopy.status === null || robocopy.status >= 8) throw new Error(`robocopy exit code ${robocopy.status}`);
}
