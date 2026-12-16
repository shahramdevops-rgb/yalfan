import { expect, test } from '@playwright/test';
import { messagesFor } from '../src/i18n/messages';
import { onPage, phoneOnly, waitUntilDrawn } from './open';
import { ports, storeApiDown } from './ports';

// The store's "not found" and error pages (src/app/[locale]/not-found.tsx, error.tsx): in the
// visitor's language, inside the store's frame, with the way on. Both are drawn by the page's scripts
// (ADR 0063); the status and `noindex` a search engine reads are the server's.

const fa = messagesFor('fa');
const en = messagesFor('en');

test('an address that does not exist is answered 404, not kept by search engines, and leads home', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/en/xyz', { status: 404, heading: en.notFound.title }, async () => {
    // In the server's own answer, which a search engine reads, not only in the page drawn from it.
    const served = await page.request.get('/en/xyz');
    expect(served.status()).toBe(404);
    expect(await served.text()).toContain('<meta name="robots" content="noindex"/>');
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');
    await page.getByRole('link', { name: en.notFound.back }).click();
    await expect(page).toHaveURL('/en');
    await waitUntilDrawn(page, en.home.headline);
  });
});

test("a language the store does not have is its own 404, in Persian, the store's first", async ({ page }) => {
  phoneOnly();
  await onPage(page, '/de', { status: 404, heading: fa.notFound.title }, async () => {
    await expect(page.locator('html')).toHaveAttribute('lang', 'fa');
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  });
});

test('a page the catalog fails is answered 500, and «try again» asks the server again', async ({ page }) => {
  phoneOnly();
  await onPage(page, `${storeApiDown}/en`, { status: 500, heading: en.error.title }, async () => {
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');
    // The page asked of the server again, as the router does (its `rsc` header), not a link's
    // prefetch (`next-router-prefetch`), which the page's own links may send at any time.
    const askedAgain = page.waitForRequest((request) => {
      const url = new URL(request.url());
      const headers = request.headers();
      return (
        url.port === String(ports.storeApiDown) &&
        url.pathname === '/en' &&
        headers.rsc === '1' &&
        headers['next-router-prefetch'] === undefined
      );
    });
    await page.getByRole('button', { name: en.error.retry }).click();
    await askedAgain;
    // The API is still down: the same page, in the same place.
    await waitUntilDrawn(page, en.error.title);
  });
});
