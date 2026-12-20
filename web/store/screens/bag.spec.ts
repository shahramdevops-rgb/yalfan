import { expect, test, type Page } from '@playwright/test';
import { locales } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { links } from '../src/shell/links';
import { desktopOnly, onPage, phoneOnly, waitUntilDrawn } from './open';
import { storeApiDown } from './ports';
import { ids } from './sample';

// A bag's page (11.3b, ADR 0066): the pattern and the size are chosen by links and live in the
// address, in one number; a choice takes the place of the one before it; the code is the label's.

const fa = messagesFor('fa');
const en = messagesFor('en');

const main = (page: Page) => page.getByRole('main');
const choice = (page: Page, group: string, name: string) =>
  main(page).getByRole('group', { name: group }).getByRole('link', { name, exact: true });
const choices = (page: Page, group: string) => main(page).getByRole('group', { name: group }).getByRole('link');
const heading = (page: Page, name: string) => page.getByRole('heading', { level: 1, name, exact: true });

test('a pattern and a size are chosen in place, and Back returns to the list, not to each one tried', async ({
  page,
}) => {
  desktopOnly();
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    await main(page).getByRole('link', { name: 'الوند کتان کرم' }).click();
    await waitUntilDrawn(page, 'الوند کتان کرم');
    const code = main(page).getByRole('status');
    await expect(code).toHaveText('کد کیف: ۱۰۹-۲');
    await expect(choices(page, fa.bag.pattern)).toHaveCount(6);
    await expect(choice(page, fa.bag.pattern, 'کتان کرم')).toHaveAttribute('aria-current', 'true');
    await expect(choice(page, fa.bag.size, 'کوچک')).toHaveAttribute('aria-current', 'true');

    // The page stays where it is, and the focus on the choice, so the keyboard goes on from it.
    await page.evaluate(() => window.scrollTo(0, 120));
    await choice(page, fa.bag.size, 'بزرگ').click();
    await expect(page).toHaveURL(links.bag('fa', 109, 8));
    await expect(code).toHaveText('کد کیف: ۱۰۹-۸');
    await expect(choice(page, fa.bag.size, 'بزرگ')).toBeFocused();

    // Another pattern keeps the size.
    await choice(page, fa.bag.pattern, 'کتان سرمه‌ای').click();
    await expect(page).toHaveURL(links.bag('fa', 109, 10));
    await expect(heading(page, 'الوند کتان سرمه‌ای')).toBeVisible();
    await expect(page).toHaveTitle('الوند کتان سرمه‌ای | یلفان');
    await expect(choice(page, fa.bag.pattern, 'کتان سرمه‌ای')).toBeFocused();
    await expect(choice(page, fa.bag.size, 'بزرگ')).toHaveAttribute('aria-current', 'true');
    expect(await page.evaluate(() => window.scrollY)).toBe(120);

    await page.goBack();
    await expect(page).toHaveURL('/fa/bags');
    await waitUntilDrawn(page, fa.shell.all);
  });
});

test('a size the pattern is not made in is not offered, and one left is said in words', async ({ page }) => {
  phoneOnly();
  await onPage(page, links.bag('fa', 109, 8), { status: 200, heading: 'الوند کتان کرم' }, async () => {
    // Made small only: the large one chosen gives way.
    await choice(page, fa.bag.pattern, 'گلیم آجری').click();
    await expect(heading(page, 'الوند گلیم آجری')).toBeVisible();
    await expect(page).toHaveURL(links.bag('fa', 109, 5));
    await expect(choices(page, fa.bag.size)).toHaveCount(0);
    await expect(main(page).getByText('اندازه: کوچک')).toBeVisible();

    // Made large only, its own number that of a small bag no longer shown.
    await page.goto(links.bag('fa', 109, 6));
    await waitUntilDrawn(page, 'الوند گلیم خردلی');
    await expect(main(page).getByText('اندازه: بزرگ')).toBeVisible();
    await expect(main(page).getByRole('status')).toHaveText('کد کیف: ۱۰۹-۱۲');
  });
});

test('the code reads as on the label in every language', async ({ page }) => {
  phoneOnly();
  const codes = { fa: '۱۰۹-۸', ar: '١٠٩-٨', en: '109-8' };
  for (const locale of locales) {
    await page.goto(links.bag(locale, 109, 8));
    const code = main(page).getByRole('status').locator('bdo');
    await expect(code).toHaveText(codes[locale]);
    // Each character after the one before it, left to right, Arabic's digits too.
    const places = await code.evaluate((element) => {
      const text = element.firstChild!;
      return [...text.textContent!].map((_, index) => {
        const range = document.createRange();
        range.setStart(text, index);
        range.setEnd(text, index + 1);
        return range.getBoundingClientRect().left;
      });
    });
    expect(places).toEqual([...places].sort((a, b) => a - b));
  }
});

test('the way back, and the bags beside it', async ({ page }) => {
  phoneOnly();
  await onPage(page, '/en/bags/108', { status: 200, heading: 'Ganjnameh Green suede' }, async () => {
    const path = main(page).getByRole('navigation', { name: en.bag.path });
    await expect(path.getByRole('link', { name: en.shell.all })).toHaveAttribute('href', '/en/bags');
    await expect(path.getByRole('link', { name: 'Shoulder bags' })).toHaveAttribute(
      'href',
      links.bags('en', { group: ids.group('shoulder') }),
    );
    // One per model, the rest of its group first.
    const beside = main(page).getByRole('region', { name: en.bag.more }).getByRole('link');
    await expect(beside).toHaveText([/^Simin/, /^Ekbatan/, /^Lalejin/, /^کولهٔ/]);
    await beside.first().click();
    await waitUntilDrawn(page, 'Simin Navy linen');
    await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
  });
});

test('a number the store has no model for is not found, and asks nothing of the API', async ({ page }) => {
  phoneOnly();
  for (const number of ['999', '0109', 'abc', '109.0', '%D8%B1', '-1', '99999999999999999999']) {
    await onPage(page, `/fa/bags/${number}`, { status: 404, heading: fa.notFound.title }, () => Promise.resolve());
  }
});

test('a pattern the model has not opens its first', async ({ page }) => {
  phoneOnly();
  const path = '/fa/bags/109?p=%3Cscript%3E';
  await onPage(page, path, { status: 200, heading: 'الوند کتان طوسی' }, async () => {
    await expect(main(page).getByRole('status')).toHaveText('کد کیف: ۱۰۹-۱');
  });
});

test('a bag that cannot be read is the error page, answered 500', async ({ page }) => {
  phoneOnly();
  const path = `${storeApiDown}/fa/bags/109`;
  await onPage(page, path, { status: 500, heading: fa.error.title }, () => Promise.resolve());
});

test.describe('what the server sends, before any script', () => {
  test.use({ javaScriptEnabled: false });

  test('is the whole page, its choices as links, and one address per model for search engines', async ({ page }) => {
    phoneOnly();
    await page.goto(links.bag('en', 109, 8));
    await expect(page).toHaveTitle('Alvand Cream linen | Yalfan');
    await expect(page.locator('meta[name=description]')).toHaveAttribute('content', /^A roomy everyday tote\./);
    await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', 'https://yalfan.ir/en/bags/109');
    for (const locale of locales) {
      await expect(page.locator(`link[rel=alternate][hreflang=${locale}]`)).toHaveAttribute(
        'href',
        `https://yalfan.ir/${locale}/bags/109`,
      );
    }
    await choice(page, en.bag.size, 'Small').click();
    await expect(page).toHaveURL(links.bag('en', 109, 2));
    await expect(main(page).getByRole('status')).toHaveText('Bag code: 109-2');

    // The model's own address is named for the model.
    await page.goto('/en/bags/109');
    await expect(page).toHaveTitle('Alvand, fabric bag | Yalfan');
    // Its Persian words are not a description of an English page.
    await page.goto('/en/bags/107');
    await expect(page.locator('meta[name=description]')).toHaveAttribute('content', /a fabric bag, sewn in/);
  });
});
