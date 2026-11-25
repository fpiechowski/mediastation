// Probe (ticket 11.5, Winston): can a check's own CDP client hold the host's start navigation with Fetch,
// so a check gets a slow https start page without a certificate, a local server or a product change?
// Two clients on one page target of a throw-away headless Edge: A plays BrowserHost (binding, init script,
// Page.navigate), B plays the check (Fetch.enable on the start URL, fulfil after a delay).
// Usage: node fetch-interceptor-probe.mjs <edgeExe> <port> <profileDir> <outJson>
// Ran on UM760 (MEDIASTATION, F7BSI, EliteMini Series), 2026-11-25, Edge 158.0.4370.33 headless, port 9227,
// throw-away profile in %TEMP%: fetch-interceptor-results.json. Headless, not --kiosk; no MediaStation, no Netflix.
import { spawn } from 'node:child_process';
import { writeFileSync, rmSync } from 'node:fs';

const [edgeExe, portArg, profileDir, outJson] = process.argv.slice(2);
const port = Number(portArg);
const DELAY_MS = 8000;
const results = { edge: null, cases: [] };
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

class Cdp {
  constructor(url, name) { this.url = url; this.name = name; this.id = 0; this.pending = new Map(); this.handlers = []; }
  open() {
    return new Promise((resolve, reject) => {
      this.ws = new WebSocket(this.url);
      this.ws.onopen = () => resolve();
      this.ws.onerror = (e) => reject(new Error(`${this.name} ws error`));
      this.ws.onmessage = (m) => {
        const msg = JSON.parse(m.data);
        if (msg.id && this.pending.has(msg.id)) { const p = this.pending.get(msg.id); this.pending.delete(msg.id); msg.error ? p.reject(new Error(JSON.stringify(msg.error))) : p.resolve(msg.result); }
        else if (msg.method) { for (const h of this.handlers) h(msg); }
      };
    });
  }
  send(method, params = {}) { const id = ++this.id; this.ws.send(JSON.stringify({ id, method, params })); return new Promise((resolve, reject) => this.pending.set(id, { resolve, reject })); }
  on(h) { this.handlers.push(h); }
  close() { try { this.ws.close(); } catch {} }
}

async function json(path) { const r = await fetch(`http://127.0.0.1:${port}${path}`); return r.json(); }
async function waitForPort() { for (let i = 0; i < 100; i++) { try { return await json('/json/version'); } catch { await sleep(100); } } throw new Error('no CDP port'); }
async function newPage() { const r = await fetch(`http://127.0.0.1:${port}/json/new?about:blank`, { method: 'PUT' }); return r.json(); }

const html = Buffer.from('<!doctype html><meta charset="utf-8"><title>slow check page</title><p>slow check page</p>').toString('base64');

async function runCase(name, startUrl, { intercept = true, closeInterceptorWhilePaused = false, evaluateWhilePaused = false } = {}) {
  const target = await newPage();
  const host = new Cdp(target.webSocketDebuggerUrl, 'host');
  const check = new Cdp(target.webSocketDebuggerUrl, 'check');
  await host.open(); await check.open();
  const t = { case: name, startUrl, intercept };
  const t0 = Date.now();
  const hellos = [];
  host.on((m) => { if (m.method === 'Runtime.bindingCalled' && m.params.name === 'msProbeBridge') hellos.push({ at: Date.now() - t0, payload: JSON.parse(m.params.payload) }); });
  // As BrowserHost: the binding is added again after every main-frame navigation (AD-1).
  host.on((m) => { if (m.method === 'Page.frameNavigated' && !m.params.frame.parentId) { host.send('Runtime.addBinding', { name: 'msProbeBridge' }).catch(() => {}); } });
  const paused = [];
  if (intercept) {
    check.on(async (m) => {
      if (m.method !== 'Fetch.requestPaused') return;
      paused.push({ at: Date.now() - t0, url: m.params.request.url, resourceType: m.params.resourceType });
      if (closeInterceptorWhilePaused) { await sleep(1500); check.close(); t.interceptorClosedAt = Date.now() - t0; return; }
      await sleep(DELAY_MS);
      try { await check.send('Fetch.fulfillRequest', { requestId: m.params.requestId, responseCode: 200, responseHeaders: [{ name: 'Content-Type', value: 'text/html; charset=utf-8' }], body: html }); t.fulfilledAt = Date.now() - t0; }
      catch (e) { t.fulfilError = String(e.message); }
    });
    const pattern = new URL(startUrl);
    await check.send('Fetch.enable', { patterns: [{ urlPattern: `${pattern.protocol}//${pattern.host}/*`, resourceType: 'Document', requestStage: 'Request' }] });
  }
  // The host's side, as BrowserHost does it before Page.navigate (AD-1 list): Page.enable, binding, init script.
  await host.send('Page.enable');
  await host.send('Runtime.addBinding', { name: 'msProbeBridge' });
  // PageRuntime buffers until the binding shows up (AD-6), so the probe waits for it the same way.
  await host.send('Page.addScriptToEvaluateOnNewDocument', { source: "(function(){var n=0;var t=setInterval(function(){n++;if(typeof window.msProbeBridge==='function'){clearInterval(t);window.msProbeBridge(JSON.stringify({type:'hello', origin: location.origin, href: location.href, secure: window.isSecureContext, waitedTicks: n}));}else if(n>500){clearInterval(t);}},10);})();" });
  const navStart = Date.now() - t0;
  const navPromise = host.send('Page.navigate', { url: startUrl }).then((r) => { t.navigateAnsweredAt = Date.now() - t0; t.navigateResult = r; }, (e) => { t.navigateAnsweredAt = Date.now() - t0; t.navigateError = String(e.message); });
  if (evaluateWhilePaused) {
    await sleep(2000);
    const evStart = Date.now() - t0;
    const ev = await host.send('Runtime.evaluate', { expression: 'location.href', returnByValue: true, silent: true });
    t.evaluateWhilePaused = { sentAt: evStart, answeredAt: Date.now() - t0, value: ev?.result?.value };
  }
  await navPromise;
  await sleep(1500);
  const tree = await host.send('Page.getFrameTree');
  t.navigateSentAt = navStart;
  t.paused = paused;
  t.hellos = hellos;
  t.frameUrl = tree.frameTree.frame.url;
  t.unreachableUrl = tree.frameTree.frame.unreachableUrl ?? null;
  host.close(); check.close();
  await fetch(`http://127.0.0.1:${port}/json/close/${target.id}`).catch(() => {});
  results.cases.push(t);
  console.log(JSON.stringify(t));
}

const edge = spawn(edgeExe, ['--headless=new', `--user-data-dir=${profileDir}`, `--remote-debugging-port=${port}`, '--no-first-run', '--no-default-browser-check', 'about:blank'], { stdio: 'ignore' });
try {
  results.edge = (await waitForPort()).Browser;
  await runCase('A: intercepted unresolvable https name, fulfil after 8 s', 'https://slow-check.mediastation.invalid/');
  await runCase('B: intercepted https loopback on a closed safe port, fulfil after 8 s', 'https://127.0.0.1:2/');
  await runCase('C: intercepted https loopback on unsafe port 1', 'https://127.0.0.1:1/');
  await runCase('D: not intercepted unresolvable name (first start without the check)', 'https://slow-check.mediastation.invalid/', { intercept: false });
  await runCase('E: evaluate on the host channel while the navigation is held', 'https://slow-check.mediastation.invalid/', { evaluateWhilePaused: true });
  await runCase('F: interceptor closes while the request is held', 'https://slow-check.mediastation.invalid/', { closeInterceptorWhilePaused: true });
} catch (e) {
  results.error = String(e.stack ?? e);
  console.error(results.error);
} finally {
  writeFileSync(outJson, JSON.stringify(results, null, 2));
  edge.kill();
  await sleep(1500);
  try { rmSync(profileDir, { recursive: true, force: true }); } catch {}
}
