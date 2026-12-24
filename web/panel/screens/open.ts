import { expect, type Locator, type Page } from '@playwright/test';
import { answerApi } from './api';
import * as sample from './sample';

/**
 * Loaded: what the page is about is on it, and no grey placeholder or splash is left. `shows` is
 * something from the sample data the page shows only once its data has loaded; null only for a
 * page that loads none, which waits for its main heading instead.
 */
export async function waitUntilLoaded(page: Page, shows: string | null) {
  // A list's rows are drawn twice, as a table and as cards, and the width shows one (ADR 0032).
  const main =
    shows === null
      ? page.getByRole('heading', { level: 1 })
      : page.getByText(shows, { exact: true }).filter({ visible: true }).first();
  await expect(main).toBeVisible();
  await expect(page.locator('.animate-pulse')).toHaveCount(0);
  // A photo far down the page is asked for only when it is near (`loading="lazy"`), which a picture of
  // the whole page never waits for: asked for now, and drawn.
  await page.evaluate(() =>
    Promise.all(
      Array.from(document.images, (image) => {
        image.loading = 'eager';
        return image.decode();
      }),
    ),
  );
  await page.waitForLoadState('networkidle');
  await page.evaluate(() => document.fonts.ready);
}

/**
 * Opens a page against the sample API at the frozen moment, as the screenshots do (ADR 0028), and
 * runs a behaviour test's steps on it (ADR 0030). A request the sample API has no answer for, or an
 * error thrown in the page, fails the test by name, in place of the symptom it caused. `before` runs
 * before the page opens, for an answer of its own: Playwright asks the last route added first, so one
 * added earlier would never be asked.
 */
export async function onPage(
  page: Page,
  path: string,
  shows: string,
  steps: () => Promise<void>,
  before?: () => Promise<void>,
) {
  const pageErrors: string[] = [];
  page.on('pageerror', (error) => pageErrors.push(error.message));
  await page.clock.setFixedTime(sample.now);
  const unanswered = await answerApi(page, { signedIn: true });

  try {
    await before?.();
    await page.goto(path);
    await waitUntilLoaded(page, shows);
    await steps();
  } finally {
    expect(unanswered, `requests the sample API has no answer for: ${unanswered.join(', ')}`).toEqual([]);
    expect(pageErrors, `errors thrown in the page: ${pageErrors.join(' | ')}`).toEqual([]);
  }
}

/** Every request the page sends to the API, as «METHOD path», to tell what a step sent or did not. */
export function recordRequests(page: Page): string[] {
  const sent: string[] = [];
  page.on('request', (request) => {
    const url = new URL(request.url());
    if (url.pathname.startsWith('/panel/')) {
      sent.push(`${request.method()} ${url.pathname}`);
    }
  });
  return sent;
}

/**
 * Whether the first visible element matching `selector` has the focus in the very drawing that first shows
 * it: called before the step that draws it, answered after. `toBeFocused` waits, so it passes a focus that
 * comes some milliseconds later, which can take it back from a Tab pressed in between (task 2.12d). The
 * observer runs right after React's drawing, before anything React leaves for later.
 */
export async function focusAsDrawn(page: Page, selector: string): Promise<() => Promise<void>> {
  await page.evaluate((wanted) => {
    const drawn = () =>
      Array.from(document.querySelectorAll(wanted)).find((element) => element.getClientRects().length > 0);
    if (drawn()) {
      throw new Error(`${wanted} is on the page already`);
    }

    const at = window as Window & { focusAsDrawn?: string };
    at.focusAsDrawn = undefined;
    const observer = new MutationObserver(() => {
      const element = drawn();
      if (element) {
        observer.disconnect();
        at.focusAsDrawn = document.activeElement === element ? 'on it' : `on ${document.activeElement?.tagName}`;
      }
    });
    observer.observe(document.body, { childList: true, subtree: true });
  }, selector);

  return () =>
    expect
      .poll(() => page.evaluate(() => (window as Window & { focusAsDrawn?: string }).focusAsDrawn), {
        message: `the focus as ${selector} is drawn`,
      })
      .toBe('on it');
}

/**
 * What the first `selector` on the page says in each drawing from now on, '' while there is none, written
 * down when it changes: what is drawn on the way to a page, and gone again before a test that waits for
 * that page could see it (task 2.12e).
 */
export async function recordDrawings(page: Page, selector: string): Promise<() => Promise<string[]>> {
  await page.evaluate((wanted) => {
    const read = () => document.querySelector(wanted)?.textContent ?? '';
    const drawings = [read()];
    (window as Window & { drawings?: string[] }).drawings = drawings;
    new MutationObserver(() => {
      const now = read();
      if (now !== drawings[drawings.length - 1]) {
        drawings.push(now);
      }
    }).observe(document.body, { childList: true, subtree: true, characterData: true });
  }, selector);

  return () => page.evaluate(() => (window as Window & { drawings?: string[] }).drawings ?? []);
}

/**
 * Puts a dialog on a whole pixel before its picture is taken. A dialog is centred in the window, so one
 * whose height and the window's differ by an odd number stands on half a pixel, where its rounded
 * corners are drawn a little differently from run to run (the payment's summary, seen in 2.10b): one
 * pixel more of window puts it on a whole one. Nothing in the page changes.
 */
export async function onWholePixel(page: Page, dialog: Locator) {
  const box = await dialog.boundingBox();
  const viewport = page.viewportSize();
  if (box && viewport && box.y % 1 !== 0) {
    await page.setViewportSize({ width: viewport.width, height: viewport.height + 1 });
    await expect.poll(async () => ((await dialog.boundingBox())?.y ?? 0.5) % 1).toBe(0);
  }
}
