// Opens the panel through the production stack's proxy in headless Chrome and fails when the page
// does not come up under the proxy's Content-Security-Policy (ADR 0008): the login form must show,
// the stylesheet and the Vazirmatn font must load, and the browser must refuse nothing and report
// no script error. Why: a policy that blocks the panel leaves a blank page, and only a browser
// shows it. Run by scripts/stack-check.ps1:
//   node web/panel/scripts/stack-browser.mjs https://panel.localhost:8443/
// Uses the installed Chrome, so it downloads no browser. The certificate is not checked here:
// stack-check.ps1 checks it with curl against Caddy's own root.
// The callback given to page.evaluate runs in the page, where these exist.
/* global document, getComputedStyle */
import { mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from '@playwright/test';

const url = process.argv[2];
if (!url) {
  console.error('Usage: node scripts/stack-browser.mjs <the panel address>');
  process.exit(2);
}

const out = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', '..', 'artifacts', 'check');
mkdirSync(out, { recursive: true });

const problems = [];
const browser = await chromium.launch({ channel: 'chrome' });
try {
  const context = await browser.newContext({ ignoreHTTPSErrors: true });
  const page = await context.newPage();

  page.on('console', (message) => {
    if (message.type() !== 'error') return;
    // The page asks the API whether a session is open; without one the API answers 401, and
    // Chrome reports every 4xx answer. Those belong to the API, not to the policy.
    if (message.text().startsWith('Failed to load resource') && message.location().url.includes('/panel/')) return;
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

  await page.screenshot({ path: resolve(out, 'stack-login.png') });
} catch (error) {
  problems.push(`the login page did not come up: ${error instanceof Error ? error.message : String(error)}`);
} finally {
  await browser.close();
}

if (problems.length > 0) {
  for (const problem of problems) console.log(problem);
  process.exit(1);
}
console.log('The login page came up with its stylesheet and font, and the browser refused nothing.');
