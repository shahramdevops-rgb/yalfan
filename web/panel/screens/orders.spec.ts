import { expect, test, type Page } from '@playwright/test';
import { modelTitle } from '../src/features/production/orderForm';
import { formatWeekdayDay } from '@yalfan/shared/format/dates';
import { t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of the production orders (task 2.1b, ADR 0034): a new order from the keyboard
// alone through the shared searchable picker, the picker's own keys, a save from a stale page, and
// the switch that closes an order; the progress card's counts (task 2.8b, ADR 0042): typed by
// tapping them, never dropping the bag numbers typed below; and a started order's bags read only,
// its due date still saved (task 2.9, ADR 0003 point 11). The bags are typed on order 15, not yet
// started. One width is enough; the names are one word each, which is how scripts/check.ps1 names a
// failed one.

test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

const bags = sample.model.variants;
const firstModel = modelTitle(sample.modelList[0]!);

/** A bag's box is named by its fabric, then its colour and size as its row reads. */
const bagBox = (page: Page, index: number) => {
  const bag = bags[index]!;
  return page.getByRole('textbox', {
    name: `${bag.fabric.name} ${bag.colour.name}${t('list.separator')}${bag.size!.name}`,
    exact: true,
  });
};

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

    // Picked: the model in its box, and the focus on its first bag, not on «عوض کردن», where the
    // next Enter would undo the pick.
    await expect(page.getByText(firstModel, { exact: true })).toBeVisible();
    await expect(bagBox(page, 0)).toBeFocused();
    await page.keyboard.type('100');
    await page.keyboard.press('Enter');
    await expect(bagBox(page, 1)).toBeFocused();
    await page.keyboard.type('۸۰');
    await page.keyboard.press('Enter');
    // Two bags left empty: they are not on the order. The switched-off sixth is not shown.
    await page.keyboard.press('Enter');
    await page.keyboard.press('Enter');
    await expect(bagBox(page, 4)).toBeFocused();
    await page.keyboard.type('70');
    await expect(page.getByText(t('order.total', { pieces: '۲۵۰', bags: '۳' }))).toBeVisible();
    await page.keyboard.press('Enter');

    // The due date as days, with the day it falls on under it (decided 1405/09/08).
    const days = page.getByLabel(t('order.dueDays'));
    await expect(days).toBeFocused();
    await page.keyboard.type('12');
    await expect(page.getByText(t('order.dueOn', { date: formatWeekdayDay('2026-12-07') }))).toBeVisible();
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
          { variantId: bags[0]!.id, quantity: 100 },
          { variantId: bags[1]!.id, quantity: 80 },
          { variantId: bags[4]!.id, quantity: 70 },
        ],
        dueOn: '2026-12-07',
      },
    ]);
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
    // revision and another number of the first bag. Routed after the sample API, so this wins.
    await page.route(`**/panel/production/orders/${unstarted.id}`, async (route) => {
      if (route.request().method() === 'PUT') {
        await route.fulfill({ status: 409, json: { code: 'production.order_changed' } });
        return;
      }

      const lines = unstarted.lines.map((line, index) => (index === 0 ? { ...line, quantity: 90 } : line));
      await route.fulfill({ json: { ...unstarted, revision: 3, lines, totalQuantity: 240 } });
    });

    const first = bagBox(page, 0);
    await expect(first).toHaveValue('۱۰۰');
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
    await expect(page.getByRole('table', { name: t('order.lines') })).toBeVisible();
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
  const bagSaves = recordBodies(page, 'PUT', `/panel/production/orders/${unstarted.id}`);

  await onPage(page, `/orders/${unstarted.id}`, unstartedTitle, async () => {
    // A bag number typed and not saved, then a count saved: the bag number stays.
    const first = bagBox(page, 0);
    await first.fill('120');
    await countButton(page, 'cut', '۲۵۰').click();
    await page.getByRole('textbox', { name: t('progress.cutField') }).fill('260');
    await page.keyboard.press('Enter');
    await expect(countButton(page, 'cut', '۲۶۰')).toBeVisible();
    await expect(first).toHaveValue('۱۲۰');

    // A count typed, then the bags saved straight away: leaving the box saves the count first, and
    // the bags go from the revision it answered, not refused as a stale page.
    await countButton(page, 'ready', t('progress.notTyped')).click();
    await page.getByRole('textbox', { name: t('progress.readyField') }).fill('110');
    await page.getByRole('button', { name: t('order.save') }).click();
    await expect(page.getByText(t('order.saved', { number: '۱۵' }))).toBeVisible();
    await expect(page.getByText(t('order.changedNote'))).toHaveCount(0);

    expect(counts).toEqual([
      { revision: 2, cut: 260, ready: null },
      { revision: 3, cut: 260, ready: 110 },
    ]);
    expect(bagSaves).toHaveLength(1);
    expect(bagSaves[0]).toMatchObject({ revision: 4, lines: [{ variantId: bags[0]!.id, quantity: 120 }, {}, {}] });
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
  const saves = recordBodies(page, 'PUT', `/panel/production/orders/${sample.order.id}`);

  await onPage(page, `/orders/${sample.order.id}`, t('order.title', { number: '۱۴' }), async () => {
    // Work was issued from it: its bags are a table, not boxes, and say why (ADR 0003 point 11).
    await expect(page.getByText(t('order.startedNote'))).toBeVisible();
    await expect(page.getByRole('table', { name: t('order.lines') })).toBeVisible();
    await expect(bagBox(page, 0)).toHaveCount(0);

    // Only the due date is typed; the bags go back as they are, from the order's revision.
    const days = page.getByLabel(t('order.dueDays'));
    await days.fill('20');
    await expect(page.getByText(t('order.dueOn', { date: formatWeekdayDay('2026-12-15') }))).toBeVisible();
    await page.getByRole('button', { name: t('order.saveDue') }).click();
    await expect(page.getByText(t('order.saved', { number: '۱۴' }))).toBeVisible();

    expect(saves).toEqual([
      {
        revision: sample.order.revision,
        lines: sample.order.lines.map((line) => ({ variantId: line.variantId, quantity: line.quantity })),
        dueOn: '2026-12-15',
      },
    ]);
  });
});
