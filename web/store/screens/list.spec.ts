import { expect, test, type Page } from '@playwright/test';
import { longestSearch } from '../src/catalog/search';
import { cartCookie } from '../src/cart/cart';
import { cartWords } from '../src/i18n/cart';
import { locales, type Locale } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { fill } from '../src/i18n/numbers';
import { addressOf, links } from '../src/shell/links';
import { desktopOnly, onPage, phoneOnly, waitUntilDrawn } from './open';
import { ports, storeApiDown } from './ports';
import { cardCount, catalogs, named } from './sample';

// The list of bags (11.3, ADR 0064): the choice lives in the address, so it can be
// sent, Back returns to it, and the server draws it whole for a search engine or a visitor with no
// script.

const fa = messagesFor('fa');
const en = messagesFor('en');

const main = (page: Page) => page.getByRole('main');
/** The cards, by their names: a card's name is its link and its heading. */
const cards = (page: Page) => main(page).locator('ul.bag-grid > li');
const chip = (page: Page, group: string, name: string) =>
  main(page).getByRole('group', { name: group }).getByRole('link', { name, exact: true });

test('a group and colours are chosen in place, kept in the address, and Back undoes them', async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    const count = main(page).getByRole('status');
    await expect(count).toHaveText('۴۵ کیف');

    await chip(page, fa.list.groups, 'کیف دوشی').click();
    await expect(page).toHaveURL(links.bags('fa', { group: named.group('shoulder') }));
    await expect(page.getByRole('heading', { level: 1, name: 'کیف دوشی' })).toBeVisible();
    await expect(count).toHaveText('۲۲ کیف');
    await expect(cards(page)).toHaveCount(22);
    // The focus stays on the chip, so the keyboard goes on from where it was.
    await expect(chip(page, fa.list.groups, 'کیف دوشی')).toBeFocused();
    await expect(chip(page, fa.list.groups, 'کیف دوشی')).toHaveAttribute('aria-current', 'true');
    // The header says which list is open.
    await expect(page.getByRole('banner').getByRole('link', { name: 'کیف دوشی' })).toHaveAttribute(
      'aria-current',
      'page',
    );

    await chip(page, fa.list.colour, 'سبز').click();
    await expect(count).toHaveText('۵ کیف');
    await chip(page, fa.list.colour, 'سرمه‌ای').click();
    await expect(count).toHaveText('۸ کیف');
    // In the catalog's order, whichever was chosen first.
    const both = { group: named.group('shoulder'), colours: ['green', 'navy'] };
    await expect(page).toHaveURL(links.bags('fa', both));
    await expect(cards(page)).toHaveCount(8);

    // Chosen again, a colour is taken off.
    await chip(page, fa.list.colour, 'سبز').click();
    await expect(count).toHaveText('۳ کیف');
    await page.goBack();
    await expect(page).toHaveURL(links.bags('fa', both));
    await expect(count).toHaveText('۸ کیف');
  });
});

test('another group keeps only the colours it is made in, so no choice offered is empty', async ({ page }) => {
  desktopOnly();
  const chosen = { group: named.group('shoulder'), colours: ['green', 'navy'] };
  await onPage(page, links.bags('fa', chosen), { status: 200, heading: 'کیف دوشی' }, async () => {
    // No hand bag is green.
    await chip(page, fa.list.groups, 'کیف دستی').click();
    await expect(page).toHaveURL(links.bags('fa', { group: named.group('hand'), colours: ['navy'] }));
    await expect(chip(page, fa.list.colour, 'سبز')).toHaveCount(0);
    await expect(cards(page)).toHaveCount(2);
  });
});

test('the workshop’s prints narrow the list, several at once, and are named on no card', async ({ page }) => {
  desktopOnly();
  const [leopard, floral] = [named.print('leopard'), named.print('floral')];
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    const count = main(page).getByRole('status');
    const top = async () => (await cards(page).first().boundingBox())!.y + (await page.evaluate(() => window.scrollY));
    const before = await top();
    await chip(page, fa.list.groups, 'کیف دستی').click();
    await expect(main(page).getByRole('link', { name: fa.list.clear })).toBeVisible();
    // The way to clear stands at the end of the last row, so the first choice moves no bag.
    expect(await top()).toBe(before);
    await main(page).getByRole('link', { name: fa.list.clear }).click();
    await expect(page).toHaveURL('/fa/bags');

    await chip(page, fa.list.print, 'پلنگی').click();
    await expect(page).toHaveURL(links.bags('fa', { prints: [leopard] }));
    await expect(count).toHaveText('۵ کیف');
    await expect(chip(page, fa.list.print, 'پلنگی')).toBeFocused();
    await expect(chip(page, fa.list.print, 'پلنگی')).toHaveAttribute('aria-current', 'true');
    // All five are brown, so there is no colour to choose; a bag of either print is found, and then there is.
    await expect(main(page).getByRole('group', { name: fa.list.colour })).toHaveCount(0);
    await chip(page, fa.list.print, 'گل‌دار').click();
    await expect(page).toHaveURL(links.bags('fa', { prints: [leopard, floral] }));
    await expect(count).toHaveText('۷ کیف');
    await chip(page, fa.list.colour, 'سبز').click();
    await expect(count).toHaveText('۲ کیف');
    // The green ones are the floral ones: with that print goes its colour, never an empty list.
    await chip(page, fa.list.print, 'گل‌دار').click();
    await expect(page).toHaveURL(links.bags('fa', { prints: [leopard] }));
    await expect(count).toHaveText('۵ کیف');
    await expect(cards(page).filter({ hasText: 'پلنگی' })).toHaveCount(0);

    // Another group keeps a print its bags have, and the choice is taken off at once.
    await chip(page, fa.list.groups, 'کیف دستی').click();
    await expect(page).toHaveURL(links.bags('fa', { group: named.group('hand'), prints: [leopard] }));
    await expect(chip(page, fa.list.print, 'گل‌دار')).toHaveCount(0);
    await cards(page).getByRole('link').click();
    await expect(page.getByRole('heading', { level: 1, name: 'هگمتانه جیر قهوه‌ای' })).toBeVisible();
    await expect(main(page).getByText('پلنگی')).toHaveCount(0);
    await page.goBack();
    await main(page).getByRole('link', { name: fa.list.clear }).click();
    await expect(page).toHaveURL('/fa/bags');
    await expect(count).toHaveText('۴۵ کیف');
  });
});

test('an address with a choice that has no bag says so and clears it', async ({ page }) => {
  phoneOnly();
  const none = { group: named.group('hand'), colours: ['green'] };
  await onPage(page, links.bags('fa', none), { status: 200, heading: 'کیف دستی' }, async () => {
    await expect(main(page).getByText(fa.list.none)).toBeVisible();
    await main(page).getByRole('link', { name: fa.list.clear }).click();
    await expect(page).toHaveURL('/fa/bags');
    await expect(main(page).getByRole('status')).toHaveText('۴۵ کیف');
  });
});

test('what the store does not have is left out of an address, and a page past the last is the last', async ({
  page,
}) => {
  phoneOnly();
  const path = '/fa/bags?group=gone-99&print=gone,x-99&colour=%3Cscript%3E,x&page=99&other=1';
  await onPage(page, path, { status: 200, heading: fa.shell.all }, async () => {
    await expect(main(page).getByRole('status')).toHaveText('۴۵ کیف');
    await expect(main(page).getByText('صفحهٔ ۲ از ۲')).toBeVisible();
  });
});

test('a long list goes on to its next page, from the top', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/en/bags', { status: 200, heading: en.shell.all }, async () => {
    await expect(cards(page)).toHaveCount(40);
    const pages = page.getByRole('navigation', { name: en.list.pages });
    await expect(pages.getByRole('link', { name: en.list.previous })).toHaveCount(0);
    await pages.getByRole('link', { name: en.list.next }).click();
    await expect(page).toHaveURL('/en/bags?page=2');
    await expect(cards(page)).toHaveCount(cardCount - 40);
    await expect(pages.getByRole('link', { name: en.list.next })).toHaveCount(0);
    await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
    await pages.getByRole('link', { name: en.list.previous }).click();
    await expect(page).toHaveURL('/en/bags');
  });
});

test('on a phone, a colour chosen far along its row is in sight when the page opens', async ({ page }) => {
  phoneOnly();
  for (const locale of ['fa', 'en'] as const) {
    const words = messagesFor(locale);
    // The last of the thirteen's order the sample has, in every language: navy.
    const path = links.bags(locale, { colours: ['navy'] });
    const navy = locale === 'fa' ? 'سرمه‌ای' : 'Navy';
    const heading = fill(words.list.colourTitle, { colour: navy });
    await onPage(page, path, { status: 200, heading }, async () => {
      await expect(chip(page, words.list.colour, navy)).toBeInViewport({ ratio: 1 });
      expect(await page.evaluate(() => window.scrollY)).toBe(0);
    });
  }
});

test('the list is put in order by price, kept as the choice goes on, and the unpriced come last', async ({ page }) => {
  desktopOnly();
  // Persian alone has prices: 38, 29, none, 19.5, 34, 29, 32, 24.5 and 124.5 million, newest first.
  /** The models in the order shown, each once: a card's text begins with its model's name. */
  const models = async () => {
    const texts = await cards(page).getByRole('link').allTextContents();
    const names = texts.map((text) => catalogs.fa.bags.find((bag) => text.trim().startsWith(bag.name.text))?.name.text);
    return [...new Set(names)];
  };
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    await expect(chip(page, fa.list.order, fa.list.newest)).toHaveAttribute('aria-current', 'true');
    await expect(cards(page).first()).toContainText('۳۸٬۰۰۰٬۰۰۰ ریال');

    await chip(page, fa.list.order, fa.list.cheap).click();
    await expect(page).toHaveURL('/fa/bags?sort=cheap');
    await expect(chip(page, fa.list.order, fa.list.cheap)).toBeFocused();
    await expect(cards(page).first()).toContainText('۱۹٬۵۰۰٬۰۰۰ ریال');
    // Of the two at 29 million, the newer first.
    expect((await models()).slice(0, 4)).toEqual(['سیمین', 'لالجین', 'گنجنامه', 'اکباتان']);

    // A group keeps the order; the filters taken off, it stays, since it hides nothing.
    await chip(page, fa.list.groups, 'کیف دوشی').click();
    await expect(page).toHaveURL(links.bags('fa', { group: named.group('shoulder'), sort: 'cheap' }));
    await expect(cards(page)).toHaveCount(22);
    await main(page).getByRole('link', { name: fa.list.clear }).click();
    await expect(page).toHaveURL('/fa/bags?sort=cheap');

    await chip(page, fa.list.order, fa.list.dear).click();
    await expect(cards(page).first()).toContainText('۱۲۴٬۵۰۰٬۰۰۰ ریال');
    // The one with no price is last either way, and says to ask.
    await main(page).getByRole('link', { name: fa.list.next }).click();
    await expect(page).toHaveURL('/fa/bags?sort=dear&page=2');
    await expect(cards(page).last()).toContainText(fa.price.ask);

    await chip(page, fa.list.order, fa.list.newest).click();
    await expect(page).toHaveURL('/fa/bags');
  });
  // No price is sent for Arabic or English, so nothing is said of prices and there is nothing to order.
  await onPage(page, '/en/bags?sort=cheap', { status: 200, heading: en.shell.all }, async () => {
    await expect(main(page).getByRole('group', { name: en.list.order })).toHaveCount(0);
    await expect(main(page).getByText(en.price.ask)).toHaveCount(0);
    await expect(cards(page).first()).toContainText('Alvand');
  });
});

test('on a phone whose font comes late, the chosen one is still brought whole into sight', async ({ page }) => {
  phoneOnly();
  await page.route(/\.woff2/, async (route) => {
    await new Promise((resolve) => setTimeout(resolve, 1000));
    await route.continue();
  });
  const path = links.bags('fa', { group: named.group('shoulder') });
  await onPage(page, path, { status: 200, heading: 'کیف دوشی' }, async () => {
    // In the middle of its row, as with the font there from the start.
    const middle = async (of: ReturnType<Page['locator']>) => {
      const box = (await of.boundingBox())!;
      return box.x + box.width / 2;
    };
    const chosen = chip(page, fa.list.groups, 'کیف دوشی');
    await expect(chosen).toBeInViewport({ ratio: 1 });
    const row = main(page).getByRole('group', { name: fa.list.groups });
    await expect.poll(async () => Math.abs((await middle(chosen)) - (await middle(row)))).toBeLessThan(2);
  });
});

test('a card is one stop of the keyboard, and opens its own bag of the model', async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    const first = cards(page).nth(0).getByRole('link');
    await expect(first).toHaveAccessibleName('الوند کتان طوسی');
    await first.focus();
    await page.keyboard.press('Tab');
    await expect(cards(page).nth(1).getByRole('link')).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL('/fa/bags/109?p=2');
    await waitUntilDrawn(page, 'الوند کتان کرم');
  });
});

test('the list whose catalog cannot be read is the error page, answered 500', async ({ page }) => {
  phoneOnly();
  await onPage(page, `${storeApiDown}/fa/bags`, { status: 500, heading: fa.error.title }, () => Promise.resolve());
});

test.describe('what the server sends, before any script', () => {
  test.use({ javaScriptEnabled: false });

  test('is the whole list, its filters as links, its title and its addresses for search engines', async ({ page }) => {
    phoneOnly();
    const group = named.group('shoulder');
    await page.goto(links.bags('en', { group, colours: ['navy'] }));
    await expect(cards(page)).toHaveCount(3);
    await expect(page).toHaveTitle('Shoulder bags | Yalfan');
    await expect(page.locator('meta[name=description]')).toHaveAttribute('content', /^Shoulder bags from Yalfan/);
    // A choice of colours is its group's list again, for a search engine.
    const address = (locale: string) => `https://yalfan.ir/${locale}/bags?group=${group}`;
    await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', address('en'));
    for (const locale of locales) {
      await expect(page.locator(`link[rel=alternate][hreflang=${locale}]`)).toHaveAttribute('href', address(locale));
    }
    await expect(page.locator('link[rel=alternate][hreflang=x-default]')).toHaveAttribute('href', address('fa'));
    // No link that keeps a colour is for a search engine to follow, a group's included.
    await expect(chip(page, en.list.colour, 'Green')).toHaveAttribute('rel', 'nofollow');
    await expect(chip(page, en.list.groups, 'Handbags')).toHaveAttribute('rel', 'nofollow');
    await expect(chip(page, en.list.colour, 'Navy')).not.toHaveAttribute('rel');
    await chip(page, en.list.colour, 'Navy').click();
    await expect(page).toHaveURL(links.bags('en', { group }));
    await expect(cards(page)).toHaveCount(22);
    await expect(chip(page, en.list.groups, 'Handbags')).not.toHaveAttribute('rel');
  });

  test('opens a group and a print by their numbers, whatever word an older address has for them', async ({ page }) => {
    desktopOnly();
    // As the developer writes them, not as `links` does: what a buyer sees and sends (ADR 0090).
    await page.goto('/fa/bags?group=shoulder-bags-2');
    await expect(cards(page)).toHaveCount(22);
    const list = 'https://yalfan.ir/fa/bags?group=shoulder-bags-2';
    const canonical = page.locator('link[rel=canonical]');
    await expect(canonical).toHaveAttribute('href', list);
    for (const old of ['satchels-2', '2']) {
      await page.goto(`/fa/bags?group=${old}`);
      await expect(page).toHaveTitle('کیف دوشی | یلفان');
      await expect(canonical).toHaveAttribute('href', list);
      // The header knows the group that is open, and every link of the page has its word of today.
      const header = page.getByRole('banner').getByRole('navigation').getByRole('link', { name: 'کیف دوشی' });
      await expect(header).toHaveAttribute('aria-current', 'page');
      await expect(chip(page, fa.list.colour, 'سبز')).toHaveAttribute(
        'href',
        '/fa/bags?group=shoulder-bags-2&colour=green',
      );
    }
    await page.goto('/ar/bags?print=tiger-2');
    await expect(canonical).toHaveAttribute('href', 'https://yalfan.ir/ar/bags?print=leopard-2');
    // One with no English name has its number alone.
    await page.goto('/en/bags');
    await expect(chip(page, en.list.groups, 'کوله‌پشتی')).toHaveAttribute('href', '/en/bags?group=3');
  });

  test('has an id in no link of its pages', async ({ page }) => {
    desktopOnly();
    for (const path of ['/fa', links.bags('fa', { group: named.group('shoulder') }), links.bag('fa', 109, 5)]) {
      await page.goto(path);
      const addresses = await page
        .locator('a[href]')
        .evaluateAll((all) => all.map((link) => link.getAttribute('href')));
      expect(addresses.length).toBeGreaterThan(10);
      expect(addresses.filter((address) => /[0-9a-f]{8}-[0-9a-f]{4}-/.test(address ?? ''))).toEqual([]);
    }
  });

  test('narrows by print with its links, and one print’s list is a page of its own to a search engine', async ({
    page,
  }) => {
    desktopOnly();
    await page.goto('/en/bags');
    // A print the workshop has not named in English shows in Persian, marked as such.
    await expect(chip(page, en.list.print, 'بته‌جقه').locator('[lang=fa]')).toHaveCount(1);
    await expect(chip(page, en.list.print, 'Leopard')).not.toHaveAttribute('rel');
    await chip(page, en.list.print, 'Leopard').click();
    await expect(page).toHaveURL(links.bags('en', { prints: [named.print('leopard')] }));
    await expect(cards(page)).toHaveCount(5);
    await expect(main(page).getByRole('heading', { level: 1 })).toHaveText('Leopard bags');
    await expect(page).toHaveTitle('Leopard bags | Yalfan');
    await expect(page.locator('meta[name=description]')).toHaveAttribute('content', /^Leopard bags from Yalfan/);
    const address = (locale: string) => `https://yalfan.ir/${locale}/bags?print=${named.print('leopard')}`;
    await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', address('en'));
    await expect(page.locator('link[rel=alternate][hreflang=fa]')).toHaveAttribute('href', address('fa'));
    // A second choice beside it is the same bags again.
    await expect(chip(page, en.list.groups, 'Handbags')).toHaveAttribute('rel', 'nofollow');
    await expect(chip(page, en.list.print, 'Kilim')).toHaveAttribute('rel', 'nofollow');
    // The same choice in another language.
    const persian = page.getByRole('banner').getByRole('link', { name: 'فارسی' });
    await expect(persian).not.toHaveAttribute('rel');
    await persian.click();
    await expect(page).toHaveURL(links.bags('fa', { prints: [named.print('leopard')] }));
    await expect(cards(page)).toHaveCount(5);
    // Two of them, in one value of the address.
    await chip(page, fa.list.print, 'گلیم').click();
    await expect(page.getByRole('banner').getByRole('link', { name: 'English' })).toHaveAttribute('rel', 'nofollow');
    await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', 'https://yalfan.ir/fa/bags');
    await expect(page).toHaveTitle('همهٔ کیف‌ها | یلفان');
  });

  test('is of one colour by its name, a page of its own when it has a row of bags', async ({ page }) => {
    phoneOnly();
    await page.goto(links.bags('fa', { colours: ['navy'] }));
    await expect(page).toHaveTitle('کیف سرمه‌ای | یلفان');
    await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', 'https://yalfan.ir/fa/bags?colour=navy');
    // Two bags alone: its title still, and every bag's list to a search engine.
    await page.goto(links.bags('fa', { prints: [named.print('floral')] }));
    await expect(cards(page)).toHaveCount(2);
    await expect(page).toHaveTitle('کیف گل‌دار | یلفان');
    await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', 'https://yalfan.ir/fa/bags');
  });

  test('orders the list by its links, and points a search engine at the list itself', async ({ page }) => {
    desktopOnly();
    await page.goto('/fa/bags');
    await expect(chip(page, fa.list.order, fa.list.dear)).toHaveAttribute('rel', 'nofollow');
    await chip(page, fa.list.order, fa.list.dear).click();
    await expect(page).toHaveURL('/fa/bags?sort=dear');
    await expect(cards(page).first()).toContainText('۱۲۴٬۵۰۰٬۰۰۰ ریال');
    await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', 'https://yalfan.ir/fa/bags');
    // The same list in another language too, whose address keeps the order.
    const english = page.getByRole('banner').getByRole('link', { name: 'English' });
    await expect(english).toHaveAttribute('href', '/en/bags?sort=dear');
    await expect(english).toHaveAttribute('rel', 'nofollow');
    await expect(chip(page, fa.list.order, fa.list.newest)).not.toHaveAttribute('rel');
  });

  test('numbers its further pages, each an address of its own', async ({ page }) => {
    phoneOnly();
    await page.goto('/fa/bags?page=2');
    await expect(page).toHaveTitle('همهٔ کیف‌ها، صفحهٔ ۲ | یلفان');
    await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', 'https://yalfan.ir/fa/bags?page=2');
    const pages = page.getByRole('navigation', { name: fa.list.pages });
    await expect(pages.getByRole('link', { name: fa.list.previous })).not.toHaveAttribute('rel');
  });
});

test('the sitemap lists every page, one print’s and one colour’s list with bags enough, in every language', async ({
  request,
}) => {
  phoneOnly();
  const sitemap = await (await request.get('/sitemap.xml')).text();
  const listed = [...sitemap.matchAll(/<loc>([^<]+)<\/loc>/g)].map(([, address]) => address);
  const paths = [
    '',
    '/bags',
    ...catalogs.fa.groups.map((group) => `/bags?group=${addressOf(group)}`),
    // Floral and paisley are on two bags each.
    `/bags?print=${named.print('kilim')}`,
    `/bags?print=${named.print('leopard')}`,
    ...['grey', 'cream', 'brown', 'red', 'yellow', 'green', 'navy'].map((colour) => `/bags?colour=${colour}`),
    ...catalogs.fa.bags.map((bag) => `/bags/${bag.number}`),
    '/story',
    '/contact',
    '/terms',
    '/privacy',
  ];
  // Not in a language what has no name in it yet (ADR 0097).
  const unnamed: Record<Locale, string[]> = {
    fa: [],
    ar: ['/bags/107'],
    en: [`/bags?group=${named.group('backpack')}`, '/bags/107'],
  };
  expect(listed).toEqual(
    paths.flatMap((path) =>
      locales.filter((locale) => !unnamed[locale].includes(path)).map((locale) => `https://yalfan.ir/${locale}${path}`),
    ),
  );
  // Not a shorter one when the catalog cannot be read: a search engine asks again later.
  expect((await request.get(`${storeApiDown}/sitemap.xml`)).status()).toBe(500);
});

test('robots.txt lets every page be read and names the sitemap', async ({ request }) => {
  phoneOnly();
  const robots = await (await request.get('/robots.txt')).text();
  expect(robots).toMatch(/^User-Agent: \*$/m);
  expect(robots).toMatch(/^Sitemap: https:\/\/yalfan\.ir\/sitemap\.xml$/m);
  expect(robots).not.toMatch(/^Disallow: ./m);
});

for (const locale of locales) {
  test(`the headings, names and landmarks of the pages are in order (${locale})`, async ({ page }) => {
    const words = messagesFor(locale);
    const pages = [
      { path: `/${locale}`, heading: words.home.headline },
      { path: `/${locale}/bags`, heading: words.shell.all },
      // One print's, its name in Persian on every page.
      {
        path: links.bags(locale, { prints: [named.print('paisley')] }),
        heading: fill(words.list.printTitle, { print: 'بته‌جقه' }),
      },
      { path: links.bags(locale, { search: words.shell.search }), heading: words.shell.all },
      // One word as long as is read, wider than a phone.
      { path: links.bags(locale, { search: 'س'.repeat(longestSearch) }), heading: words.shell.all },
      // A bag with patterns and sizes, and one with neither sizes nor names in every language.
      { path: `/${locale}/bags/109`, heading: catalogs[locale].bags[0]!.name.text },
      { path: `/${locale}/bags/107`, heading: catalogs[locale].bags[2]!.name.text },
      { path: `/${locale}/story`, heading: words.story.title },
      { path: `/${locale}/contact`, heading: words.contact.title },
      { path: `/${locale}/terms`, heading: words.terms.title },
      { path: `/${locale}/privacy`, heading: words.privacy.title },
      // The cart, with a bag in it (screens/cart.spec.ts); in Persian alone (ADR 0098).
      ...(locale === 'fa' ? [{ path: links.cart(locale), heading: cartWords.title }] : []),
    ];
    await page
      .context()
      .addCookies([{ name: cartCookie, value: '108-1_1.107-1_1', url: `http://127.0.0.1:${ports.store}` }]);
    for (const { path, heading } of pages) {
      await onPage(page, path, { status: 200, heading }, async () => {
        const found = await page.evaluate(() => {
          const named = (element: Element) =>
            (element.getAttribute('aria-label') ?? element.textContent ?? '').trim() !== '';
          const idsOf = [...document.querySelectorAll('[id]')].map((element) => element.id);
          return {
            levels: [...document.querySelectorAll('h1, h2, h3, h4, h5, h6')].map((each) => Number(each.tagName[1])),
            unnamed: [
              ...document.querySelectorAll('a, button, input:not([type=hidden]), nav, dialog, form, [role=group]'),
            ]
              // Kept from a screen reader and from the keyboard alike: the photo of a bag in the cart, whose name
              // beside it is the same link.
              .filter((element) => !(element.matches('[aria-hidden=true][tabindex="-1"]') || named(element)))
              .map((element) => element.outerHTML.slice(0, 200)),
            mains: document.querySelectorAll('main').length,
            repeatedIds: idsOf.filter((id, index) => idsOf.indexOf(id) !== index),
            sideways: document.documentElement.scrollWidth > document.documentElement.clientWidth,
          };
        });
        expect(found.levels.filter((level) => level === 1)).toHaveLength(1);
        expect(found.levels[0]).toBe(1);
        // No level is skipped on the way down.
        expect(found.levels.filter((level, index) => index > 0 && level > found.levels[index - 1]! + 1)).toEqual([]);
        expect(found.unnamed).toEqual([]);
        expect(found.mains).toBe(1);
        expect(found.repeatedIds).toEqual([]);
        expect(found.sideways, 'the page is wider than the screen').toBe(false);
      });
    }
  });
}

// The bags' photos (ADR 0068): from the store's own address, in AVIF, in the width each page shows them.
// The sample's first model, 109: its first bag has one photo, its second three (screens/sample.ts).

/** The photos in a card's frame: the main one, and the second, shown under the pointer. */
const photosOf = (page: Page, card: number) => cards(page).nth(card).locator(':scope > div:first-child img');
const fileOf = (image: ReturnType<Page['locator']>) =>
  image.evaluate((element: HTMLImageElement) => element.currentSrc.replace(/^https?:\/\/[^/]+/, ''));

test('a card shows its photo in the width its column needs, and its second under the pointer', async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    const [main, second] = [photosOf(page, 1).nth(0), photosOf(page, 1).nth(1)];
    // A quarter of 1280 pixels, so the narrowest file; the card's link names the bag, its photo nothing.
    expect(await fileOf(main)).toMatch(/^\/photos\/[0-9a-f-]{36}\/360\.avif$/);
    await expect(main).toHaveAttribute('alt', '');
    await expect(second).toHaveCSS('opacity', '0');
    expect(await fileOf(second)).toMatch(/\/360\.avif$/);

    await cards(page).nth(1).hover();
    await expect(second).toHaveCSS('opacity', '1');
    // The keyboard's focus sees what the pointer sees.
    await page.mouse.move(0, 0);
    await expect(second).toHaveCSS('opacity', '0');
    await cards(page).nth(1).getByRole('link').focus();
    await page.keyboard.press('Shift+Tab');
    await page.keyboard.press('Tab');
    await expect(second).toHaveCSS('opacity', '1');

    // One photo: nothing under the pointer. A bag has one at least, made by its first (task 11.4i).
    await expect(photosOf(page, 0)).toHaveCount(1);
  });
});

test('a phone asks for no photo it would only see under a pointer', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    expect(await fileOf(photosOf(page, 1).nth(0))).toMatch(/\/360\.avif$/);
    expect(await fileOf(photosOf(page, 1).nth(1))).toMatch(/^data:/);
  });
});

test('a bag’s page shows its own photo, named, in the width it is shown', async ({ page }) => {
  await onPage(page, links.bag('fa', 109, 2), { status: 200, heading: 'الوند کتان کرم' }, async () => {
    // The first of its three (task 11.4f).
    const photo = main(page).getByRole('img', { name: 'الوند کتان کرم، عکس ۱ از ۳' });
    // Half of 1280 pixels on a computer; the whole of 390 on a phone.
    const width = test.info().project.name === 'desktop' ? 720 : 540;
    expect(await fileOf(photo)).toMatch(new RegExp(`/${width}\\.avif$`));
  });
});
