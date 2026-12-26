import { expect, test, type Page } from '@playwright/test';
import { formatDay } from '@yalfan/shared/format/dates';
import { amountText, unitWord } from '../src/features/inventory/amounts';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, onWholePixel } from './open';
import * as sample from './sample';

// Behaviour tests of a material's stock (task 6.2b, ADR 0004): bought, counted and taken back, each saying what there
// will be before it is saved; the one question, of a purchase of the last count's own day; a page that has gone stale;
// and what is running out on the home page. The names are one word each, which is how scripts/check.ps1 names a
// failed one.

const { stock } = sample;
const lining = sample.materialList[1]!;
const zip = sample.materialList[3]!;
const path = (id: string) => `/materials/${id}`;
const metres = (amount: number) => amountText(amount, 'metre');
const metre = { unit: unitWord('metre') };

const purchaseButton = (page: Page) => page.getByRole('button', { name: t('purchase.open'), exact: true });
const countButton = (page: Page) => page.getByRole('button', { name: t('count.open'), exact: true });
const purchaseForm = (page: Page) => page.getByRole('form', { name: t('purchase.title') });
const countForm = (page: Page) => page.getByRole('form', { name: t('count.title') });
const bought = (page: Page) => page.getByLabel(t('purchase.amount', metre));
const counted = (page: Page) => page.getByLabel(t('count.amount', metre));
const savePurchase = (page: Page) => page.getByRole('button', { name: t('purchase.save') });
const saveCount = (page: Page) => page.getByRole('button', { name: t('count.save') });
const answer = (page: Page, yes: boolean) =>
  page.getByRole('button', { name: t(yes ? 'purchase.onShelfYes' : 'purchase.onShelfNo') });
const question = (page: Page) => page.getByRole('group', { name: t('purchase.onShelf') });
/** What there is now and what there will be, in the open form. */
const beforeAfter = (page: Page) => page.getByRole('form').getByRole('definition');
/** What there is, at the top of the page. */
const onHand = (page: Page) => page.getByRole('definition').first();
const rows = (page: Page) => page.getByRole('table', { name: t('movements.title') }).getByRole('row');

/** The last purchase of the sample: 2.5 metres, of the last count's own day. */
const last = stock.movements.at(-1)!;
const takeBackButton = (page: Page, movement = last) =>
  page
    .getByRole('button', {
      name: t('movements.takeBackLabel', {
        title: t(movement.kind === 'count' ? 'movements.count' : 'movements.purchase'),
        amount: metres(movement.amount),
        date: formatDay(movement.occurredOn),
      }),
      exact: true,
    })
    .filter({ visible: true });
const dialog = (page: Page) => page.getByRole('dialog');

/** What was sent to the stock, in order: the path's last word and the body. */
function recordWrites(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    const address = new URL(request.url()).pathname;
    if (request.method() === 'POST' && address.startsWith('/panel/inventory/')) {
      sent.push([address.split('/').at(-1), request.postDataJSON()]);
    }
  });
  return sent;
}

/** Picks the day of the last count, the 30th of Aban, in the purchase's three lists. */
async function pickCountDay(page: Page) {
  const form = purchaseForm(page);
  await form.getByLabel(t('date.month')).selectOption('8');
  await form.getByLabel(t('date.day')).selectOption('30');
}

test('stock-purchase', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);

  await onPage(page, path(lining.id), t('stock.onHand'), async () => {
    await expect(onHand(page)).toContainText(metres(11.5));
    await expect(onHand(page)).toContainText(t('stock.low'));

    // From the keyboard alone: the amount, the day as it stands, today, and nothing sent before the button.
    await purchaseButton(page).focus();
    await page.keyboard.press('Enter');
    await expect(bought(page)).toBeFocused();
    await expect(beforeAfter(page)).toHaveText([metres(11.5), t('stock.afterUnknown')]);
    await page.keyboard.type('50.5');
    await expect(beforeAfter(page)).toHaveText([metres(11.5), metres(62)]);
    // Bought after the last count's day: nothing to ask.
    await expect(question(page)).toHaveCount(0);
    for (let press = 0; press < 4; press++) {
      await page.keyboard.press('Enter');
    }

    await expect(savePurchase(page)).toBeFocused();
    expect(sent).toEqual([]);
    await page.keyboard.press('Enter');

    await expect(page.getByText(t('purchase.done', { amount: metres(50.5) }))).toBeVisible();
    await expect(onHand(page)).toContainText(metres(62));
    await expect(onHand(page)).not.toContainText(t('stock.low'));
    await expect(purchaseButton(page)).toBeFocused();
    expect(sent).toEqual([
      ['purchases', { revision: 7, unit: 'metre', amount: 50.5, receivedOn: sample.today, onShelfAtCount: null }],
    ]);
  });
});

test('stock-purchase-day', async ({ page }) => {
  const sent = recordWrites(page);

  await onPage(page, path(lining.id), t('stock.onHand'), async () => {
    await purchaseButton(page).click();
    await bought(page).fill('50');

    // Of the last count's own day it asks, with nothing chosen, and says no stock until it is answered.
    await pickCountDay(page);
    await expect(question(page)).toContainText(metres(9));
    await expect(answer(page, true)).toHaveAttribute('aria-pressed', 'false');
    await expect(answer(page, false)).toHaveAttribute('aria-pressed', 'false');
    await expect(beforeAfter(page).last()).toHaveText(t('stock.afterUnknown'));
    await savePurchase(page).click();
    await expect(question(page)).toContainText(errorMessage('inventory.on_shelf_unanswered'));
    await expect(answer(page, true)).toBeFocused();
    expect(sent).toEqual([]);

    await answer(page, false).click();
    await expect(beforeAfter(page).last()).toHaveText(metres(61.5));
    await answer(page, true).click();
    await expect(beforeAfter(page).last()).toHaveText(metres(11.5));
    await expect(purchaseForm(page)).toContainText(t('purchase.inCount'));
    await page.mouse.move(0, 0);
    await expect(page).toHaveScreenshot('stock-purchase.png', { fullPage: true });
    expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);

    // Another day drops the answer, which was of that day: one before the count asks nothing and changes nothing.
    await purchaseForm(page).getByLabel(t('date.day')).selectOption('29');
    await expect(question(page)).toHaveCount(0);
    await expect(beforeAfter(page).last()).toHaveText(metres(11.5));
    await purchaseForm(page).getByLabel(t('date.day')).selectOption('30');
    await expect(answer(page, true)).toHaveAttribute('aria-pressed', 'false');

    await answer(page, true).click();
    await savePurchase(page).click();
    await expect(page.getByText(t('purchase.done', { amount: metres(50) }))).toBeVisible();
    expect(sent).toEqual([
      ['purchases', { revision: 7, unit: 'metre', amount: 50, receivedOn: '2026-11-21', onShelfAtCount: true }],
    ]);
  });
});

test('stock-refused', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);

  await onPage(page, path(lining.id), t('stock.onHand'), async () => {
    // Nothing typed, nothing of it, and a day that has not come: each said beside its field, none sent.
    await purchaseButton(page).click();
    await savePurchase(page).click();
    await expect(purchaseForm(page)).toContainText(t('stock.amountMissing'));
    await expect(bought(page)).toBeFocused();
    await bought(page).fill('0');
    await savePurchase(page).click();
    await expect(purchaseForm(page)).toContainText(errorMessage('inventory.amount_out_of_range'));
    await bought(page).fill('5');
    await purchaseForm(page).getByLabel(t('date.day')).selectOption('5');
    await savePurchase(page).click();
    await expect(purchaseForm(page)).toContainText(errorMessage('inventory.received_on_future'));
    // The focus goes to the wrong field a drawing after its error shows, and only then may it be moved on.
    await expect(purchaseForm(page).getByLabel(t('date.day'))).toBeFocused();
    // In a list Escape is the list's own; anywhere else it closes the form.
    await bought(page).press('Escape');
    await expect(purchaseForm(page)).toHaveCount(0);
    await expect(purchaseButton(page)).toBeFocused();

    await countButton(page).click();
    await saveCount(page).click();
    await expect(countForm(page)).toContainText(t('stock.amountMissing'));
    expect(sent).toEqual([]);

    // An empty shelf is counted as zero.
    await counted(page).fill('0');
    await expect(countForm(page)).toContainText(t('count.used', { amount: metres(11.5) }));
    await saveCount(page).click();
    await expect(onHand(page)).toContainText(metres(0));
    await expect(countButton(page)).toBeFocused();
    expect(sent).toEqual([['counts', { revision: 7, unit: 'metre', amount: 0 }]]);
  });
});

test('stock-count', async ({ page }) => {
  await onPage(page, path(lining.id), t('stock.onHand'), async () => {
    await countButton(page).click();
    await expect(counted(page)).toBeFocused();
    await counted(page).fill('11.5');
    await expect(countForm(page)).toContainText(t('count.usedNone'));

    // More than there should be is told, and saved all the same: the shelf is right.
    await counted(page).fill('20');
    await expect(countForm(page)).toContainText(t('count.more', { amount: metres(8.5) }));
    await page.mouse.move(0, 0);
    await expect(page).toHaveScreenshot('stock-count.png', { fullPage: true });
    await saveCount(page).click();
    await expect(page.getByText(t('count.done', { amount: metres(20) }))).toBeVisible();
    await expect(onHand(page)).toContainText(metres(20));
  });
});

test('stock-first-count', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');
  const sent = recordWrites(page);

  await onPage(page, path(zip.id), t('movements.empty'), async () => {
    await expect(onHand(page)).toContainText(t('stock.unknown'));

    // Bought before it was ever counted: kept, and what there is stays unknown.
    await purchaseButton(page).click();
    await expect(purchaseForm(page)).toContainText(t('purchase.notCounted'));
    await expect(beforeAfter(page)).toHaveCount(0);
    await bought(page).fill('30');
    await savePurchase(page).click();
    await expect(onHand(page)).toContainText(t('stock.unknownBought', { amount: metres(30) }));

    // With a row in it the unit is only said, no longer chosen.
    await expect(page.getByText(t('materials.unitKept'))).toBeVisible();
    await expect(page.getByRole('button', { name: unitWord('roll'), exact: true })).toHaveCount(0);

    await countButton(page).click();
    await expect(beforeAfter(page)).toHaveCount(0);
    await counted(page).fill('28');
    await saveCount(page).click();
    await expect(countForm(page)).toHaveCount(0);
    expect(sent.map((each) => (each as [string, { revision: number }])[1].revision)).toEqual([0, 1]);
  });
});

test('stock-take-back', async ({ page }) => {
  const sent = recordWrites(page);

  await onPage(page, path(lining.id), t('stock.onHand'), async () => {
    // The last count says what taking it back leaves: the count before it, with all that was bought since.
    await takeBackButton(page, stock.movements[5]).click();
    await expect(dialog(page)).toContainText(metres(132.5));
    await page.keyboard.press('Escape');
    await expect(takeBackButton(page, stock.movements[5])).toBeFocused();

    await takeBackButton(page).click();
    await expect(page.getByLabel(t('movements.takeBackReason'))).toBeFocused();
    await expect(dialog(page)).toContainText(metres(9));
    const save = dialog(page).getByRole('button', {
      name: t('movements.takeBackSave', { title: t('movements.purchase') }),
    });
    await save.click();
    await expect(dialog(page)).toContainText(t('movements.takeBackReasonMissing'));
    expect(sent).toEqual([]);
    await page.getByLabel(t('movements.takeBackReason')).fill('دو بار ثبت شده بود');
    await onWholePixel(page, dialog(page));
    await expect(page).toHaveScreenshot('stock-take-back.png');
    await save.click();

    await expect(page.getByText(t('movements.takenBack', { title: t('movements.purchase') }))).toBeVisible();
    await expect(page.getByRole('heading', { name: t('movements.title') })).toBeFocused();
    await expect(onHand(page)).toContainText(metres(9));
    await expect(takeBackButton(page)).toHaveCount(0);
    expect(sent).toEqual([['reversal', { revision: 7, reason: 'دو بار ثبت شده بود' }]]);
  });
});

test('stock-rows', async ({ page, isMobile }) => {
  test.skip(isMobile, 'the table is for a wide screen');

  await onPage(page, path(lining.id), t('stock.onHand'), async () => {
    // The head, then the last written first; only one that stands can be taken back.
    await expect(rows(page)).toHaveCount(8);
    await expect(rows(page).nth(1)).toContainText(t('movements.afterCount'));
    await expect(rows(page).nth(2)).toContainText(t('movements.used', { amount: metres(121) }));
    await expect(rows(page).nth(4)).toContainText(t('workOrder.reason', { reason: 'یک صفر زیادی زدم' }));
    await expect(rows(page).nth(5)).toContainText(t('workOrder.reversed'));
    await expect(rows(page).nth(6)).toContainText(t('movements.more', { amount: metres(20) }));
    await expect(
      page
        .getByRole('table', { name: t('movements.title') })
        .getByRole('button', { name: new RegExp(`^${t('movements.takeBack')}`) }),
    ).toHaveCount(5);
  });
});

test('stock-stale', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, path(lining.id), t('stock.onHand'), async () => {
    // Someone else counted meanwhile: the save is refused, the form closes on the stock as it is now, and it is said.
    const now = sample.withMovement(stock, { kind: 'count', amount: 7 });
    await page.route(`**/materials/${lining.id}/stock`, (route) => route.fulfill({ json: now }));
    await page.route('**/purchases', (route) =>
      route.fulfill({ status: 409, json: { code: 'inventory.stock_changed' } }),
    );
    await purchaseButton(page).click();
    await bought(page).fill('50');
    await savePurchase(page).click();
    await expect(page.getByRole('alert')).toContainText(t('stock.changed'));
    await expect(purchaseForm(page)).toHaveCount(0);
    await expect(onHand(page)).toContainText(metres(7));

    // The unit changed meanwhile, which writes no row: the form stays, in the new unit, and says why.
    // The number typed was of the old one, so its box is empty: saving once more sends nothing.
    await page.unroute('**/purchases');
    await page.route('**/purchases', (route) =>
      route.fulfill({ status: 409, json: { code: 'inventory.stock_changed' } }),
    );
    await page.route(`**/materials/${lining.id}/stock`, (route) => route.fulfill({ json: { ...now, unit: 'roll' } }));
    await purchaseButton(page).click();
    await bought(page).fill('50');
    // Their count is of today, so a purchase of today is asked about.
    await answer(page, false).click();
    await savePurchase(page).click();
    await expect(purchaseForm(page).getByRole('alert')).toHaveText(errorMessage('inventory.stock_changed'));
    await expect(page.getByLabel(t('purchase.amount', { unit: unitWord('roll') }))).toHaveValue('');
    const again = recordWrites(page);
    await savePurchase(page).click();
    await expect(purchaseForm(page)).toContainText(t('stock.amountMissing'));
    expect(again).toEqual([]);
  });
});

test('stock-unread', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  // A stock that did not load: the material is still there, with nothing to write from a number nobody read.
  await onPage(
    page,
    path(lining.id),
    lining.name,
    async () => {
      await expect(page.getByRole('button', { name: t('list.retry') })).toBeVisible();
      await expect(purchaseButton(page)).toHaveCount(0);
      await page.unroute(`**/materials/${lining.id}/stock`);
      await page.getByRole('button', { name: t('list.retry') }).click();
      await expect(onHand(page)).toContainText(metres(11.5));
    },
    async () => {
      await page.route(`**/materials/${lining.id}/stock`, (route) =>
        route.fulfill({ status: 500, json: { code: 'server.unexpected' } }),
      );
    },
  );
});

test('stock-low-card', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  await onPage(page, '/', lining.name, async () => {
    const card = page.getByRole('region', { name: t('dashboard.low') });
    await expect(card.getByRole('table').getByRole('link')).toHaveText(sample.lowMaterials.map((each) => each.name));
    await card.getByRole('table').getByRole('link', { name: lining.name }).click();
    await expect(page).toHaveURL(new RegExp(`${path(lining.id)}$`));
    await page.goBack();

    // With none it says of what it speaks, and does not go away.
    await page.route('**/panel/inventory/low', (route) => route.fulfill({ json: [] }));
    await page.reload();
    await expect(card).toContainText(t('dashboard.noneLow'));
    await card.getByRole('link', { name: t('dashboard.allMaterials') }).click();
    await expect(page).toHaveURL(/\/materials$/);
  });
});
