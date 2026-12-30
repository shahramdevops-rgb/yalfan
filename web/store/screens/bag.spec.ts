import { expect, test, type Page } from '@playwright/test';
import { locales } from '../src/i18n/locales';
import { messagesFor } from '../src/i18n/messages';
import { postSentence } from '../src/order/post';
import { links } from '../src/shell/links';
import { desktopOnly, onPage, phoneOnly, waitUntilDrawn } from './open';
import { storeApiDown } from './ports';
import { catalogs, named } from './sample';

// A bag's page (11.3b, ADR 0066): the bag of the model and the size are chosen by links and live in
// the address, `?p=2&s=2` (task 11.4i); a choice takes the place of the one before it; the code is the
// model's number and the bag's, the size said beside it.

const fa = messagesFor('fa');
const en = messagesFor('en');

const main = (page: Page) => page.getByRole('main');
const choice = (page: Page, group: string, name: string) =>
  main(page).getByRole('group', { name: group }).getByRole('link', { name, exact: true });
const choices = (page: Page, group: string) => main(page).getByRole('group', { name: group }).getByRole('link');
const heading = (page: Page, name: string) => page.getByRole('heading', { level: 1, name, exact: true });

test('a bag and a size are chosen in place, and Back returns to the list, not to each one tried', async ({ page }) => {
  desktopOnly();
  await onPage(page, '/fa/bags', { status: 200, heading: fa.shell.all }, async () => {
    // The card shows the model and fabric; its link's name has the colours too.
    await main(page).getByRole('link', { name: 'الوند کتان کرم' }).click();
    await waitUntilDrawn(page, 'الوند کتان کرم');
    await expect(page).toHaveURL('/fa/bags/109?p=2');
    const code = main(page).getByRole('status');
    await expect(code).toHaveText('کد کیف: ۱۰۹-۲ اندازه: کوچک');
    await expect(choices(page, fa.bag.pattern)).toHaveCount(7);
    await expect(choice(page, fa.bag.pattern, 'کتان کرم')).toHaveAttribute('aria-current', 'true');
    await expect(choice(page, fa.bag.size, 'کوچک')).toHaveAttribute('aria-current', 'true');

    // The page stays where it is, and the focus on the choice, so the keyboard goes on from it.
    await page.evaluate(() => window.scrollTo(0, 120));
    await choice(page, fa.bag.size, 'بزرگ').click();
    await expect(page).toHaveURL(links.bag('fa', 109, 2, 2));
    // The same bag, so the same code; the size beside it says which.
    await expect(code).toHaveText('کد کیف: ۱۰۹-۲ اندازه: بزرگ');
    await expect(choice(page, fa.bag.size, 'بزرگ')).toBeFocused();

    // Another bag keeps the size.
    await choice(page, fa.bag.pattern, 'کتان سرمه‌ای').click();
    await expect(page).toHaveURL(links.bag('fa', 109, 4, 2));
    await expect(code).toHaveText('کد کیف: ۱۰۹-۴ اندازه: بزرگ');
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

test('a bag is named by its fabric and every colour guessed, and two alike by their numbers too', async ({ page }) => {
  phoneOnly();
  await onPage(page, links.bag('fa', 109, 5), { status: 200, heading: 'الوند گلیم قرمز و کرم' }, async () => {
    await expect(choices(page, fa.bag.pattern)).toHaveText([
      'کتان طوسی',
      'کتان کرم',
      'کتان قرمز',
      'کتان سرمه‌ای',
      'گلیم قرمز و کرم ۵',
      'گلیم زرد و کرم',
      'گلیم قرمز و کرم ۷',
    ]);
    await expect(choice(page, fa.bag.pattern, 'گلیم قرمز و کرم ۵')).toHaveAttribute('aria-current', 'true');
    await choice(page, fa.bag.pattern, 'گلیم قرمز و کرم ۷').click();
    await expect(main(page).getByRole('status')).toHaveText('کد کیف: ۱۰۹-۷ اندازه: کوچک');
  });
  // A model of one size says it in words, and one whose fabric is not said is named by its colours.
  await onPage(page, '/en/bags/103?p=2', { status: 200, heading: 'Alisadr Red and cream' }, async () => {
    await expect(choices(page, en.bag.pattern)).toHaveText(['Yellow and cream', 'Red and cream']);
    await expect(choices(page, en.bag.size)).toHaveCount(0);
    await expect(main(page).getByRole('status')).toHaveText('Bag code: 103-2');
  });
});

test('a bag says its price in Rial, the same whichever is chosen, or to ask the workshop', async ({ page }) => {
  phoneOnly();
  await onPage(page, links.bag('fa', 109, 2), { status: 200, heading: 'الوند کتان کرم' }, async () => {
    await expect(main(page).getByText('۳۸٬۰۰۰٬۰۰۰ ریال', { exact: true }).filter({ visible: true })).toBeVisible();
    await choice(page, fa.bag.size, 'بزرگ').click();
    await expect(page).toHaveURL(links.bag('fa', 109, 2, 2));
    await expect(main(page).getByText('۳۸٬۰۰۰٬۰۰۰ ریال', { exact: true }).filter({ visible: true })).toBeVisible();
  });
  // One the workshop has not priced, and one whose price is not shown in English.
  await page.goto('/fa/bags/107');
  await expect(main(page).getByText(fa.price.ask, { exact: true }).first()).toBeVisible();
  await page.goto('/en/bags/109');
  await expect(main(page).getByText(en.price.ask, { exact: true })).toBeVisible();
  expect(await page.content()).not.toContain('38000000');
});

test('a bag says how large it is, each size its own, and nothing when nobody has measured it', async ({ page }) => {
  phoneOnly();
  const line = (measures: string) => main(page).getByText(measures, { exact: true });
  await onPage(page, links.bag('fa', 109, 2), { status: 200, heading: 'الوند کتان کرم' }, async () => {
    await expect(line('پهنا ۲۸، بلندی ۲۴، عمق ۱۰ سانتی‌متر')).toBeVisible();
    await choice(page, fa.bag.size, 'بزرگ').click();
    await expect(line('پهنا ۴۰، بلندی ۳۲، عمق ۱۲، بند ۱۱۰ سانتی‌متر')).toBeVisible();
    await expect(line('پهنا ۲۸، بلندی ۲۴، عمق ۱۰ سانتی‌متر')).toHaveCount(0);
  });
  // A model without sizes has its own, in every language.
  await page.goto('/en/bags/108');
  await expect(line('width 26, height 20, depth 8, strap 120 cm')).toBeVisible();
  await page.goto('/fa/bags/107');
  await expect(page.getByRole('heading', { level: 1, name: /^کولهٔ دانش‌آموزی/ })).toBeVisible();
  await expect(main(page).getByRole('heading', { name: fa.measures.heading })).toHaveCount(0);
});

test('washing, delivery and returns are folded, and one opened stays open when another bag is chosen', async ({
  page,
}) => {
  phoneOnly();
  const folded = (name: string) => main(page).getByRole('group').filter({ hasText: name });
  const sent = (text: string | RegExp) => main(page).getByText(text);
  await onPage(page, links.bag('fa', 109, 2), { status: 200, heading: 'الوند کتان کرم' }, async () => {
    await expect(sent(/سه روز کاری/)).toBeHidden();
    // By the keyboard, as by a tap.
    await main(page).locator('summary', { hasText: fa.notes.delivery }).focus();
    await page.keyboard.press('Enter');
    await expect(sent(/سه روز کاری/)).toBeVisible();
    await expect(sent(/ماشین لباسشویی/)).toBeHidden();
    await choice(page, fa.bag.pattern, 'کتان سرمه‌ای').click();
    await expect(page).toHaveURL(links.bag('fa', 109, 4));
    await expect(sent(/سه روز کاری/)).toBeVisible();
    // The store's own sentence of what the post costs, under the workshop's text (ADR 0100).
    await expect(sent(postSentence(catalogs.fa.post!))).toBeVisible();
    await expect(folded(fa.notes.delivery)).toHaveScreenshot('notes-open-fa.png');
  });
  // One not in English yet is in Persian, and says so to the browser; one that is stands in the page's own.
  await page.goto(links.bag('en', 109, 2));
  await main(page).locator('summary', { hasText: en.notes.returns }).click();
  await expect(sent('اگر از کیفیت کیف راضی نبودید، پسش می‌گیریم.')).toBeVisible();
  await expect(sent('اگر از کیفیت کیف راضی نبودید، پسش می‌گیریم.')).toHaveAttribute('dir', 'rtl');
  await main(page).locator('summary', { hasText: en.notes.care }).click();
  await expect(sent(/washing machine/)).toHaveAttribute('dir', 'ltr');
});

test('the code reads as on the label in every language', async ({ page }) => {
  phoneOnly();
  const codes = { fa: '۱۰۹-۲', ar: '١٠٩-٢', en: '109-2' };
  for (const locale of locales) {
    await page.goto(links.bag(locale, 109, 2, 2));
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
      links.bags('en', { group: named.group('shoulder') }),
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

test('a bag or a size the model has not opens its first', async ({ page }) => {
  phoneOnly();
  const path = '/fa/bags/109?p=%3Cscript%3E&s=9';
  await onPage(page, path, { status: 200, heading: 'الوند کتان طوسی' }, async () => {
    await expect(main(page).getByRole('status')).toHaveText('کد کیف: ۱۰۹-۱ اندازه: کوچک');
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
    await page.goto(links.bag('en', 109, 2, 2));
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
    await expect(main(page).getByRole('status')).toHaveText('Bag code: 109-2 Size: Small');

    // The model's own address is named for the model.
    await page.goto('/en/bags/109');
    await expect(page).toHaveTitle('Alvand, fabric bag | Yalfan');
    // Its Persian words are not a description of an English page.
    await page.goto('/en/bags/107');
    await expect(page.locator('meta[name=description]')).toHaveAttribute('content', /a fabric bag, sewn in/);
  });
});
