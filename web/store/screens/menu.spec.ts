import { expect, test, type Page } from '@playwright/test';
import { locales, type Locale } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { onPage, phoneOnly, waitUntilDrawn } from './open';

// The phone's menu (src/shell/MenuSheet.tsx): a sheet from the foot of the screen, the browser's own
// modal <dialog>, as the panel's overlays (ADR 0030).

const fa = messagesFor('fa');

function menuOf(page: Page, locale: Locale) {
  const words = messagesFor(locale).shell;
  return {
    button: page.getByRole('button', { name: words.menu }),
    sheet: page.getByRole('dialog', { name: words.menu }),
  };
}

for (const locale of locales) {
  test(`menu-${locale}`, async ({ page }) => {
    phoneOnly();
    const words = messagesFor(locale);
    await onPage(page, `/${locale}`, { status: 200, heading: words.home.headline }, async () => {
      const { button, sheet } = menuOf(page, locale);
      await button.click();
      await expect(sheet).toBeVisible();
      // The wordmark, the three groups, every bag, the story and contact, the three languages.
      await expect(sheet.getByRole('link')).toHaveCount(1 + 3 + 3 + 3);
      await expect(page).toHaveScreenshot(`menu-${locale}.png`);
    });
  });
}

test('the menu takes the focus, Esc closes it and the focus returns to its button', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    const { button, sheet } = menuOf(page, 'fa');
    await button.click();
    await expect(sheet).toBeVisible();
    expect(await sheet.evaluate((dialog) => dialog.contains(document.activeElement))).toBe(true);

    // The keyboard goes round the sheet and, past its last stop, to the browser's own bar (the
    // document's body, seen from the page), never to the page behind it.
    const stops = await sheet.evaluate((dialog) => dialog.querySelectorAll('a, button').length);
    const inSheetOrBrowser = () =>
      sheet.evaluate((dialog) => dialog.contains(document.activeElement) || document.activeElement === document.body);
    for (let stop = 0; stop < stops + 2; stop++) {
      await page.keyboard.press('Tab');
      expect(await inSheetOrBrowser()).toBe(true);
    }
    await page.keyboard.press('Shift+Tab');
    expect(await inSheetOrBrowser()).toBe(true);

    await page.keyboard.press('Escape');
    await expect(sheet).toBeHidden();
    await expect(button).toBeFocused();
  });
});

test('a tap outside the sheet, or on its close button, closes it', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    const { button, sheet } = menuOf(page, 'fa');
    await button.click();
    await expect(sheet).toBeVisible();
    // Above the sheet, which rises from the foot of the screen: the dimmed page.
    await page.touchscreen.tap(195, 40);
    await expect(sheet).toBeHidden();

    await button.click();
    await sheet.getByRole('button', { name: fa.shell.close }).click();
    await expect(sheet).toBeHidden();
  });
});

test('a link in the menu closes it and opens its page', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    const { button, sheet } = menuOf(page, 'fa');
    await button.click();
    // The story is built in 11.3c; until then its link opens the store's "not found".
    await sheet.getByRole('link', { name: fa.shell.story }).click();
    await expect(sheet).toBeHidden();
    await expect(page).toHaveURL('/fa/story');
    await waitUntilDrawn(page, fa.notFound.title);
  });
});
