import { expect, test, type Page, type Route } from '@playwright/test';
import { formatRial } from '@yalfan/shared/format/money';
import { amountText } from '../src/features/inventory/amounts';
import { accountAddress } from '../src/features/ledger/account';
import { moneyAccountAddress } from '../src/features/money/money';
import { spendingAddress } from '../src/features/money/spending';
import { addressOf, issuedAddress } from '../src/features/production/issueSteps';
import { receiveAddress, workOrderAddress } from '../src/features/production/receiveSteps';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, waitUntilLoaded } from './open';
import * as sample from './sample';

// Behaviour tests of a lost line (task 7.1e, ADR 0094): what a page read on an earlier visit is never shown as what is
// there now, and it is read by itself when the line is back. A line is lost in two ways, and each hid the old numbers
// in its own: the browser sends a request that fails, or knows it is offline and by default would send none at all. The
// names are one word each, which is how scripts/check.ps1 names a failed one.

test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

const { workOrder, issuedWorkOrder, account } = sample;
const firstJob = sample.jobs.jobs[0]!;
const bank = sample.moneyAccounts[0]!;
const zahra = sample.contractorList[0]!;
const lining = sample.lowMaterials[0]!;
/** The body's rate today, on its model's page. */
const rate = formatRial(sample.rateCard.parts.find((each) => each.amount != null)!.amount!);
const onHand = amountText(lining.onHand!, 'metre');
const him = account.contractor.fullName;

const title = (number: string) => t('workOrder.title', { number });
const retry = (page: Page) => page.getByRole('button', { name: t('list.retry') });
const unreachable = (page: Page) => page.getByText(errorMessage('network.unreachable'));

const refuse = (route: Route) => route.abort();
const everything = '**/panel/**';

type Way = 'fails' | 'offline';

/** The line goes: the browser's own word for it comes only in the second way, before anything is asked for. */
async function lineDown(page: Page, way: Way) {
  await page.route(everything, refuse);
  await page.context().setOffline(way === 'offline');
}

async function lineBack(page: Page) {
  await page.unroute(everything, refuse);
  await page.context().setOffline(false);
}

/** Until the read of `path` has failed for good, its one more try included, and the page has been drawn after it. */
async function readLost(page: Page, path: string, back: () => Promise<unknown>) {
  let failed = 0;
  page.on('requestfailed', (request) => {
    if (new URL(request.url()).pathname === path) {
      failed++;
    }
  });
  await back();
  await expect.poll(() => failed, { timeout: 10_000 }).toBe(2);
  // Nothing on the page tells when it is right, so it is given the time in which a wrong one would show.
  await page.waitForTimeout(500);
}

/** Goes to a page none of these numbers are on, as a person does, so the way back is within the app. */
async function leave(page: Page) {
  await page
    .getByRole('complementary')
    .getByRole('link', { name: t('nav.stages'), exact: true })
    .click();
  // By its title: a stage's name stands on a contractor's page too, and the way back would be taken before he had left.
  await expect(page.getByRole('heading', { level: 1, name: t('stages.title'), exact: true })).toBeVisible();
  await page.waitForLoadState('networkidle');
}

/** Each page whose numbers are acted on: its address, and something of its record that stands on it. */
const pages: Record<string, { path: string; shows: string }> = {
  account: { path: accountAddress(account.contractor.id), shows: t('account.owed', { name: him }) },
  'work-order': { path: workOrderAddress(workOrder.id), shows: title('۳۱') },
  receive: {
    path: receiveAddress.count(workOrder.id),
    shows: t('receive.workOrderOf', { number: '۳۱', name: workOrder.contractor.fullName }),
  },
  order: { path: `/orders/${sample.order.id}`, shows: t('order.title', { number: '۱۴' }) },
  issue: {
    path: addressOf('count', {
      contractor: sample.contractorDetails.id,
      order: firstJob.order.id,
      part: firstJob.part.id,
    }),
    shows: t('issue.count'),
  },
  'work-out': { path: '/reports/work-out', shows: t('issue.workOrder', { number: '۳۱' }) },
  balances: { path: '/reports/balances', shows: t('reports.balances.owedByWorkshop') },
  quality: { path: '/reports/quality', shows: sample.quality[0]!.contractor.fullName },
  'late-card': { path: '/', shows: t('issue.workOrder', { number: '۲۸' }) },
  'low-card': { path: '/', shows: lining.name },
  'unrecorded-card': { path: '/', shows: sample.expenseCategories[3]!.name },
  material: { path: `/materials/${lining.id}`, shows: onHand },
  money: { path: moneyAccountAddress(bank.id), shows: bank.name },
  spending: { path: spendingAddress, shows: sample.expenseCategories[2]!.name },
};

for (const way of ['fails', 'offline'] as const) {
  for (const [name, { path, shows }] of Object.entries(pages)) {
    test(`line-${way}-${name}`, async ({ page }) => {
      const old = page.getByText(shows).filter({ visible: true });
      await onPage(page, path, shows, async () => {
        await leave(page);
        await lineDown(page, way);
        await page.goBack();

        await expect(unreachable(page).first()).toBeVisible({ timeout: 10_000 });
        await expect(page.locator('.animate-pulse')).toHaveCount(0, { timeout: 10_000 });
        await expect(old).toHaveCount(0);

        // Nobody has to press anything once the browser says the line is back; one it never knew of is asked again.
        await lineBack(page);
        if (way === 'fails') {
          for (let left = await retry(page).count(); left > 0; left--) {
            await retry(page).first().click();
            await expect(retry(page)).toHaveCount(left - 1);
          }
        }
        await expect(old.first()).toBeVisible({ timeout: 10_000 });
        await expect(unreachable(page)).toHaveCount(0);
      });
    });
  }
}

// The rest of the page is read, and the part that was not says so in its own place.
const ledger = '**/panel/ledger/contractors/*';
for (const [name, path, shows, read] of [
  ['account-card', `/contractors/${account.contractor.id}`, t('account.owed', { name: him }), ledger],
  ['credits', workOrderAddress(workOrder.id), t('credit.open'), ledger],
  ['rates', `/models/${sample.model.id}`, rate, '**/panel/production/rates?*'],
  ['stock', `/materials/${lining.id}`, onHand, '**/panel/inventory/materials/*/stock'],
] as const) {
  test(`line-part-${name}`, async ({ page }) => {
    const old = page.getByText(shows, { exact: true }).filter({ visible: true });
    await onPage(page, path, shows, async () => {
      await leave(page);
      await page.route(read, refuse);
      await page.goBack();
      await expect(unreachable(page)).toBeVisible({ timeout: 10_000 });
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
      await expect(old).toHaveCount(0);

      await page.unroute(read, refuse);
      await retry(page).click();
      await expect(old.first()).toBeVisible();
    });
  });
}

// The dashboard has no card of the expenses of every month while none has a day (ADR 0096). One may have been given a day
// since, so a read that fails says so there too, and is not passed over for what was kept of the last visit.
test('line-unrecorded-none', async ({ page }) => {
  const none = (route: Route) =>
    route.fulfill({
      json: sample.expenseCategories.map((each) => ({ ...each, reminderDay: null, remindedSince: null })),
    });
  const categories = '**/panel/expense-categories';
  const card = page.getByRole('region', { name: t('dashboard.unrecorded') });
  await onPage(
    page,
    '/',
    lining.name,
    async () => {
      await page.waitForLoadState('networkidle');
      await expect(card).toHaveCount(0);
      await leave(page);
      await page.unroute(categories, none);
      await page.route(categories, refuse);
      await page.goBack();
      await expect(unreachable(page)).toBeVisible({ timeout: 10_000 });
      await expect(card).toContainText(errorMessage('network.unreachable'));

      await page.unroute(categories, refuse);
      await retry(page).click();
      await expect(card).toContainText(sample.expenseCategories[0]!.name);
    },
    () => page.route(categories, none).then(() => undefined),
  );
});

// A page that says what was just saved keeps saying it: taken away, the save would be thought lost and made again.
for (const [name, path, shows, of] of [
  [
    'issued',
    issuedAddress(issuedWorkOrder.contractor.id, issuedWorkOrder.id),
    t('issue.doneTitle', { number: '۳۲' }),
    issuedWorkOrder,
  ],
  [
    'recorded',
    receiveAddress.recorded(workOrder.id, 3),
    t('receive.doneTitle', { delivery: '۳', number: '۳۱' }),
    workOrder,
  ],
] as const) {
  test(`line-saved-${name}`, async ({ page }) => {
    await onPage(page, path, shows, async () => {
      await leave(page);
      await lineDown(page, 'offline');
      await readLost(page, `/panel/production/work-orders/${of.id}`, () => page.goBack());
      await expect(page.getByText(shows)).toBeVisible();
      await expect(unreachable(page)).toHaveCount(0);
      await lineBack(page);
    });
  });
}

// From one work order straight to another on the same page: each is judged by what was kept of it, not of the first.
test('line-next-record', async ({ page }) => {
  await onPage(page, workOrderAddress(issuedWorkOrder.id), title('۳۲'), async () => {
    const goTo = (address: string) =>
      page.evaluate((to) => {
        window.history.pushState(null, '', to);
        window.dispatchEvent(new PopStateEvent('popstate'));
      }, address);

    await goTo(workOrderAddress(workOrder.id));
    await waitUntilLoaded(page, title('۳۱'));
    await lineDown(page, 'fails');
    // As the row of a move leads to it.
    await page
      .getByRole('link', { name: t('receive.workOrderOf', { number: '۳۲', name: zahra.fullName }) })
      .filter({ visible: true })
      .click();
    await expect(unreachable(page)).toBeVisible({ timeout: 10_000 });
    await expect(page.getByText(title('۳۲'))).toHaveCount(0);
    await expect(page.getByText(title('۳۱'))).toHaveCount(0);

    await lineBack(page);
    await retry(page).click();
    await expect(page.getByRole('heading', { level: 1, name: title('۳۲') })).toBeVisible();
  });
});

// A rate is read afresh for each person picked, so one picked again with the line down is not offered the rate of before.
test('line-move-rate', async ({ page }) => {
  await onPage(page, workOrderAddress(workOrder.id), title('۳۱'), async () => {
    const pick = () => page.getByRole('option', { name: zahra.fullName }).click();
    const again = page.getByRole('button', { name: t('picker.change') });
    const rate = page.getByRole('button', { name: t('issue.modelRate'), exact: true });

    await page.getByRole('button', { name: t('moveWork.open') }).click();
    await pick();
    await expect(rate).toBeVisible();

    await page.route('**/issuing?**', refuse);
    await again.click();
    await pick();
    await expect(unreachable(page)).toBeVisible({ timeout: 10_000 });
    await expect(rate).toHaveCount(0);

    await page.unroute('**/issuing?**', refuse);
    await retry(page).click();
    await expect(rate).toBeVisible();
  });
});

// What the page has read itself stays when a later read of it fails, with what is being typed beside it: here on its
// second visit, where something was kept from the first. The clock stands still in these tests, and a page tells its own
// reading by when it was, so the second visit is made a minute later.
test('line-later', async ({ page }) => {
  await onPage(page, accountAddress(account.contractor.id), t('account.owed', { name: him }), async () => {
    await leave(page);
    await page.clock.setFixedTime(sample.now.getTime() + 60_000);
    await page.goBack();
    await waitUntilLoaded(page, t('account.owed', { name: him }));
    await page.getByRole('button', { name: t('pay.open') }).click();
    await page.getByRole('textbox', { name: t('pay.amount') }).fill('1000000');

    await lineDown(page, 'offline');
    // The browser says the line is back before it is: the account is asked for again, twice, and neither comes.
    await readLost(page, `/panel/ledger/contractors/${account.contractor.id}`, () => page.context().setOffline(false));

    await expect(page.getByText(formatRial(account.balance)).first()).toBeVisible();
    await expect(page.getByRole('textbox', { name: t('pay.amount') })).toHaveValue('۱٬۰۰۰٬۰۰۰');
    await lineBack(page);
  });
});
