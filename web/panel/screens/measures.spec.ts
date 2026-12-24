import { expect, test, type Page } from '@playwright/test';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of how large a model's bags are (ADR 0081): a line for each size, opened by a tap, its
// four boxes filled from the keyboard; a fraction refused rather than read as a larger number; a model that
// got its first size meanwhile shown with its sizes.

const { model } = sample;
const address = `/models/${model.id}`;
const [small, large] = model.sizes as [(typeof model.sizes)[0], (typeof model.sizes)[0]];

const group = (page: Page) => page.getByRole('group', { name: t('measures.label') });
const line = (page: Page, size: { name: string }) =>
  group(page).getByRole('button', { name: new RegExp(t('measures.changeSize', { size: size.name })) });
const form = (page: Page, size: { name: string }) =>
  page.getByRole('form', { name: t('measures.form.titleSize', { name: model.name, size: size.name }) });

/** The measures sent, each with the address it was sent to. */
function recordMeasures(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT' && request.url().endsWith('/measures')) {
      sent.push([new URL(request.url()).pathname.split(`${model.id}/`)[1], request.postDataJSON()]);
    }
  });
  return sent;
}

test('measures-keyboard', async ({ page }) => {
  const sent = recordMeasures(page);
  await onPage(page, address, model.name, async () => {
    await expect(line(page, small)).toContainText('پهنا ۲۸، بلندی ۴۰، عمق ۱۴، بند ۹۰ سانتی‌متر');
    await expect(line(page, large)).toContainText(t('measures.none'));

    // From box to box by Enter, one left empty, then the button: one save.
    await line(page, large).click();
    await expect(form(page, large).getByLabel(t('measures.width'))).toBeFocused();
    await page.keyboard.type('۳۶');
    await page.keyboard.press('Enter');
    await page.keyboard.type('48');
    await page.keyboard.press('Enter');
    await page.keyboard.press('Enter');
    await page.keyboard.type('95');
    await page.keyboard.press('Enter');
    await expect(form(page, large).getByRole('button', { name: t('measures.form.save') })).toBeFocused();
    await page.keyboard.press('Enter');

    await expect(form(page, large)).toHaveCount(0);
    await expect(line(page, large)).toContainText('پهنا ۳۶، بلندی ۴۸، بند ۹۵ سانتی‌متر');
    await expect(line(page, large)).toBeFocused();
    expect(sent).toEqual([[`sizes/${large.id}/measures`, { width: 36, height: 48, depth: null, strap: 95 }]]);
  });
});

test('measures-form', async ({ page }) => {
  const sent = recordMeasures(page);
  await onPage(page, address, model.name, async () => {
    await line(page, small).click();
    const boxes = form(page, small);

    // A fraction is refused at its box, not read as 125; so is a zero too many.
    await boxes.getByLabel(t('measures.depth')).fill('۱۲٫۵');
    await boxes.getByLabel(t('measures.strap')).fill('900');
    await boxes.getByRole('button', { name: t('measures.form.save') }).click();
    await expect(boxes.getByText(t('measures.form.whole'))).toBeVisible();
    await expect(boxes.getByText(errorMessage('catalog.measure_out_of_range'))).toBeVisible();
    await expect(boxes.getByLabel(t('measures.depth'))).toBeFocused();
    expect(sent).toEqual([]);
    await page.evaluate(() => document.fonts.ready);
    await expect(boxes).toHaveScreenshot('measures-form.png');

    // Escape leaves them as they were.
    await page.keyboard.press('Escape');
    await expect(boxes).toHaveCount(0);
    await expect(line(page, small)).toBeFocused();
    await expect(line(page, small)).toContainText('عمق ۱۴');

    // Nothing changed, nothing sent.
    await line(page, small).click();
    await boxes.getByRole('button', { name: t('measures.form.save') }).click();
    await expect(boxes).toHaveCount(0);
    expect(sent).toEqual([]);
  });
});

test('measures-no-sizes', async ({ page }) => {
  // A model with no sizes has one line, its own.
  const plain = sample.plainModel;
  const sent: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() === 'PUT') {
      sent.push([new URL(request.url()).pathname, request.postDataJSON()]);
    }
  });
  await onPage(page, `/models/${plain.id}`, plain.name, async () => {
    const own = group(page).getByRole('button', { name: new RegExp(t('measures.change', { name: plain.name })) });
    await expect(own).toContainText(t('measures.none'));
    await own.click();
    const boxes = page.getByRole('form', { name: t('measures.form.title', { name: plain.name }) });
    await boxes.getByLabel(t('measures.width')).fill('۴۰');
    await boxes.getByLabel(t('measures.height')).fill('۳۲');
    await boxes.getByRole('button', { name: t('measures.form.save') }).click();

    await expect(boxes).toHaveCount(0);
    await expect(own).toContainText('پهنا ۴۰، بلندی ۳۲ سانتی‌متر');
    expect(sent).toEqual([
      [`/panel/catalog/products/${plain.id}/measures`, { width: 40, height: 32, depth: null, strap: null }],
    ]);
  });
});

test('measures-outdated', async ({ page }) => {
  // The page was opened while the model had no sizes, and got them before the save.
  const plain = { ...model, sizes: [], variants: [], measures: small.measures };
  const products = `**/panel/catalog/products/${model.id}`;
  await onPage(
    page,
    address,
    model.name,
    async () => {
      const own = page.getByRole('form', { name: t('measures.form.title', { name: model.name }) });
      await group(page)
        .getByRole('button', { name: new RegExp(t('measures.change', { name: model.name })) })
        .click();
      await own.getByLabel(t('measures.width')).fill('30');
      await page.unroute(products);
      await own.getByRole('button', { name: t('measures.form.save') }).click();

      await expect(group(page).getByText(errorMessage('catalog.measures_of_each_size'))).toBeVisible();
      await expect(own).toHaveCount(0);
      await expect(line(page, small)).toBeVisible();
      await expect(line(page, large)).toBeVisible();

      // It has said what it had to once the sizes are being measured.
      await line(page, large).click();
      await expect(group(page).getByText(errorMessage('catalog.measures_of_each_size'))).toHaveCount(0);
    },
    async () => {
      await page.route(products, (route) => route.fulfill({ json: plain }));
    },
  );
});
