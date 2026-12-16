import { expect, test } from '@playwright/test';
import { messagesFor } from '../src/i18n/messages';
import { desktopOnly, onPage, phoneOnly, waitUntilDrawn } from './open';

// The language is the first part of the address (ADR 0061): the switch leads to the same page in
// another language, its query kept, and that page is drawn in its own language and direction.

const fa = messagesFor('fa');
const ar = messagesFor('ar');
const en = messagesFor('en');

test('the store opens in Persian, whatever the browser speaks', async ({ page }) => {
  phoneOnly();
  await page.goto('/');
  await expect(page).toHaveURL('/fa');
  await expect(page.locator('html')).toHaveAttribute('lang', 'fa');
  await waitUntilDrawn(page, fa.home.headline);
});

test("the header's switch keeps the page and its query, and draws it in the language chosen", async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa/xyz?group=a', { status: 404, heading: fa.notFound.title }, async () => {
    const languages = page.getByRole('banner').getByRole('group', { name: fa.shell.language });
    await expect(languages.getByRole('link')).toHaveCount(3);
    await expect(languages.getByRole('link', { name: 'فارسی' })).toHaveAttribute('aria-current', 'true');
    await expect(languages.getByRole('link', { name: 'العربية' })).toHaveAttribute('href', '/ar/xyz?group=a');

    await languages.getByRole('link', { name: 'English' }).click();
    await expect(page).toHaveURL('/en/xyz?group=a');
    await waitUntilDrawn(page, en.notFound.title);
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');
    await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
    const english = page.getByRole('banner').getByRole('group', { name: en.shell.language });
    await expect(english.getByRole('link', { name: 'English' })).toHaveAttribute('aria-current', 'true');
  });
});

test("the menu's switch, on a phone, opens the page in Arabic, right to left", async ({ page }) => {
  phoneOnly();
  await onPage(page, '/en', { status: 200, heading: en.home.headline }, async () => {
    await page.getByRole('button', { name: en.shell.menu }).click();
    await page
      .getByRole('dialog', { name: en.shell.menu })
      .getByRole('group', { name: en.shell.language })
      .getByRole('link', { name: 'العربية' })
      .click();
    await expect(page).toHaveURL('/ar');
    await waitUntilDrawn(page, ar.home.headline);
    await expect(page.locator('html')).toHaveAttribute('lang', 'ar');
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  });
});
