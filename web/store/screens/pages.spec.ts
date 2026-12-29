import { expect, test } from '@playwright/test';
import { locales } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { addressOf, links } from '../src/shell/links';
import { fill } from '../src/i18n/numbers';
import { onPage } from './open';
import { storeApiDown } from './ports';
import { catalogs, named } from './sample';

interface Screen {
  /** The picture's file name, before the width: `home-fa` becomes `home-fa-phone.png`. */
  name: string;
  /** A path on the store, or a whole address on the store whose API is down. */
  path: string;
  status: number;
  /** The page's heading, waited for before the picture. */
  heading: string;
}

/** «Navy» as each language types it, the Persian one on an Arabic keyboard. */
const searches = { fa: 'سرمه اي', ar: 'كحلي', en: 'navy' };

const bagHeadings = { fa: 'الوند کتان کرم', ar: 'ألوند كتان كريمي', en: 'Alvand Cream linen' };
const oneHeadings = { fa: 'الوند کتان طوسی', ar: 'ألوند كتان رمادي', en: 'Alvand Grey linen' };

// The store's pages (ADR 0063), each in its three languages: Persian and Arabic right to left, English
// left to right. A page added to the store is added here too.
const screens: Screen[] = locales.flatMap((locale) => {
  const words = messagesFor(locale);
  const shoulder = catalogs[locale].groups.find((group) => addressOf(group) === named.group('shoulder'))!;
  return [
    // The headline beside the newest bag's photo, the groups, the newest bags, the workshop's steps, the
    // prints (task 11.4h); on the English page the workshop's own photos in some of the places, and a group and
    // a model with no English yet, shown in Persian (screens/sample.ts).
    { name: `home-${locale}`, path: `/${locale}`, status: 200, heading: words.home.headline },
    // The list with a group and two colours chosen.
    {
      name: `list-${locale}`,
      path: links.bags(locale, { group: addressOf(shoulder), colours: ['green', 'navy'] }),
      status: 200,
      heading: shoulder.name.text,
    },
    // A search with one of the groups it found chosen: the words under the title and in the header's
    // field, and only the groups and colours it found a bag in.
    {
      name: `search-${locale}`,
      path: links.bags(locale, { search: searches[locale], group: addressOf(shoulder) }),
      status: 200,
      heading: shoulder.name.text,
    },
    // A bag of three photos in its large size (task 11.4f): the first large, the small ones under it or the
    // dots on a phone, the workshop's words, the model's bags as squares, the sizes, its code and size, the
    // bags beside it.
    {
      name: `bag-${locale}`,
      path: links.bag(locale, 109, 2, 2),
      status: 200,
      heading: bagHeadings[locale],
    },
    // The same model's bag of one photo: nothing under it to choose.
    { name: `bag-one-${locale}`, path: links.bag(locale, 109, 1), status: 200, heading: oneHeadings[locale] },
    // The story (task 11.3c): its words beside the newest bag's first photo, then the workshop's steps.
    { name: `story-${locale}`, path: links.story(locale), status: 200, heading: words.story.title },
    // The contact page: the number in large type, its messengers and hours, the landline, Telegram (Arabic and English),
    // the email, Instagram, the address, the wholesale buyers' box.
    { name: `contact-${locale}`, path: links.contact(locale), status: 200, heading: words.contact.title },
    // The terms of purchase (task 11.7), the workshop's own texts on delivery and returns among them, and the
    // privacy page.
    { name: `terms-${locale}`, path: links.terms(locale), status: 200, heading: words.terms.title },
    { name: `privacy-${locale}`, path: links.privacy(locale), status: 200, heading: words.privacy.title },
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
    path: links.bags('en', { group: named.group('backpack'), colours: ['brown'] }),
    status: 200,
    heading: 'کوله‌پشتی',
  },
  // Two of the workshop's prints chosen (task 11.5d), in two groups, and only their bags' colours to choose from.
  {
    name: 'list-prints-fa',
    path: links.bags('fa', { prints: [named.print('leopard'), named.print('floral')] }),
    status: 200,
    heading: fa.shell.all,
  },
  // One print's list, by its name (task 11.6), in Persian and, not named in English yet, on an English page.
  {
    name: 'list-print-fa',
    path: links.bags('fa', { prints: [named.print('leopard')] }),
    status: 200,
    heading: fill(fa.list.printTitle, { print: 'پلنگی' }),
  },
  {
    name: 'list-print-persian-name-en',
    path: links.bags('en', { prints: [named.print('paisley')] }),
    status: 200,
    heading: fill(messagesFor('en').list.printTitle, { print: 'بته‌جقه' }),
  },
  { name: 'list-last-fa', path: '/fa/bags?page=2', status: 200, heading: fa.shell.all },
  {
    name: 'list-none-fa',
    path: links.bags('fa', { group: named.group('hand'), colours: ['green'] }),
    status: 200,
    heading: 'کیف دستی',
  },
  // A bag with no sizes, its name, group and the workshop's words still in Persian on an English page.
  {
    name: 'bag-persian-name-en',
    path: '/en/bags/107',
    status: 200,
    heading: 'کولهٔ دانش‌آموزی بزرگ سه‌جیبه Navy linen',
  },
  { name: 'search-none-fa', path: links.bags('fa', { search: 'چمدان' }), status: 200, heading: fa.shell.all },
  // The story when the catalog cannot be read: its words still, the woven ground in the photo's place.
  { name: 'story-api-down-fa', path: `${storeApiDown}${links.story('fa')}`, status: 200, heading: fa.story.title },
);

for (const screen of screens) {
  test(screen.name, async ({ page }) => {
    await onPage(page, screen.path, screen, async () => {
      // A photo far down the page is asked for only as it comes near (`loading="lazy"`), which a picture of the
      // whole page never waits for: asked for now, and drawn.
      await page.evaluate(() =>
        Promise.all(
          Array.from(document.images, (image) => {
            image.loading = 'eager';
            return image.decode();
          }),
        ),
      );
      // The way to buy in its own place: a picture of the whole page has no foot of the screen for it to stay at, and
      // would show it over what stands there (screens/cart.spec.ts has it at the foot).
      await page.evaluate(() => {
        for (const bar of document.querySelectorAll<HTMLElement>('[data-buy-bar]')) {
          Object.assign(bar.style, { position: 'relative', bottom: 'auto' });
        }
      });
      await expect(page).toHaveScreenshot(`${screen.name}.png`, { fullPage: true });
    });
  });
}
