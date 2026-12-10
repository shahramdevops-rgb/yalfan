import { expect, test, type Page } from '@playwright/test';
import { accountAddress } from '../src/features/ledger/account';
import { workOrderAddress } from '../src/features/production/receiveSteps';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of the contractors' reports and the home page's card (task 2.11b, ADR 0043 point 8):
// each tab in the address, the back button between them, every late work order on the home page and
// only those, each row opening its page, and the reports open to every staff role. The test names are
// one word each, which is how scripts/check.ps1 names a failed one.

const [late, alsoLate, notLate, notDueYet] = sample.workOut;
const workOrderName = (row: (typeof sample.workOut)[number]) =>
  t('issue.workOrder', { number: toPersianDigits(String(row.number)) });

/**
 * A row's link as the width shows it: drawn twice, its name in the table and its whole card on a phone
 * (ADR 0032), so found by its text on the visible copy.
 */
const link = (page: Page, name: string) => page.getByRole('link').filter({ hasText: name }).filter({ visible: true });
const tab = (page: Page, name: string) =>
  page.getByRole('navigation', { name: t('reports.title') }).getByRole('link', { name });

/** Answers the session as someone of another role. */
async function signedInAs(page: Page, role: 'manager' | 'operator') {
  await page.route('**/panel/auth/refresh', (route) =>
    route.fulfill({ json: { ...sample.session, user: { ...sample.session.user, role } } }),
  );
  await page.route('**/panel/auth/me', (route) => route.fulfill({ json: { ...sample.owner, role } }));
}

test('reports-tabs', async ({ page }) => {
  // The reports open at the work out, the one read every day.
  await onPage(page, '/reports', workOrderName(late!), async () => {
    await expect(page).toHaveURL(/\/reports\/work-out$/);
    await expect(tab(page, t('reports.tab.work-out'))).toHaveAttribute('aria-current', 'page');

    await tab(page, t('reports.tab.balances')).click();
    await expect(page).toHaveURL(/\/reports\/balances$/);
    await expect(link(page, sample.balances.contractors[0]!.contractor.fullName)).toBeVisible();

    await tab(page, t('reports.tab.quality')).click();
    await expect(page).toHaveURL(/\/reports\/quality$/);
    await expect(link(page, sample.quality[0]!.contractor.fullName)).toBeVisible();

    // The back button goes to the tab before, as a link would.
    await page.goBack();
    await expect(page).toHaveURL(/\/reports\/balances$/);
    await expect(tab(page, t('reports.tab.balances'))).toHaveAttribute('aria-current', 'page');

    // A balance opens his account, since the list is read to pay.
    const debtor = sample.balances.contractors[3]!.contractor;
    await link(page, debtor.fullName).click();
    await expect(page).toHaveURL(new RegExp(`${accountAddress(debtor.id)}$`));
  });
});

test('reports-unknown', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  // An old or mistyped tab opens the first one, with no step for the back button.
  await onPage(page, '/reports/payroll', workOrderName(late!), async () => {
    await expect(page).toHaveURL(/\/reports\/work-out$/);
  });
});

test('reports-rows', async ({ page }) => {
  // A work order out opens its own page.
  await onPage(page, '/reports/work-out', workOrderName(notLate!), async () => {
    await link(page, workOrderName(notLate!)).click();
    await expect(page).toHaveURL(new RegExp(`${workOrderAddress(notLate!.id)}$`));
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(t('workOrder.title', { number: '۳۱' }));
  });
});

test('reports-late-card', async ({ page }) => {
  await onPage(page, '/', workOrderName(late!), async () => {
    const card = page.getByRole('region', { name: t('dashboard.late') });

    // Every late work order and only those: what is out but not due yet stays in the report.
    await expect(link(page, workOrderName(late!))).toBeVisible();
    await expect(link(page, workOrderName(alsoLate!))).toBeVisible();
    await expect(card.getByText(workOrderName(notLate!), { exact: true })).toHaveCount(0);
    await expect(card.getByText(workOrderName(notDueYet!), { exact: true })).toHaveCount(0);
    await expect(card.getByText(t('reports.daysLate', { count: '۵' })).filter({ visible: true })).toBeVisible();

    // A row opens its work order; the link opens the whole report.
    await link(page, workOrderName(late!)).click();
    await expect(page).toHaveURL(new RegExp(`${workOrderAddress(late!.id)}$`));
    await page.goBack();
    await link(page, t('dashboard.allWorkOut')).click();
    await expect(page).toHaveURL(/\/reports\/work-out$/);
  });
});

test('reports-none-late', async ({ page, isMobile }) => {
  test.skip(isMobile, 'behaviour without a picture: one width is enough');

  // With nothing late the card stays, and says so: a missing card would read as one not loaded.
  await onPage(
    page,
    '/',
    t('dashboard.noneLate'),
    async () => {
      await expect(page.getByRole('region', { name: t('dashboard.late') })).toContainText(t('dashboard.noneLate'));
    },
    async () => {
      await page.route('**/panel/reports/contractors/work-out', (route) =>
        route.fulfill({ json: sample.workOut.filter((row) => row.daysLate === 0) }),
      );
    },
  );
});

for (const role of ['manager', 'operator'] as const) {
  test(`reports-${role}`, async ({ page, isMobile }) => {
    test.skip(isMobile, 'behaviour without a picture: one width is enough');

    // Every staff role reads the reports, as the API lets them (ADR 0043 point 7).
    await onPage(
      page,
      '/reports/balances',
      sample.balances.contractors[0]!.contractor.fullName,
      async () => {
        await expect(page.getByRole('complementary').getByRole('link', { name: t('nav.reports') })).toBeVisible();
      },
      () => signedInAs(page, role),
    );
  });
}
