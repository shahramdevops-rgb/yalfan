// Opens one app through the production stack's proxy in headless Chrome and fails when its page does
// not come up under the proxy's Content-Security-Policy (ADR 0008), or Chrome would not install it
// (ADR 0052): the login form must show, the stylesheet and the Vazirmatn font must load, the browser
// must refuse nothing and report no script error, and Chrome must name nothing that stops installing
// the app from its manifest. Why: a policy that blocks the app leaves a blank page, and a manifest
// Chrome cannot use leaves no «نصب برنامه» in its menu; only a browser shows either. Run by
// scripts/stack-check.ps1 for each site, with a name for its picture and the site's door to the API:
//   node web/scripts/stack-browser.mjs https://panel.localhost:8443/ panel /panel/
// Uses the installed Chrome, so it downloads no browser. The certificate is not checked here:
// stack-check.ps1 checks it with curl against Caddy's own root.
// The callback given to page.evaluate runs in the page, where these exist.
/* global document, getComputedStyle */
import { mkdirSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from '@playwright/test';

const [url, name, door] = process.argv.slice(2);
if (!url || !name || !door?.startsWith('/') || !door.endsWith('/')) {
  console.error(
    'Usage: node scripts/stack-browser.mjs <the app address> <a name for its picture> <its door, /panel/ or /app/>',
  );
  process.exit(2);
}

const out = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', 'artifacts', 'check');
mkdirSync(out, { recursive: true });

const problems = [];
// A profile of its own, thrown away afterwards: Playwright's usual context is incognito, where
// Chrome installs nothing, so its verdict would only ever be "in-incognito".
const profile = mkdtempSync(join(tmpdir(), 'yalfan-stack-browser-'));
let context;
try {
  context = await chromium.launchPersistentContext(profile, { channel: 'chrome', ignoreHTTPSErrors: true });
  const page = context.pages()[0] ?? (await context.newPage());

  page.on('console', (message) => {
    if (message.type() !== 'error') return;
    // The page asks the API whether a session is open; without one the API answers 401, and
    // Chrome reports every 4xx answer. Those belong to the API, not to the policy, but only at
    // the site's own door: a 4xx under the other app's door means this site serves the wrong
    // app, whose calls its proxy never forwards (ADR 0052 point 8).
    const from = message.location().url;
    if (message.text().startsWith('Failed to load resource') && from && new URL(from).pathname.startsWith(door)) return;
    problems.push(`console: ${message.text()}`);
  });
  page.on('pageerror', (error) => problems.push(`script error: ${error.message}`));
  page.on('requestfailed', (request) =>
    problems.push(`request failed: ${request.url()} (${request.failure()?.errorText ?? 'no reason'})`),
  );

  await page.goto(url, { waitUntil: 'networkidle' });
  const form = page.locator('input[autocomplete="tel"]');
  await form.waitFor({ state: 'visible', timeout: 15_000 });

  const looks = await page.evaluate(async () => {
    await document.fonts.ready;
    return {
      fontFamily: getComputedStyle(document.body).fontFamily,
      loadedFonts: [...document.fonts].filter((face) => face.status === 'loaded').map((face) => face.family),
    };
  });
  if (!/vazirmatn/i.test(looks.fontFamily))
    problems.push(`the stylesheet did not apply: body font is ${looks.fontFamily}`);
  if (!looks.loadedFonts.some((family) => /vazirmatn/i.test(family))) problems.push('the Vazirmatn font did not load');

  // Chrome's own verdict, through the DevTools protocol, as its Application panel shows it: the
  // manifest it read, and what would stop installing the app.
  const devtools = await context.newCDPSession(page);
  const manifest = await devtools.send('Page.getAppManifest');
  if (!manifest.url) problems.push('Chrome found no manifest');
  for (const error of manifest.errors) problems.push(`manifest: ${error.message}`);
  const { installabilityErrors } = await devtools.send('Page.getInstallabilityErrors');
  for (const error of installabilityErrors) {
    const details = error.errorArguments.map((argument) => `${argument.name}=${argument.value}`).join(', ');
    problems.push(`not installable: ${error.errorId}${details ? ` (${details})` : ''}`);
  }

  await page.screenshot({ path: resolve(out, `stack-login-${name}.png`) });
} catch (error) {
  problems.push(`the login page did not come up: ${error instanceof Error ? error.message : String(error)}`);
} finally {
  await context?.close();
  // A helper of Chrome's may still hold a file for a moment on Windows; a profile left behind in
  // the temporary folder must not hide the verdict above.
  try {
    rmSync(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
  } catch (error) {
    console.log(
      `note: the profile ${profile} was not removed (${error instanceof Error ? error.message : String(error)})`,
    );
  }
}

if (problems.length > 0) {
  for (const problem of problems) console.log(problem);
  process.exit(1);
}
console.log(
  'The login page came up with its stylesheet and font, the browser refused nothing, and Chrome would install it.',
);
