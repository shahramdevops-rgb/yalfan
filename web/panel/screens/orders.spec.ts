import { expect, test, type Page } from '@playwright/test';
import { modelTitle } from '../src/features/production/orderForm';
import { t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of the production orders (task 2.1b, ADR 0034): a new order from the keyboard
// alone through the shared searchable picker, the picker's own keys, a save from a stale page, and
// the switch that closes an order; the progress card's counts (task 2.8b, ADR 0042): typed by
// tapping them, never dropping the pieces typed below; and a started order's pieces read only (task
// 2.9, ADR 0003 point 11). The pieces are typed per size, or as one number for a model without sizes
// (task 2.12, ADR 0080), on order 15, not yet started. One width is enough; the names are one word
// each, which is how scripts/check.ps1 names a failed one.

test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

const sizes = sample.model.sizes;
const firstModel = modelTitle(sample.modelList[0]!);

/** The box of one of the model's sizes, named by it. */
const sizeBox = (page: Page, index: number) => page.getByRole('textbox', { name: sizes[index]!.name, exact: true });

/** The one box of a model without sizes. */
const countBox = (page: Page) => page.getByRole('textbox', { name: t('order.count'), exact: true });

/** A typed count on the progress card, read by its word and its number: «بریده ۲۵۰». */
const countButton = (page: Page, name: 'cut' | 'ready', shows: string) =>
  page.getByRole('button', { name: `${t(name === 'cut' ? 'progress.cut' : 'progress.ready')} ${shows}`, exact: true });

const countsRoute = `/panel/production/orders/${sample.order.id}/counts`;
const unstarted = sample.unstartedOrder;
const unstartedTitle = t('order.title', { number: '۱۵' });

/** The bodies of the requests sent to one route, in the order they were sent. */
function recordBodies(page: Page, method: string, path: string): unknown[] {
  const bodies: unknown[] = [];
  page.on('request', (request) => {
    if (request.method() === method && new URL(request.url()).pathname === path) {
      bodies.push(request.postDataJSON());
    }
  });
  return bodies;
}

test('order-keyboard', async ({ page }) => {
  const sent = recordBodies(page, 'POST', '/panel/production/orders');

  await onPage(page, '/orders/new', firstModel, async () => {
    // The page is for entry: the picker has the focus, its list open under it.
    const picker = page.getByRole('combobox', { name: t('order.model') });
    await expect(picker).toBeFocused();
    await page.keyboard.type('کوله');

    // Only the models in use with «کوله» in their name: the switched-off 106 is not offered.
    const options = page.getByRole('option');
    await expect(options).toHaveCount(5);
    await expect(options.first()).toHaveAttribute('aria-selected', 'true');
    await page.keyboard.press('ArrowDown');
    await expect(options.nth(1)).toHaveAttribute('aria-selected', 'true');
    await expect(picker).toHaveAttribute('aria-activedescendant', (await options.nth(1).getAttribute('id'))!);
    await page.keyboard.press('ArrowUp');
    await page.keyboard.press('Enter');

    // Picked: the model in its box, and the focus on its first size, not on «عوض کردن», where the
    // next Enter would undo the pick.
    await expect(page.getByText(firstModel, { exact: true })).toBeVisible();
    await expect(sizeBox(page, 0)).toBeFocused();
    await page.keyboard.type('150');
    await page.keyboard.press('Enter');
    await expect(sizeBox(page, 1)).toBeFocused();
    await page.keyboard.type('۱۰۰');
    await expect(page.getByText(t('order.total', { pieces: '۲۵۰' }))).toBeVisible();
    await page.keyboard.press('Enter');

    // Nothing is sent before the Enter on the button.
    await expect(page.getByRole('button', { name: t('order.open') })).toBeFocused();
    expect(sent).toEqual([]);
    await page.keyboard.press('Enter');

    await expect(page).toHaveURL(`/orders/${unstarted.id}`);
    expect(sent).toEqual([
      {
        productId: sample.model.id,
        lines: [
          { sizeId: sizes[0]!.id, quantity: 150 },
          { sizeId: sizes[1]!.id, quantity: 100 },
        ],
      },
    ]);
  });
});

test('order-plain-new', async ({ page }) => {
  const sent = recordBodies(page, 'POST', '/panel/production/orders');

  await onPage(page, '/orders/new', firstModel, async () => {
    // A model without sizes: the pick goes on to its one number, and Enter from there to the button.
    await page.keyboard.type('ساک ورزشی');
    await expect(page.getByRole('option')).toHaveCount(1);
    await page.keyboard.press('Enter');
    await expect(countBox(page)).toBeFocused();

    // Nothing typed, or 0, is refused beside the box, and nothing is sent.
    await page.getByRole('button', { name: t('order.open') }).click();
    await expect(page.getByText(t('order.piecesMissing'))).toBeVisible();
    await expect(countBox(page)).toBeFocused();
    expect(sent).toEqual([]);

    await page.keyboard.type('۳۰۰');
    await expect(page.getByText(t('order.piecesMissing'))).toHaveCount(0);
    await page.keyboard.press('Enter');
    await expect(page.getByRole('button', { name: t('order.open') })).toBeFocused();
    await page.keyboard.press('Enter');

    await expect(page).toHaveURL(`/orders/${unstarted.id}`);
    expect(sent).toEqual([{ productId: sample.plainModel.id, lines: [{ sizeId: null, quantity: 300 }] }]);
  });
});

test('order-picker', async ({ page }) => {
  const sent = recordBodies(page, 'POST', '/panel/production/orders');

  await onPage(page, '/orders/new', firstModel, async () => {
    const picker = page.getByRole('combobox', { name: t('order.model') });
    const options = page.getByRole('option');

    // Nothing found: the list says so, and Enter neither picks nor sends.
    await page.keyboard.type('ناموجود');
    await expect(page.getByText(t('order.modelNotFound', { search: 'ناموجود' }))).toBeVisible();
    await page.keyboard.press('Enter');
    await expect(picker).toBeFocused();
    expect(sent).toEqual([]);

    // Escape empties the box, and the list is whole again.
    await page.keyboard.press('Escape');
    await expect(picker).toHaveValue('');
    await expect(options.first()).toBeVisible();

    // An Enter pressed before the list has caught up with the letters picks nothing: the list on
    // screen still starts with 101, and «دوربین» finds only 120 (found by the review of 2.1b).
    await page.keyboard.type('دوربین');
    await page.keyboard.press('Enter');
    await expect(picker).toBeVisible();
    await expect(options).toHaveCount(1);
    await expect(options.first()).toContainText(modelTitle(sample.modelList[19]!));
    await page.keyboard.press('Escape');

    // A click picks as Enter does; «عوض کردن» puts the box back, empty, with the focus in it.
    await page.keyboard.type('شهری');
    await expect(options).toHaveCount(1);
    await options.first().click();
    await page.getByRole('button', { name: t('picker.change') }).click();
    await expect(picker).toBeFocused();
    await expect(picker).toHaveValue('');

    // Saving with no model says what is missing, on the picker.
    await page.getByRole('button', { name: t('order.open') }).click();
    await expect(page.getByText(t('order.modelMissing'))).toBeVisible();
    await expect(picker).toBeFocused();
    expect(sent).toEqual([]);
  });
});

test('order-stale', async ({ page }) => {
  await onPage(page, `/orders/${unstarted.id}`, unstartedTitle, async () => {
    // Someone else saved first: the save is refused, and the order as it is now has another
    // revision and another number of the first size. Routed after the sample API, so this wins.
    await page.route(`**/panel/production/orders/${unstarted.id}`, async (route) => {
      if (route.request().method() === 'PUT') {
        await route.fulfill({ status: 409, json: { code: 'production.order_changed' } });
        return;
      }

      const lines = unstarted.lines.map((line, index) => (index === 0 ? { ...line, quantity: 90 } : line));
      await route.fulfill({ json: { ...unstarted, revision: 3, lines, totalQuantity: 190 } });
    });

    const first = sizeBox(page, 0);
    await expect(first).toHaveValue('۱۵۰');
    await first.fill('120');
    await page.getByRole('button', { name: t('order.save') }).click();

    await expect(page.getByText(t('order.changedNote'))).toBeVisible();
    await expect(first).toHaveValue('۹۰');
  });
});

test('order-close', async ({ page }) => {
  const closes = recordBodies(page, 'POST', `/panel/production/orders/${sample.order.id}/close`);

  await onPage(page, `/orders/${sample.order.id}`, t('order.title', { number: '۱۴' }), async () => {
    // A switch, undone by switching back, so nothing is asked first (ADR 0030).
    const open = page.getByRole('switch', { name: t('order.openLabel', { number: '۱۴' }) });
    await expect(open).toHaveAttribute('aria-checked', 'true');
    await open.click();

    await expect(open).toHaveAttribute('aria-checked', 'false');
    await expect(page.getByText(t('order.closedNote'))).toBeVisible();
    await expect(page.getByRole('button', { name: t('order.save') })).toHaveCount(0);
    await expect(page.getByRole('table', { name: t('order.contents') })).toBeVisible();
    // The progress stays, read only: its counts are no longer typed.
    await expect(page.getByRole('table', { name: t('progress.parts') })).toBeVisible();
    await expect(countButton(page, 'cut', '۲۵۰')).toHaveCount(0);
    expect(closes).toEqual([{ revision: sample.order.revision }]);
  });
});

test('order-counts', async ({ page }) => {
  const sent = recordBodies(page, 'PUT', countsRoute);

  await onPage(page, `/orders/${sample.order.id}`, t('order.title', { number: '۱۴' }), async () => {
    // From the keyboard: Enter on the number opens its box, Enter in the box saves, and the focus is
    // on the number again.
    const cut = countButton(page, 'cut', '۲۵۰');
    await cut.focus();
    await page.keyboard.press('Enter');
    const cutBox = page.getByRole('textbox', { name: t('progress.cutField') });
    await expect(cutBox).toBeFocused();
    await expect(cutBox).toHaveValue('۲۵۰');
    await cutBox.fill('۲۶۰');
    await page.keyboard.press('Enter');
    await expect(countButton(page, 'cut', '۲۶۰')).toBeFocused();

    // Emptied, the ready count is cleared: not typed, which is not 0. Sent from the revision the
    // page's own save answered, with the cut as that save left it.
    await countButton(page, 'ready', '۱۰۰').click();
    await page.getByRole('textbox', { name: t('progress.readyField') }).fill('');
    await page.keyboard.press('Enter');
    await expect(countButton(page, 'ready', t('progress.notTyped'))).toBeFocused();

    // Escape puts the number back and sends nothing; too large a number is refused beside the box.
    await countButton(page, 'cut', '۲۶۰').click();
    await cutBox.fill('999');
    await page.keyboard.press('Escape');
    await expect(countButton(page, 'cut', '۲۶۰')).toBeFocused();
    await page.keyboard.press('Enter');
    await cutBox.fill('60000000');
    await page.keyboard.press('Enter');
    await expect(page.getByText(t('progress.tooLarge'))).toBeVisible();
    await expect(cutBox).toBeFocused();
    await expect(cutBox).toHaveAttribute('aria-invalid', 'true');

    expect(sent).toEqual([
      { revision: 2, cut: 260, ready: 100 },
      { revision: 3, cut: 260, ready: null },
    ]);
  });
});

test('order-counts-keep', async ({ page }) => {
  const counts = recordBodies(page, 'PUT', `/panel/production/orders/${unstarted.id}/counts`);
  const saves = recordBodies(page, 'PUT', `/panel/production/orders/${unstarted.id}`);

  await onPage(page, `/orders/${unstarted.id}`, unstartedTitle, async () => {
    // A size's number typed and not saved, then a count saved: the size's number stays.
    const first = sizeBox(page, 0);
    await first.fill('120');
    await countButton(page, 'cut', '۲۵۰').click();
    await page.getByRole('textbox', { name: t('progress.cutField') }).fill('260');
    await page.keyboard.press('Enter');
    await expect(countButton(page, 'cut', '۲۶۰')).toBeVisible();
    await expect(first).toHaveValue('۱۲۰');

    // A count typed, then the pieces saved straight away: leaving the box saves the count first, and
    // the pieces go from the revision it answered, not refused as a stale page.
    await countButton(page, 'ready', t('progress.notTyped')).click();
    await page.getByRole('textbox', { name: t('progress.readyField') }).fill('110');
    await page.getByRole('button', { name: t('order.save') }).click();
    await expect(page.getByText(t('order.saved', { number: '۱۵' }))).toBeVisible();
    await expect(page.getByText(t('order.changedNote'))).toHaveCount(0);

    expect(counts).toEqual([
      { revision: 2, cut: 260, ready: null },
      { revision: 3, cut: 260, ready: 110 },
    ]);
    expect(saves).toEqual([
      {
        revision: 4,
        lines: [
          { sizeId: sizes[0]!.id, quantity: 120 },
          { sizeId: sizes[1]!.id, quantity: 100 },
        ],
      },
    ]);
  });
});

test('order-counts-stale', async ({ page }) => {
  await onPage(page, `/orders/${sample.order.id}`, t('order.title', { number: '۱۴' }), async () => {
    // Someone else typed the cut count first: the save is refused, and the order as it is now shows.
    await page.route(`**${countsRoute}`, (route) =>
      route.fulfill({ status: 409, json: { code: 'production.order_changed' } }),
    );
    await page.route(`**/panel/production/orders/${sample.order.id}`, (route) =>
      route.fulfill({
        json: { ...sample.order, revision: 3, progress: { ...sample.order.progress, cut: 240 } },
      }),
    );

    await countButton(page, 'cut', '۲۵۰').click();
    await page.getByRole('textbox', { name: t('progress.cutField') }).fill('260');
    await page.keyboard.press('Enter');

    await expect(page.getByText(t('order.changedNote'))).toBeVisible();
    await expect(countButton(page, 'cut', '۲۴۰')).toBeVisible();
  });
});

test('order-started', async ({ page }) => {
  await onPage(page, `/orders/${sample.order.id}`, t('order.title', { number: '۱۴' }), async () => {
    // Work was issued from it: its pieces are a table, not boxes, and say why (ADR 0003 point 11), and
    // there is nothing left to save.
    await expect(page.getByText(t('order.startedNote'))).toBeVisible();
    await expect(page.getByRole('table', { name: t('order.contents') })).toBeVisible();
    await expect(sizeBox(page, 0)).toHaveCount(0);
    await expect(page.getByRole('button', { name: t('order.save') })).toHaveCount(0);
  });
});
