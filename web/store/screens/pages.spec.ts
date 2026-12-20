import { expect, test } from '@playwright/test';
import { locales } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { links } from '../src/shell/links';
import { onPage } from './open';
import { storeApiDown } from './ports';
import { catalogs, ids } from './sample';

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
  const shoulder = catalogs[locale].groups.find((group) => group.id === ids.group('shoulder'))!;
  return [
    // The header with the groups, the first page's band, the newest bags, the workshop, the footer; on
    // the English page a group and a model have no English yet and show in Persian (screens/sample.ts).
    { name: `home-${locale}`, path: `/${locale}`, status: 200, heading: words.home.headline },
    // The list with a group and two colours chosen.
    {
      name: `list-${locale}`,
      path: links.bags(locale, { group: shoulder.id, colours: [ids.colour('navy'), ids.colour('green')] }),
      status: 200,
      heading: shoulder.name.text,
    },
    // An address no page answers, inside the store's frame.
    { name: `not-found-${locale}`, path: `/${locale}/xyz`, status: 404, heading: words.notFound.title },
    // The catalog cannot be read: the frame without its groups, and the error page in it.
    { name: `error-${locale}`, path: `${storeApiDown}/${locale}`, status: 500, heading: words.error.title },
  ];
});

// The list's other states, the same in every language but for their words.
const fa = messagesFor('fa');
screens.push(
  // A group with no English yet: its Persian name as an English page's title, in the store's own face.
  {
    name: 'list-persian-name-en',
    path: links.bags('en', { group: ids.group('backpack'), colours: [ids.colour('brown')] }),
    status: 200,
    heading: 'کوله‌پشتی',
  },
  { name: 'list-last-fa', path: '/fa/bags?page=2', status: 200, heading: fa.shell.all },
  {
    name: 'list-none-fa',
    path: links.bags('fa', { group: ids.group('hand'), colours: [ids.colour('green')] }),
    status: 200,
    heading: 'کیف دستی',
  },
);

for (const screen of screens) {
  test(screen.name, async ({ page }) => {
    await onPage(page, screen.path, screen, async () => {
      await expect(page).toHaveScreenshot(`${screen.name}.png`, { fullPage: true });
    });
  });
}
