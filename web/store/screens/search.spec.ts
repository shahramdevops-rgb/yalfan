import { expect, test, type Page } from '@playwright/test';
import { locales } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { links } from '../src/shell/links';
import { desktopOnly, onPage, phoneOnly } from './open';
import { storeApiDown } from './ports';
import { named } from './sample';

// The search (11.3d, ADR 0065): the header's field on a computer, a sheet on a phone, and what it finds
// in the list, kept in the address beside the filters. What finds what is src/catalog/search.test.ts's.

const fa = messagesFor('fa');

const main = (page: Page) => page.getByRole('main');
const count = (page: Page) => main(page).getByRole('status');
const cards = (page: Page) => main(page).locator('ul.bag-grid > li');
const chip = (page: Page, group: string, name: string) =>
  main(page).getByRole('group', { name: group }).getByRole('link', { name, exact: true });
/** The header's field, or the sheet's while it is open: a hidden one has no role. */
const field = (page: Page) => page.getByRole('searchbox', { name: fa.shell.search });
const sheetOf = (page: Page) => ({
  button: page.getByRole('banner').getByRole('button', { name: fa.shell.search }),
  sheet: page.getByRole('dialog', { name: fa.shell.search }),
});

test('a search from any page opens the bags it finds, the same from an Arabic keyboard', async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    const names: string[][] = [];
    // The Persian kaf, then the Arabic one.
    for (const typed of ['کوله', 'كوله']) {
      await field(page).fill(typed);
      await field(page).press('Enter');
      await expect(page).toHaveURL(links.bags('fa', { search: typed }));
      await expect(count(page)).toHaveText('۸ کیف');
      names.push(await cards(page).getByRole('link').allInnerTexts());
      // What was searched for, as it was typed, under the title and in the field, which keeps the focus.
      await expect(main(page).locator('bdi')).toHaveText(typed);
      await expect(field(page)).toBeFocused();
      await expect(page).toHaveTitle(`جست‌وجوی «${typed}» | یلفان`);
    }
    expect(names[1]).toEqual(names[0]);

    // Back: the field shows what its page was searched for, and nothing on the first page.
    await page.goBack();
    await expect(field(page)).toHaveValue('کوله');
    await page.goBack();
    await expect(page).toHaveURL('/fa');
    await expect(field(page)).toHaveValue('');
  });
});

test('the filters narrow what a search found, and a new search looks among every bag again', async ({ page }) => {
  desktopOnly();
  const search = 'سبز';
  await onPage(page, links.bags('fa', { search }), { status: 200, heading: fa.shell.all }, async () => {
    await expect(count(page)).toHaveText('۶ کیف');
    // No hand bag is green, so that group is not offered.
    await expect(chip(page, fa.list.groups, 'کیف دستی')).toHaveCount(0);
    await chip(page, fa.list.groups, 'کیف دوشی').click();
    await expect(page).toHaveURL(links.bags('fa', { search, group: named.group('shoulder') }));
    await expect(count(page)).toHaveText('۵ کیف');
    await expect(field(page)).toHaveValue(search);

    // The sign in the field searches as Enter does.
    await field(page).fill('کوله');
    await page.getByRole('banner').getByRole('button', { name: fa.shell.search }).click();
    await expect(page).toHaveURL(links.bags('fa', { search: 'کوله' }));
    await chip(page, fa.list.colour, 'سرمه‌ای').click();
    await expect(count(page)).toHaveText('۳ کیف');
    const navy = { colours: ['navy'] };
    await expect(page).toHaveURL(links.bags('fa', { search: 'کوله', ...navy }));

    // Taken off, the search leaves the colour and empties the field.
    await main(page).getByRole('link', { name: fa.list.clearSearch, exact: true }).click();
    await expect(page).toHaveURL(links.bags('fa', navy));
    await expect(field(page)).toHaveValue('');
    await expect(main(page).locator('bdi')).toHaveCount(0);
  });
});

test('a print is found by its name in any of the languages, beside the bags’ own names', async ({ page }) => {
  desktopOnly();
  await onPage(page, links.bags('fa', { search: 'پلنگی' }), { status: 200, heading: fa.shell.all }, async () => {
    await expect(count(page)).toHaveText('۵ کیف');
    // Every bag found has it, so there is no print to choose.
    await expect(main(page).getByRole('group', { name: fa.list.print })).toHaveCount(0);
    for (const [typed, found] of [
      ['leopard', '۵ کیف'],
      ['کوله پلنگی', '۱ کیف'],
      ['طرح گلدار', '۲ کیف'],
    ] as const) {
      await field(page).fill(typed);
      await field(page).press('Enter');
      await expect(page).toHaveURL(links.bags('fa', { search: typed }));
      await expect(count(page)).toHaveText(found);
    }
  });
});

test('the search stays when the language is switched, and finds the same bags', async ({ page }) => {
  desktopOnly();
  await onPage(page, links.bags('fa', { search: 'سبز' }), { status: 200, heading: fa.shell.all }, async () => {
    await page.getByRole('banner').getByRole('link', { name: 'English' }).click();
    await expect(page).toHaveURL(links.bags('en', { search: 'سبز' }));
    await expect(count(page)).toHaveText('6 bags');
  });
});

test('a search for nothing stays on the page', async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    for (const typed of ['', '  ', '؟']) {
      await field(page).fill(typed);
      await field(page).press('Enter');
      await expect(field(page)).toBeFocused();
      await expect(page).toHaveURL('/fa');
    }
  });
});

test('a search that finds nothing says so and leads to every bag', async ({ page }) => {
  phoneOnly();
  await onPage(page, links.bags('fa', { search: 'چمدان' }), { status: 200, heading: fa.shell.all }, async () => {
    await expect(main(page).getByText(fa.list.noneFound)).toBeVisible();
    await expect(main(page).getByRole('group')).toHaveCount(0);
    await main(page).getByRole('link', { name: fa.home.seeAllBags }).click();
    await expect(page).toHaveURL('/fa/bags');
    await expect(count(page)).toHaveText('۴۵ کیف');
  });
});

test('filters that leave nothing of a search are cleared without it', async ({ page }) => {
  phoneOnly();
  const none = { search: 'کوله', group: named.group('hand') };
  await onPage(page, links.bags('fa', none), { status: 200, heading: 'کیف دستی' }, async () => {
    await expect(main(page).getByText(fa.list.none)).toBeVisible();
    await main(page).getByRole('link', { name: fa.list.clear }).click();
    await expect(page).toHaveURL(links.bags('fa', { search: 'کوله' }));
    await expect(count(page)).toHaveText('۸ کیف');
  });
});

for (const locale of locales) {
  test(`search-sheet-${locale}`, async ({ page }) => {
    phoneOnly();
    const words = messagesFor(locale);
    await onPage(page, `/${locale}`, { status: 200, heading: words.home.headline }, async () => {
      await page.getByRole('banner').getByRole('button', { name: words.shell.search }).click();
      await expect(page.getByRole('dialog', { name: words.shell.search })).toBeVisible();
      await expect(page).toHaveScreenshot(`search-sheet-${locale}.png`);
    });
  });
}

test('on a phone the search is a sheet with the focus in its field, closed by searching', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    const { button, sheet } = sheetOf(page);
    await button.tap();
    await expect(sheet).toBeVisible();
    await expect(field(page)).toBeFocused();
    await page.keyboard.type('گلیم سبز');
    await page.keyboard.press('Enter');
    await expect(sheet).toBeHidden();
    await expect(page).toHaveURL(links.bags('fa', { search: 'گلیم سبز' }));
    await expect(count(page)).toHaveText('۱ کیف');

    // Opened again, it holds the search, marked, so typing replaces it.
    await button.tap();
    await expect(field(page)).toHaveValue('گلیم سبز');
    await page.keyboard.type('کتان');
    await expect(field(page)).toHaveValue('کتان');
  });
});

test('the search sheet is closed by Esc, its button and a tap outside, and the focus returns', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/fa', { status: 200, heading: fa.home.headline }, async () => {
    const { button, sheet } = sheetOf(page);
    const ways = [
      async () => {
        // With something typed too, which the browser's own Esc would empty first.
        await page.keyboard.type('کوله');
        await page.keyboard.press('Escape');
      },
      () => sheet.getByRole('button', { name: fa.shell.close }).tap(),
      // Below the sheet, which comes down from the top: the dimmed page.
      () => page.touchscreen.tap(195, 700),
    ];
    for (const close of ways) {
      await button.tap();
      await expect(sheet).toBeVisible();
      await close();
      await expect(sheet).toBeHidden();
      await expect(button).toBeFocused();
      await expect(page).toHaveURL('/fa');
    }
  });
});

test('the search of a store whose catalog cannot be read is the error page', async ({ page }) => {
  phoneOnly();
  const path = `${storeApiDown}${links.bags('fa', { search: 'کوله' })}`;
  await onPage(page, path, { status: 500, heading: fa.error.title }, () => Promise.resolve());
});

test.describe('with no script', () => {
  test.use({ javaScriptEnabled: false });

  test('the header’s field searches, and no search engine keeps what it opens', async ({ page }) => {
    desktopOnly();
    await page.goto('/fa');
    await field(page).fill('كوله سبز');
    await field(page).press('Enter');
    await expect(page).toHaveURL(/\/fa\/bags\?q=/);
    await expect(cards(page)).toHaveCount(1);
    await expect(field(page)).toHaveValue('كوله سبز');

    await expect(page.locator('meta[name=robots]')).toHaveAttribute('content', /noindex/);
    await expect(page.locator('link[rel=canonical], link[rel=alternate][hreflang]')).toHaveCount(0);
    await expect(chip(page, fa.list.groups, 'کوله‌پشتی')).toHaveAttribute('rel', 'nofollow');
    const language = (name: string) => page.getByRole('banner').getByRole('link', { name });
    await expect(language('English')).toHaveAttribute('rel', 'nofollow');
    // Without the search it is the list again, for a search engine to follow.
    await expect(main(page).getByRole('link', { name: fa.list.clearSearch, exact: true })).not.toHaveAttribute('rel');
    await main(page).getByRole('link', { name: fa.list.clearSearch, exact: true }).click();
    await expect(page).toHaveURL('/fa/bags');
    await expect(language('English')).not.toHaveAttribute('rel');
  });

  test('what an address searches for is written as text, whatever it is', async ({ page }) => {
    phoneOnly();
    const typed = '"><img src=x onerror=alert(1)>کوله';
    await page.goto(links.bags('fa', { search: typed }));
    await expect(main(page).locator('bdi')).toHaveText(typed);
    await expect(page.locator('img')).toHaveCount(0);
  });
});
