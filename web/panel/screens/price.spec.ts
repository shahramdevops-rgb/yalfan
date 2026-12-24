import { expect, test, type Page } from '@playwright/test';
import { formatRial } from '@yalfan/shared/format/money';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of a model's price in the store (ADR 0079): opened by a tap on the price itself, sent
// with the price the page was opened on, a mistyped one warned of, emptied to take it off, and refused
// when someone changed it meanwhile, with what was typed still there.

const { model } = sample;
const address = `/models/${model.id}`;
const price = model.price!;

const line = (page: Page) => page.getByRole('button', { name: new RegExp(t('price.change', { name: model.name })) });
const form = (page: Page) => page.getByRole('form', { name: t('price.form.title', { name: model.name }) });
const amount = (page: Page) => form(page).getByLabel(new RegExp(`^${t('price.form.amount')} `));
const save = (page: Page) => form(page).getByRole('button', { name: t('price.form.save') });

/** The prices sent, in turn. */
function recordPrices(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().endsWith(`${model.id}/price`)) {
      sent.push(request.postDataJSON());
    }
  });
  return sent;
}

test('a price is opened by a tap on it, put right and saved', async ({ page }) => {
  const sent = recordPrices(page);
  await onPage(page, address, model.name, async () => {
    await expect(line(page)).toContainText(formatRial(price));
    await line(page).click();
    // It opens on the price as it is, ready to be put right.
    await expect(amount(page)).toBeFocused();
    await expect(amount(page)).toHaveValue('۳۸٬۰۰۰٬۰۰۰');

    await amount(page).fill('42000000');
    // Enter goes to the button, and pressed there saves (ADR 0031).
    await page.keyboard.press('Enter');
    await expect(save(page)).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(form(page)).toHaveCount(0);
    await expect(line(page)).toContainText(formatRial(42_000_000));
    await expect(line(page)).toBeFocused();
    expect(sent).toEqual([{ amount: 42_000_000, shown: price }]);

    // The same price again sends nothing, and Escape takes nothing with it.
    await line(page).click();
    await save(page).click();
    await expect(form(page)).toHaveCount(0);
    await line(page).click();
    await amount(page).fill('1');
    await page.keyboard.press('Escape');
    await expect(form(page)).toHaveCount(0);
    await expect(line(page)).toContainText(formatRial(42_000_000));
    expect(sent).toHaveLength(1);
  });
});

test('a zero too many is warned of, and a price of nothing is not sent', async ({ page }) => {
  const sent = recordPrices(page);
  await onPage(page, address, model.name, async () => {
    await line(page).click();
    await amount(page).fill(String(price * 10));
    const higher = t('rates.form.muchHigher', { rate: t('price.form.today') });
    await expect(form(page).getByText(higher)).toBeVisible();
    await amount(page).fill('0');
    await save(page).click();
    await expect(form(page).getByText(t('price.form.zero'))).toBeVisible();
    await expect(amount(page)).toBeFocused();
    expect(sent).toEqual([]);
  });
});

test('emptied, the price is taken off, and the page says what the store writes in its place', async ({ page }) => {
  const sent = recordPrices(page);
  await onPage(page, address, model.name, async () => {
    await line(page).click();
    await amount(page).fill('');
    // The button says what it does now.
    await expect(save(page)).toHaveCount(0);
    await form(page)
      .getByRole('button', { name: t('price.form.remove') })
      .click();
    await expect(line(page)).toContainText(t('price.none'));
    await expect(line(page)).toContainText(t('price.noneTap'));
    expect(sent).toEqual([{ amount: null, shown: price }]);
  });
});

test('a price changed meanwhile is refused and shown, and saved again only when asked again', async ({ page }) => {
  const sent = recordPrices(page);
  await onPage(page, address, model.name, async () => {
    await line(page).click();
    await amount(page).fill('42000000');

    // Someone else's price came between the page and this save.
    const theirs = 40_000_000;
    await page.route(`**/products/${model.id}`, (route) => route.fulfill({ json: { ...model, price: theirs } }));
    await page.route('**/price', (route) => route.fulfill({ status: 409, json: { code: 'catalog.price_changed' } }));
    await save(page).click();
    await expect(form(page).getByText(errorMessage('catalog.price_changed'))).toBeVisible();
    await expect(line(page)).toContainText(formatRial(theirs));
    await expect(amount(page)).toHaveValue('۴۲٬۰۰۰٬۰۰۰');

    await page.unroute('**/price');
    await page.unroute(`**/products/${model.id}`);
    await save(page).click();
    await expect(form(page)).toHaveCount(0);
    await expect(line(page)).toContainText(formatRial(42_000_000));
    expect(sent).toEqual([
      { amount: 42_000_000, shown: price },
      { amount: 42_000_000, shown: theirs },
    ]);
  });
});

test('the price typed is sent though the form was opened on it, once another has come up meanwhile', async ({
  page,
}) => {
  const sent = recordPrices(page);
  await onPage(page, address, model.name, async () => {
    await line(page).click();
    // Another person's price arrives with the answer to a change made elsewhere on the page.
    const theirs = 40_000_000;
    await page.route('**/hide-from-store', (route) =>
      route.fulfill({ json: { ...model, isInStore: false, price: theirs } }),
    );
    await page.getByRole('switch', { name: t('store.shownLabel', { name: model.name }) }).click();
    await expect(line(page)).toContainText(formatRial(theirs));

    await page.route('**/price', (route) => route.fulfill({ status: 409, json: { code: 'catalog.price_changed' } }));
    await save(page).click();
    await expect(form(page).getByText(errorMessage('catalog.price_changed'))).toBeVisible();
    expect(sent).toEqual([{ amount: price, shown: price }]);
  });
});

test('the form looks as it should', async ({ page }) => {
  await onPage(page, address, model.name, async () => {
    await line(page).click();
    await expect(amount(page)).toBeFocused();
    await expect(form(page)).toHaveScreenshot('price-form.png');
  });
});
