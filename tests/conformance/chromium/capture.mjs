// Chromium reference capture for the kweb conformance harness. Runs in GitHub Actions (see .github/workflows/conformance.yml).
// Usage: node capture.mjs [--cases <dir>] [--out <dir>] [--only <id>[,<id>...]]
import { createServer } from 'node:http';
import { mkdirSync, readFileSync, writeFileSync, existsSync, statSync, readdirSync } from 'node:fs';
import { extname, join, normalize, relative, resolve, sep } from 'node:path';
import { chromium } from '@playwright/test';
import { conformanceRoot, formatErrors, here, loadCases, loadSchemas, parseArgs } from './lib.mjs';
import { extractInPage } from './extract.mjs';

// Deterministic rendering flags. Sources: Chromium switches as documented by Chromium's own
// (headless) code base and the Playwright launch-args mechanism; the reasoning is in docs/decisions/0019-conformance-harness.md.
// --hide-scrollbars is deliberately NOT used: scrollbar geometry is part of the box model that kweb must match.
export const LAUNCH_ARGS = [
  '--font-render-hinting=none',
  '--disable-lcd-text',
  '--force-color-profile=srgb',
  '--disable-gpu',
  '--disable-skia-runtime-opts',
  '--disable-field-trial-config',
  '--disable-background-networking',
];

const mime = { '.html': 'text/html; charset=utf-8', '.css': 'text/css; charset=utf-8', '.ttf': 'font/ttf', '.woff2': 'font/woff2', '.png': 'image/png', '.svg': 'image/svg+xml', '.js': 'text/javascript; charset=utf-8', '.json': 'application/json' };

function startServer(root) {
  const server = createServer((req, res) => {
    const url = new URL(req.url ?? '/', 'http://127.0.0.1');
    const file = normalize(join(root, decodeURIComponent(url.pathname)));
    if (file !== root && !file.startsWith(root + sep)) { res.writeHead(403).end(); return; }
    if (!existsSync(file) || !statSync(file).isFile()) { res.writeHead(404).end(); return; }
    res.writeHead(200, { 'Content-Type': mime[extname(file)] ?? 'application/octet-stream', 'Cache-Control': 'no-store' });
    res.end(readFileSync(file));
  });
  return new Promise((ok) => server.listen(0, '127.0.0.1', () => ok(server)));
}

const freezeCss = '*,*::before,*::after{animation:none!important;transition:none!important;caret-color:transparent!important;scroll-behavior:auto!important}';
const twoFrames = () => new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(() => r())));

// Blink keeps some layout decisions (an inline's own box fragment) made while a web font was still loading, which made
// getClientRects() differ between runs. Rebuilding the layout tree once the fonts are loaded removes that dependency.
function relayout() {
  const root = document.documentElement;
  const style = root.getAttribute('style');
  root.style.display = 'none';
  void root.offsetHeight;
  if (style === null) root.removeAttribute('style');
  else root.setAttribute('style', style);
}

async function settle(page) {
  await page.evaluate(async () => { await document.fonts.ready; });
  await page.evaluate(twoFrames);
}

// Generated content has no DOM or CSSOM representation; the rendered text of ::before, ::after and ::marker is read from
// the layout tree with the DevTools protocol method DOMSnapshot.captureSnapshot
// (https://chromedevtools.github.io/devtools-protocol/tot/DOMSnapshot/#method-captureSnapshot).
async function captureGenerated(context, page, meta) {
  const styles = await page.evaluate(({ probes, styles: names, pseudo }) => {
    const elements = probes.flatMap((p) => [...document.querySelectorAll(p)]);
    return elements.map((e, i) => {
      e.setAttribute('data-kweb-probe', String(i));
      return Object.fromEntries((pseudo ?? []).map((p) => {
        const computed = getComputedStyle(e, p);
        return [p, Object.fromEntries(names.map((n) => [n, computed.getPropertyValue(n)]))];
      }));
    });
  }, meta);
  const session = await context.newCDPSession(page);
  const { documents, strings } = await session.send('DOMSnapshot.captureSnapshot', { computedStyles: [] });
  const { nodes, layout } = documents[0];
  const result = styles.map((s) => ({ text: {}, styles: s }));
  const probeOf = new Map();
  nodes.attributes.forEach((attributes, node) => {
    for (let i = 0; i + 1 < attributes.length; i += 2) {
      if (strings[attributes[i]] === 'data-kweb-probe') probeOf.set(node, Number(strings[attributes[i + 1]]));
    }
  });
  const pseudoNodes = new Map();
  nodes.pseudoType.index.forEach((node, i) => {
    const probe = probeOf.get(nodes.parentIndex[node]);
    if (probe !== undefined) pseudoNodes.set(node, { probe, name: strings[nodes.pseudoType.value[i]] });
  });
  layout.nodeIndex.forEach((node, i) => {
    if (layout.text[i] < 0) return;
    for (let n = node; n >= 0; n = nodes.parentIndex[n]) {
      const owner = pseudoNodes.get(n);
      if (!owner) continue;
      if (['before', 'after', 'marker'].includes(owner.name)) {
        result[owner.probe].text[owner.name] = (result[owner.probe].text[owner.name] ?? '') + strings[layout.text[i]];
      }
      break;
    }
  });
  return result;
}

// Diagnostic only (never compared): Chromium's view of the bundled fonts, next to kweb's font-metrics.txt. Canvas
// TextMetrics gives ascent and descent; lineGap is what `line-height: normal` adds to their rounded sum.
async function writeFontMetrics(browser, base, firstCase, outDir) {
  const fonts = readdirSync(join(conformanceRoot, 'fonts')).filter((f) => f.endsWith('.ttf')).sort();
  const context = await browser.newContext({ deviceScaleFactor: 1 });
  try {
    const page = await context.newPage();
    await page.goto(`${base}/${relative(conformanceRoot, firstCase).split(sep).join('/')}`);
    const rows = await page.evaluate(async ({ files, root }) => {
      const out = [];
      for (const file of files) {
        const name = file.slice(0, -4);
        const face = new FontFace(`diag ${name}`, `url("${root}/fonts/${file}")`);
        await face.load();
        document.fonts.add(face);
        const canvas = document.createElement('canvas').getContext('2d');
        canvas.font = `16px "diag ${name}"`;
        const text = canvas.measureText('x');
        const box = document.createElement('div');
        box.style.cssText = `font: 16px/normal "diag ${name}"; position: absolute`;
        box.textContent = 'x';
        document.body.append(box);
        const height = box.getBoundingClientRect().height;
        box.remove();
        const gap = height - Math.round(text.fontBoundingBoxAscent) - Math.round(text.fontBoundingBoxDescent);
        out.push(`${name} 16 ${text.fontBoundingBoxAscent.toFixed(3)} ${text.fontBoundingBoxDescent.toFixed(3)} ${gap.toFixed(3)} ${text.actualBoundingBoxAscent.toFixed(3)}`);
      }
      return out;
    }, { files: fonts, root: base });
    writeFileSync(join(outDir, 'font-metrics-chromium.txt'), ['font size ascent descent lineGap xGlyphAscent', ...rows, ''].join('\n'));
  } finally {
    await context.close();
  }
}

async function main() {
  const args = parseArgs(process.argv.slice(2));
  const casesDir = resolve(String(args.cases ?? join(conformanceRoot, 'cases')));
  const outDir = resolve(String(args.out ?? join(conformanceRoot, '..', '..', 'artifacts', 'chromium')));
  const only = typeof args.only === 'string' ? new Set(args.only.split(',')) : null;
  const pkg = JSON.parse(readFileSync(join(here, 'package.json'), 'utf8'));
  const { validateResult } = loadSchemas();

  let cases = loadCases(casesDir);
  if (only) cases = cases.filter((c) => only.has(c.meta.id));
  if (cases.length === 0) throw new Error('no cases selected');
  mkdirSync(outDir, { recursive: true });

  const server = await startServer(conformanceRoot);
  const base = `http://127.0.0.1:${server.address().port}`;
  const browser = await chromium.launch({ args: LAUNCH_ARGS });
  const engine = { name: 'chromium', version: browser.version(), driver: `playwright ${pkg.dependencies['@playwright/test']}` };
  console.log(`chromium ${engine.version} via ${engine.driver}; ${cases.length} case(s) -> ${outDir}`);

  let failures = 0;
  try {
    await writeFontMetrics(browser, base, cases[0].file, outDir);
    for (const { file, meta } of cases) {
      const { w, h, dpr } = meta.viewport;
      const context = await browser.newContext({
        viewport: { width: w, height: h },
        deviceScaleFactor: dpr,
        colorScheme: 'light',
        reducedMotion: 'no-preference',
        locale: 'en-US',
        timezoneId: 'UTC',
        serviceWorkers: 'block',
      });
      try {
        const page = await context.newPage();
        const pageErrors = [];
        page.on('pageerror', (e) => pageErrors.push(e.message));
        const rel = relative(conformanceRoot, file).split(sep).join('/');
        await page.goto(`${base}/${rel}`, { waitUntil: 'load' });
        await settle(page);
        await page.evaluate(relayout);
        await settle(page);
        if (!meta.animations) {
          await page.addStyleTag({ content: freezeCss });
          await settle(page);
        }
        for (const action of meta.actions ?? []) {
          if (action.type === 'hover') await page.hover(action.selector);
          else if (action.type === 'focus') await page.focus(action.selector);
          else if (action.type === 'click') await page.click(action.selector);
          else if (action.type === 'type') await page.type(action.selector, action.text ?? '');
          else if (action.type === 'mousedown') { await page.hover(action.selector); await page.mouse.down(); }
          await settle(page);
        }
        if ((meta.actions ?? []).length > 0) {
          // The helper hook: the applied actions are visible to the document, like the kweb runner exposes them.
          await page.evaluate((n) => { document.documentElement.setAttribute('data-kweb-state', String(n)); }, meta.actions.length);
        }
        const extracted = await page.evaluate(extractInPage, meta);
        const empty = extracted.probes.filter((p) => p.elements.length === 0).map((p) => p.selector);
        if (empty.length > 0) throw new Error(`probe(s) matched no element: ${empty.join(', ')}`);
        if (pageErrors.length > 0) throw new Error(`page error: ${pageErrors.join(' | ')}`);
        const generated = meta.generated ? await captureGenerated(context, page, meta) : null;
        const pngName = `${meta.id}.png`;
        await page.screenshot({ path: join(outDir, pngName), animations: 'disabled', caret: 'hide', scale: 'device', fullPage: false });
        const result = {
          schema: 1,
          caseId: meta.id,
          engine,
          viewport: meta.viewport,
          case: meta,
          document: extracted.document,
          probes: extracted.probes,
          ...(generated ? { generated } : {}),
          screenshot: { file: pngName, width: Math.round(w * dpr), height: Math.round(h * dpr) },
        };
        if (!validateResult(result)) throw new Error(`result violates result.schema.json: ${formatErrors(validateResult.errors)}`);
        writeFileSync(join(outDir, `${meta.id}.json`), JSON.stringify(result, null, 2) + '\n');
        console.log(`ok   ${meta.id}`);
      } catch (e) {
        failures++;
        console.error(`FAIL ${meta.id}: ${e.message}`);
      } finally {
        await context.close();
      }
    }
  } finally {
    await browser.close();
    server.close();
  }
  if (failures > 0) { console.error(`${failures} case(s) failed to capture`); process.exit(1); }
}

main().catch((e) => { console.error(e.stack ?? String(e)); process.exit(1); });
