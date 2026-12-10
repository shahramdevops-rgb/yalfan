import { expect, test } from '@playwright/test';
import { accountAddress, settlementAddress } from '../src/features/account/account';
import { workOrderAddress } from '../src/features/work/work';
import { t } from '../src/shared/i18n/fa';
import type { SampleApi } from './api';
import { onPage } from './open';
import * as sample from './sample';

interface Screen {
  /** The picture's file name, before the width: `home` becomes `home-phone.png`. */
  name: string;
  path: string;
  api: SampleApi;
  /** Something the page shows only once its data has loaded; null for the login. */
  shows: string | null;
}

/** Shown on a work order's page only once it has loaded. */
const rows = t('workOrder.rows');

// The app's pages (ADR 0028, ADR 0049). A page added to the app is added here too.
const screens: Screen[] = [
  { name: 'login', path: '/login', api: { signedIn: false }, shows: null },
  // He is owed; a late work order, one with pieces back for rework, a fresh one, and three done.
  { name: 'home', path: '/', api: { signedIn: true }, shows: t('work.workOrder', { number: '۲۸' }) },
  // An advance larger than the work so far: his debt, and the line that says how it is paid back.
  { name: 'home-debt', path: '/', api: { signedIn: true, account: sample.owes }, shows: t('home.owes') },
  // Nothing either way, and nothing with him.
  {
    name: 'home-even',
    path: '/',
    api: { signedIn: true, account: sample.even, work: sample.workDone },
    shows: t('home.noWork'),
  },
  // Every work order of his: those with him, the soonest due first, then those all back (10.4c).
  { name: 'work', path: '/work', api: { signedIn: true }, shows: t('work.done') },
  // A check corrected with the office's reason, pieces back for rework, ten taken back from him.
  { name: 'work-order', path: workOrderAddress(sample.workOrderOf(33).id), api: { signedIn: true }, shows: rows },
  // Cancelled, with the office's reason.
  {
    name: 'work-order-cancelled',
    path: workOrderAddress(sample.workOrderOf(25).id),
    api: { signedIn: true },
    shows: rows,
  },
  // Settled, with two credits, one of them taken back with the office's reason.
  {
    name: 'work-order-settled',
    path: workOrderAddress(sample.workOrderOf(31).id),
    api: { signedIn: true },
    shows: t('workOrder.payWithCredits'),
  },
  // His account (10.4e): the balance from settlement 3, every entry the newest first with a payment, a
  // deduction, a credit and a corrected check taken back, and both settlements at their places.
  { name: 'account', path: accountAddress, api: { signedIn: true }, shows: t('account.settlement', { number: '۳' }) },
  // Before his first settlement, and in debt: the whole account's two sums.
  {
    name: 'account-start',
    path: accountAddress,
    api: { signedIn: true, account: sample.start },
    shows: t('account.earnedAll'),
  },
  // Settlement 3's receipt: its work order, what it came to, his balance that day, and that it moves no money.
  { name: 'settlement', path: settlementAddress(3), api: { signedIn: true }, shows: t('settlement.sum') },
];

for (const screen of screens) {
  test(screen.name, async ({ page }) => {
    await onPage(page, screen.path, screen.api, screen.shows, async () => {
      await expect(page).toHaveScreenshot(`${screen.name}.png`, { fullPage: true });
    });
  });
}
