import { expect, test } from '@playwright/test';
import { locales } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { onPage } from './open';
import { storeApiDown } from './ports';

interface Screen {
  /** The picture's file name, before the width: `home-fa` becomes `home-fa-phone.png`. */
  name: string;
  /** A path on the store, or a whole address on the store whose API is down. */
  path: string;
  status: number;
  /** The page's heading, waited for before the picture. */
  heading: string;
}

// The store's pages (ADR 0063), each in its three languages: Persian and Arabic right to left, English
// left to right. A page added to the store is added here too.
const screens: Screen[] = locales.flatMap((locale) => {
  const words = messagesFor(locale);
  return [
    // The header with the groups, the first page's band, the footer; on the English page one group
    // has no English yet and shows in Persian (screens/sample.ts).
    { name: `home-${locale}`, path: `/${locale}`, status: 200, heading: words.home.headline },
    // An address no page answers, inside the store's frame.
    { name: `not-found-${locale}`, path: `/${locale}/xyz`, status: 404, heading: words.notFound.title },
    // The catalog cannot be read: the frame without its groups, and the error page in it.
    { name: `error-${locale}`, path: `${storeApiDown}/${locale}`, status: 500, heading: words.error.title },
  ];
});

for (const screen of screens) {
  test(screen.name, async ({ page }) => {
    await onPage(page, screen.path, screen, async () => {
      await expect(page).toHaveScreenshot(`${screen.name}.png`, { fullPage: true });
    });
  });
}
