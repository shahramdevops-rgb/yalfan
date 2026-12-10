import { expect, type Page } from '@playwright/test';
import { answerApi, type SampleApi } from './api';
import * as sample from './sample';

/**
 * Loaded: what the page is about is on it, and no grey placeholder or splash is left. `shows` is
 * something the page shows only once its data has loaded; null for the login, which waits for its
 * heading instead.
 */
export async function waitUntilLoaded(page: Page, shows: string | null) {
  const main =
    shows === null ? page.getByRole('heading', { level: 1 }) : page.getByText(shows, { exact: true }).first();
  await expect(main).toBeVisible();
  await expect(page.locator('.animate-pulse')).toHaveCount(0);
  await page.waitForLoadState('networkidle');
  await page.evaluate(() => document.fonts.ready);
}

/**
 * Opens a page against the sample API at the frozen moment (ADR 0028) and runs a test's steps on
 * it. A request the sample API has no answer for, or an error thrown in the page, fails the test by
 * name. `before` runs after the sample API is set up and before the page opens, for an answer of
 * the test's own.
 */
export async function onPage(
  page: Page,
  path: string,
  api: SampleApi,
  shows: string | null,
  steps: () => Promise<void>,
  before?: () => Promise<void>,
) {
  const pageErrors: string[] = [];
  page.on('pageerror', (error) => pageErrors.push(error.message));
  await page.clock.setFixedTime(sample.now);
  const unanswered = await answerApi(page, api);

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

/** Every request the page sends to the API, as «METHOD path», to tell what a step sent. */
export function recordRequests(page: Page): string[] {
  const sent: string[] = [];
  page.on('request', (request) => {
    const url = new URL(request.url());
    if (url.pathname.startsWith('/app/') || url.pathname.startsWith('/panel/')) {
      sent.push(`${request.method()} ${url.pathname}`);
    }
  });
  return sent;
}
