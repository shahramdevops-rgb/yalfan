// Opens one site through the production stack's proxy in headless Chrome and fails when its page does
// not come up under its Content-Security-Policy (ADR 0008), or Chrome would not install the app
// (ADR 0052). At an app's site the login form must show, and Chrome must name nothing that stops
// installing the app from its manifest. At the store's (ADR 0062), at a phone's width, the page must
// be in its language and direction, and its menu must open, which only the page's own scripts do, so
// a nonce they lack shows there; and a bag must come out of a visitor's cart, which the store's server
// refuses when the proxy does not hand on the address the visitor is at, nor the browser its own under a
// Referrer-Policy of no-referrer: so with the page's scripts and without any (ADR 0098). At both the
// stylesheet and the Vazirmatn font must load, and the browser must refuse nothing and report no
// script error. Why: a policy that blocks the page leaves it blank or dead to a tap, and a manifest
// Chrome cannot use leaves no «نصب برنامه» in its menu; only a browser shows either. Run by scripts/stack-check.ps1 for each site, with a name for its
// picture and an app's door to the API; the store has none:
//   node web/scripts/stack-browser.mjs https://panel.localhost:8443/ panel /panel/
//   node web/scripts/stack-browser.mjs https://store.localhost:8443/fa store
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
const store = name === 'store';
if (!url || !name || (store ? door !== undefined : !door?.startsWith('/') || !door.endsWith('/'))) {
  console.error(
    'Usage: node scripts/stack-browser.mjs <the app address> <a name for its picture> <its door, /panel/ or /app/>\n' +
      '   or: node scripts/stack-browser.mjs <a store page> store',
  );
  process.exit(2);
}

const out = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', 'artifacts', 'check');
mkdirSync(out, { recursive: true });

const problems = [];
/** What a browser says went wrong on a page: a refusal of its policy, a script's error, a request that failed. */
function watch(page, scripts = true) {
  page.on('console', (message) => {
    if (message.type() !== 'error') return;
    // The page asks the API whether a session is open; without one the API answers 401, and
    // Chrome reports every 4xx answer. Those belong to the API, not to the policy, but only at
    // the site's own door: a 4xx under the other app's door means this site serves the wrong
    // app, whose calls its proxy never forwards (ADR 0052 point 8).
    // The store calls no API from the browser, so nothing is passed by there.
    const from = message.location().url;
    if (
      !store &&
      message.text().startsWith('Failed to load resource') &&
      from &&
      new URL(from).pathname.startsWith(door)
    )
      return;
    problems.push(`console: ${message.text()}`);
  });
  page.on('pageerror', (error) => problems.push(`script error: ${error.message}`));
  page.on('requestfailed', (request) => {
    // With scripts off Chrome refuses every script of the page, which is what was asked of it.
    if (!scripts && request.resourceType() === 'script') return;
    problems.push(`request failed: ${request.url()} (${request.failure()?.errorText ?? 'no reason'})`);
  });
}

/** Opens the cart with one bag in it and takes the bag out: the line goes, and the cookie with it. */
async function takeOutOfCart(visitor, scripts) {
  await visitor.addCookies([{ name: 'cart', value: '99999999-1_1', url: new URL(url).origin, httpOnly: true }]);
  const cart = await visitor.newPage();
  watch(cart, scripts);
  await cart.goto(new URL('/fa/cart', url).href, { waitUntil: 'networkidle' });
  await cart.locator('main li form button').click({ timeout: 15_000 });
  await cart.locator('main li').waitFor({ state: 'detached', timeout: 5_000 });
  // An error page has no line either.
  const emptied = await cart.locator('main a[href$="/fa/bags"]').count();
  const kept = (await visitor.cookies()).some((cookie) => cookie.name === 'cart');
  if (emptied === 0 || kept)
    problems.push(`the cart was not emptied: at ${cart.url()}, its cookie ${kept ? 'kept' : 'gone'}`);
}

// A profile of its own, thrown away afterwards: Playwright's usual context is incognito, where
// Chrome installs nothing, so its verdict would only ever be "in-incognito".
const profile = mkdtempSync(join(tmpdir(), 'yalfan-stack-browser-'));
let context;
try {
  context = await chromium.launchPersistentContext(profile, {
    channel: 'chrome',
    ignoreHTTPSErrors: true,
    // The store at a phone's width, where its menu is a button (ADR 0061); the apps as they were.
    ...(store ? { viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true } : {}),
  });
  const page = context.pages()[0] ?? (await context.newPage());

  watch(page);

  await page.goto(url, { waitUntil: 'networkidle' });
  if (store) {
    // Its language and direction from the address (ADR 0061 point 4), and the menu, a <dialog> the
    // page's script opens: with a script refused, the button does nothing. The header's first such
    // button is the menu's; the search's sheet comes after it (ADR 0065).
    const locale = new URL(url).pathname.split('/')[1];
    const html = await page.evaluate(() => ({
      lang: document.documentElement.lang,
      dir: document.documentElement.dir,
    }));
    const dir = locale === 'en' ? 'ltr' : 'rtl';
    if (html.lang !== locale || html.dir !== dir)
      problems.push(`the page is lang="${html.lang}" dir="${html.dir}", not ${locale} and ${dir}`);
    await page.locator('header button[aria-haspopup="dialog"]').first().click({ timeout: 15_000 });
    await page.locator('dialog[open]').waitFor({ state: 'visible', timeout: 5_000 });
    // The cart, whose every change is a form the store's server takes only from its own address. A bag no
    // store has, so it needs none here and changes nothing but this browser's own cookie.
    // In a tab of its own: leaving this one would break off what its open menu is still reading ahead.
    await takeOutOfCart(context, true);
    const plain = await chromium.launch({ channel: 'chrome' });
    try {
      await takeOutOfCart(await plain.newContext({ ignoreHTTPSErrors: true, javaScriptEnabled: false }), false);
    } finally {
      await plain.close();
    }
  } else {
    const form = page.locator('input[autocomplete="tel"]');
    await form.waitFor({ state: 'visible', timeout: 15_000 });
  }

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

  // Chrome's own verdict on an app, through the DevTools protocol, as its Application panel shows
  // it: the manifest it read, and what would stop installing the app. The store is no app to install.
  if (!store) {
    const devtools = await context.newCDPSession(page);
    const manifest = await devtools.send('Page.getAppManifest');
    if (!manifest.url) problems.push('Chrome found no manifest');
    for (const error of manifest.errors) problems.push(`manifest: ${error.message}`);
    const { installabilityErrors } = await devtools.send('Page.getInstallabilityErrors');
    for (const error of installabilityErrors) {
      const details = error.errorArguments.map((argument) => `${argument.name}=${argument.value}`).join(', ');
      problems.push(`not installable: ${error.errorId}${details ? ` (${details})` : ''}`);
    }
  }

  await page.screenshot({ path: resolve(out, store ? 'stack-store.png' : `stack-login-${name}.png`) });
} catch (error) {
  problems.push(
    `the ${store ? 'store' : 'login'} page did not come up: ${error instanceof Error ? error.message : String(error)}`,
  );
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
  store
    ? 'The store came up in its language with its stylesheet and font, its menu opened, a bag came out of the cart, and the browser refused nothing.'
    : 'The login page came up with its stylesheet and font, the browser refused nothing, and Chrome would install it.',
);
