import { expect, test, type Page } from '@playwright/test';
import { ports, unansweredUrl } from './ports';

/** The store's own addresses: a page asks nothing of any other (docs/design/store-brief.md). */
const ownOrigins = [ports.store, ports.storeApiDown].map((port) => `http://127.0.0.1:${port}`);

/** For a behaviour that is the same at every width: run once, at the phone's. */
export const phoneOnly = () => test.skip(test.info().project.name !== 'phone', 'the same at every width');

/** For the header's row of links and its languages, which a phone has in its menu instead. */
export const desktopOnly = () => test.skip(test.info().project.name !== 'desktop', "the header's own row");

/**
 * Drawn: its heading is on the page, nothing is still loading, its faces have arrived and it stands where it
 * opens. The store's "not found" and error pages are drawn by its scripts (ADR 0063), so their heading is
 * waited for, not found in the HTML.
 */
export async function waitUntilDrawn(page: Page, heading: string) {
  await expect(page.getByRole('heading', { level: 1, name: heading })).toBeVisible();
  await page.waitForLoadState('networkidle');
  await page.evaluate(() => document.fonts.ready);
  // A card's photo growing into its page (task 11.4f) puts the new page in place first and takes it to its
  // top only once its photos have come, half a second at most: a step that scrolled in between was undone.
  await page.evaluate(
    () =>
      (document as Document & { activeViewTransition?: ViewTransition | null }).activeViewTransition
        ?.updateCallbackDone,
  );
}

/**
 * Opens a page of the store (`path`, or a whole address on the store whose API is down), checks the
 * status it was answered with, waits until it is drawn, and runs a test's steps on it. Fails, by name,
 * on: an error thrown in the page; a script or style the page's Content-Security-Policy refused (the
 * nonce of ADR 0062, checked in the browser on every page); a request to any address but the store's;
 * a request the stand-in API had no answer for.
 */
export async function onPage(
  page: Page,
  path: string,
  expected: { status: number; heading: string },
  steps: () => Promise<void>,
) {
  const pageErrors: string[] = [];
  const refused: string[] = [];
  const elsewhere: string[] = [];
  page.on('pageerror', (error) => pageErrors.push(error.message));
  page.on('console', (message) => {
    if (message.type() === 'error' && message.text().includes('Content Security Policy')) {
      refused.push(message.text());
    }
  });
  page.on('request', (request) => {
    const url = new URL(request.url());
    if (url.protocol.startsWith('http') && !ownOrigins.includes(url.origin)) {
      elsewhere.push(request.url());
    }
  });

  try {
    const response = await page.goto(path);
    expect(response?.status(), `the status ${path} was answered with`).toBe(expected.status);
    await waitUntilDrawn(page, expected.heading);
    await steps();
  } finally {
    // Soft, so a step that failed first is still the error reported, with these beside it.
    expect.soft(pageErrors, `errors thrown in the page: ${pageErrors.join(' | ')}`).toEqual([]);
    expect.soft(refused, `refused by the page's policy: ${refused.join(' | ')}`).toEqual([]);
    expect.soft(elsewhere, `requests to another address: ${elsewhere.join(', ')}`).toEqual([]);
    const unanswered = (await (await fetch(unansweredUrl)).json()) as string[];
    expect.soft(unanswered, `requests the stand-in API has no answer for: ${unanswered.join(', ')}`).toEqual([]);
  }
}
