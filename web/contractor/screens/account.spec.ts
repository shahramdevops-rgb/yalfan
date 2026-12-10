import { expect, test } from '@playwright/test';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { formatRial } from '@yalfan/shared/format/money';
import { accountAddress, settlementAddress } from '../src/features/account/account';
import { workOrderAddress } from '../src/features/work/work';
import { t } from '../src/shared/i18n/fa';
import { onPage, recordRequests, waitUntilLoaded } from './open';
import * as sample from './sample';

// His account and his settlements' receipts (10.4e, ADR 0051): the account opens from his home's
// balance, a settlement from its place among the entries, a work order from an entry or a receipt, and
// a settled work order opens its receipt; «بازگشت» goes back step by step. A settlement that is not his
// reads as one that does not exist, and nothing but his own account is asked for.

const oneWidth = () => test.skip(test.info().project.name !== 'phone', 'the behaviour is the same at every width');

const digits = (value: number) => toPersianDigits(String(value));
const settlementTitle = (number: number) => t('account.settlement', { number: digits(number) });
const receiptTitle = (number: number) => t('settlement.title', { number: digits(number) });
const workOrderTitle = (number: number) => t('work.workOrder', { number: digits(number) });
const back = t('nav.back');

test('his account opens from his home’s balance, adds up to it, and «بازگشت» goes back home', async ({ page }) => {
  oneWidth();
  await onPage(page, '/', { signedIn: true }, t('home.owed'), async () => {
    const sent = recordRequests(page);
    await page.getByRole('link', { name: t('home.account') }).click();

    await expect(page).toHaveURL(accountAddress);
    await expect(page.getByRole('heading', { level: 1, name: t('account.title') })).toBeVisible();
    const balance = page.getByRole('region', { name: t('home.owed') });
    await expect(balance.getByText(formatRial(sample.owed.balance))).toBeVisible();
    // The statement's three figures, from settlement 3 on 1405/08/29.
    await expect(balance.getByText(t('account.fromSettlement', { number: '۳', date: '۲۹ آبان ۱۴۰۵' }))).toBeVisible();
    await expect(balance.getByText(formatRial(9_600_000))).toBeVisible();

    // The newest entry first, its balance after it the account's.
    const ledger = page.getByRole('region', { name: t('account.ledger') });
    const first = ledger.getByRole('listitem').first();
    await expect(first).toContainText(t('account.kind.payment'));
    await expect(first).toContainText(formatRial(sample.owed.balance));
    // Read from memory: the home had read the account already, and only the app's door is asked.
    await page.waitForLoadState('networkidle');
    expect(sent.filter((each) => !each.startsWith('GET /app/'))).toEqual([]);

    await page.getByRole('link', { name: back }).click();
    await expect(page).toHaveURL('/');
  });
});

test('a settlement opens its receipt, the receipt its work order, and «بازگشت» goes back step by step', async ({
  page,
}) => {
  oneWidth();
  await onPage(page, accountAddress, { signedIn: true }, settlementTitle(3), async () => {
    const ledger = page.getByRole('region', { name: t('account.ledger') });
    const settlement = ledger.getByRole('link', { name: new RegExp(settlementTitle(3)) });
    // Its balance that day is the balance of the entry under it, work order 31's check.
    await expect(settlement).toContainText(formatRial(9_600_000));
    await settlement.click();

    await expect(page).toHaveURL(settlementAddress(3));
    await expect(page.getByRole('heading', { level: 1, name: receiptTitle(3) })).toBeVisible();
    await expect(page.getByText(t('settlement.note'))).toBeVisible();
    await expect(page.getByText(t('settlement.owed'))).toBeVisible();

    await page.getByRole('link', { name: new RegExp(workOrderTitle(31)) }).click();
    await expect(page).toHaveURL(workOrderAddress(sample.workOrderOf(31).id));
    await waitUntilLoaded(page, t('workOrder.payWithCredits'));

    await page.getByRole('link', { name: back }).click();
    await expect(page).toHaveURL(settlementAddress(3));
    await page.getByRole('link', { name: back }).click();
    await expect(page).toHaveURL(accountAddress);
  });
});

test('an entry that names a work order opens it', async ({ page }) => {
  oneWidth();
  await onPage(page, accountAddress, { signedIn: true }, settlementTitle(3), async () => {
    const ledger = page.getByRole('region', { name: t('account.ledger') });
    await ledger.getByRole('link', { name: new RegExp(t('account.workOf', { number: '۲۸' })) }).click();
    await expect(page).toHaveURL(workOrderAddress(sample.workOrderOf(28).id));
    await expect(page.getByRole('heading', { level: 1, name: workOrderTitle(28) })).toBeVisible();
  });
});

test('a settled work order opens its receipt', async ({ page }) => {
  oneWidth();
  await onPage(
    page,
    workOrderAddress(sample.workOrderOf(31).id),
    { signedIn: true },
    t('workOrder.payWithCredits'),
    async () => {
      await page.getByRole('link', { name: t('workOrder.receipt', { number: '۳' }) }).click();
      await expect(page).toHaveURL(settlementAddress(3));
      await expect(page.getByRole('heading', { level: 1, name: receiptTitle(3) })).toBeVisible();
    },
  );
});

test('opened from outside the app, «بازگشت» leads to the page above', async ({ page }) => {
  oneWidth();
  await onPage(page, settlementAddress(2), { signedIn: true }, t('settlement.sum'), async () => {
    await expect(page.getByRole('link', { name: back })).toHaveAttribute('href', accountAddress);
  });
  await onPage(page, accountAddress, { signedIn: true }, settlementTitle(3), async () => {
    await expect(page.getByRole('link', { name: back })).toHaveAttribute('href', '/');
  });
});

test('a settlement that is not his reads as one that does not exist, with nothing more asked', async ({ page }) => {
  oneWidth();
  const sent = recordRequests(page);
  await onPage(page, settlementAddress(99), { signedIn: true }, t('settlement.notFound'), async () => {
    await expect(page.getByRole('heading', { level: 1, name: t('settlement.notFound') })).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(sent.filter((each) => each.startsWith('GET '))).toEqual(['GET /app/account']);
  });
});

test('an address that is not a settlement’s number asks the API nothing for it', async ({ page }) => {
  oneWidth();
  const sent = recordRequests(page);
  await onPage(page, '/settlements/abc', { signedIn: true }, t('settlement.notFound'), async () => {
    await page.waitForLoadState('networkidle');
    expect(sent.filter((each) => each.startsWith('GET '))).toEqual([]);
  });
});
