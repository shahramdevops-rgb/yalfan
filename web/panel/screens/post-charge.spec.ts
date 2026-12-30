import { expect, test, type Page } from '@playwright/test';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of what the post costs a buyer of the store (task 12.2, ADR 0100): both amounts opened by one tap and
// saved together, with the revision they were read at; the second emptied for a post that is never free; Toman typed into
// a Rial field warned of; another's change said and shown, what was typed kept.

const address = '/store';
const shown = sample.storePage.groups[0]!.name;
const change = t('postCharge.change');
const line = (page: Page) => page.getByTitle(change, { exact: true });
const form = (page: Page) => page.getByRole('form', { name: change, exact: true });
const box = (page: Page, field: 'price' | 'freeFrom') => form(page).getByLabel(t(`postCharge.${field}`));
const save = (page: Page) =>
  form(page)
    .getByRole('button', { name: t('postCharge.form.save') })
    .click();

function recordPost(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().endsWith('/store-page/post')) {
      sent.push(request.postDataJSON());
    }
  });
  return sent;
}

test('post-charge-form', async ({ page }) => {
  const sent = recordPost(page);
  await onPage(page, address, shown, async () => {
    await expect(line(page)).toContainText('۲٬۰۰۰٬۰۰۰');
    await expect(line(page)).toContainText('۶۰٬۰۰۰٬۰۰۰');

    await line(page).click();
    await expect(box(page, 'price')).toBeFocused();
    await expect(box(page, 'price')).toHaveValue('۲٬۰۰۰٬۰۰۰');
    // Toman typed by habit: a tenth of today's amount.
    await box(page, 'price').fill('250000');
    await expect(form(page).getByText(t('rates.form.muchLower', { rate: t('postCharge.form.today') }))).toBeVisible();
    await page.evaluate(() => document.fonts.ready);
    await expect(form(page)).toHaveScreenshot('post-charge-form.png');

    await box(page, 'price').fill('2500000');
    await box(page, 'freeFrom').fill('');
    await save(page);
    await expect(form(page)).toHaveCount(0);
    await expect(line(page)).toBeFocused();
    await expect(line(page)).toContainText('۲٬۵۰۰٬۰۰۰');
    await expect(line(page)).toContainText(t('postCharge.neverFree'));
    expect(sent).toEqual([{ price: 2_500_000, freeFrom: null, revision: 1 }]);

    // Nothing changed now, nothing sent.
    await line(page).click();
    await expect(box(page, 'freeFrom')).toHaveValue('');
    await save(page);
    await expect(form(page)).toHaveCount(0);
    expect(sent).toHaveLength(1);
  });
});

test('post-charge-missing', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordPost(page);
  await onPage(page, address, shown, async () => {
    // A cost is always there: emptied it is asked for, and a zero is no purchase to be free from.
    await line(page).click();
    await box(page, 'price').fill('');
    await box(page, 'freeFrom').fill('0');
    await save(page);
    await expect(form(page).getByText(t('postCharge.form.priceMissing'))).toBeVisible();
    await expect(form(page).getByText(t('postCharge.form.freeFromZero'))).toBeVisible();

    // Escape leaves both as they were.
    await page.keyboard.press('Escape');
    await expect(form(page)).toHaveCount(0);
    await expect(line(page)).toBeFocused();
    await expect(line(page)).toContainText('۲٬۰۰۰٬۰۰۰');
    expect(sent).toEqual([]);
  });
});

test('post-charge-changed-meanwhile', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const code = 'sales.post_charge_changed';
  const others = { price: 2_200_000, freeFrom: 60_000_000, revision: 2 };
  const sent = recordPost(page);
  let changed = false;
  await onPage(
    page,
    address,
    shown,
    async () => {
      await line(page).click();
      await box(page, 'price').fill('2500000');
      await save(page);
      await expect(form(page).getByText(errorMessage(code), { exact: true })).toBeVisible();
      await expect(line(page)).toContainText('۲٬۲۰۰٬۰۰۰');
      await expect(box(page, 'price')).toHaveValue('۲٬۵۰۰٬۰۰۰');

      // Saved again it is his to decide, over the other's amounts he has now seen.
      await save(page);
      await expect.poll(() => sent).toHaveLength(2);
      expect(sent[1]).toEqual({ price: 2_500_000, freeFrom: 60_000_000, revision: 2 });
    },
    async () => {
      await page.route('**/panel/store-page/post', (each) => {
        changed = true;
        return each.fulfill({ status: 409, json: { code } });
      });
      await page.route('**/panel/store-page', (each) =>
        each.fulfill({ json: changed ? { ...sample.storePage, post: others } : sample.storePage }),
      );
    },
  );
});
