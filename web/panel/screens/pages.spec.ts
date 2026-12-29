import { expect, test } from '@playwright/test';
import { helpAddress, topicAddress } from '../src/features/help/help';
import { accountAddress } from '../src/features/ledger/account';
import { expenseCategoriesAddress } from '../src/features/money/categories';
import { moneyAccountAddress, moneyAddress } from '../src/features/money/money';
import { spendingAddress } from '../src/features/money/spending';
import { addressOf, jobTitle } from '../src/features/production/issueSteps';
import { modelTitle } from '../src/features/production/orderForm';
import { receiveAddress, workOrderAddress } from '../src/features/production/receiveSteps';
import { t } from '../src/shared/i18n/fa';
import { answerApi } from './api';
import { waitUntilLoaded } from './open';
import * as sample from './sample';

interface Screen {
  /** The picture's file name, before the width: `models` becomes `models-phone.png`. */
  name: string;
  path: string;
  signedIn?: boolean;
  /**
   * Something from the sample data the page shows only once its data has loaded. Null only for a
   * page that loads none, which waits for its main heading instead.
   */
  shows: string | null;
}

// The main pages of the panel (ADR 0028). A page added to the panel is added here too.
const screens: Screen[] = [
  { name: 'login', path: '/login', signedIn: false, shows: null },
  // The late work orders' card, what is running out and what was not recorded, the last to be drawn (2.11b, 6.2b, 7.3c).
  { name: 'dashboard', path: '/', shows: sample.expenseCategories[3]!.name },
  { name: 'orders', path: '/orders', shows: modelTitle(sample.orderList[1]!.product) },
  // A model to pick: the picker's first search has answered.
  { name: 'order-new', path: '/orders/new', shows: modelTitle(sample.modelList[0]!) },
  { name: 'order', path: `/orders/${sample.order.id}`, shows: t('order.title', { number: '۱۴' }) },
  // Not yet started: its bags are still typed (ADR 0003 point 11).
  { name: 'order-open', path: `/orders/${sample.unstartedOrder.id}`, shows: t('order.title', { number: '۱۵' }) },
  // The same of a model with no sizes: one number (2.12).
  { name: 'order-plain', path: `/orders/${sample.plainOrder.id}`, shows: t('order.title', { number: '۱۶' }) },
  // Issuing work (2.9): a contractor to pick, his jobs and his work out, the count of the first job.
  { name: 'issue', path: '/work-orders/new', shows: sample.contractorList[0]!.fullName },
  {
    name: 'issue-jobs',
    path: addressOf('job', { contractor: sample.contractorDetails.id }),
    shows: jobTitle(sample.jobs.jobs[0]!.part, sample.jobs.jobs[0]!.product),
  },
  {
    name: 'issue-count',
    path: addressOf('count', {
      contractor: sample.contractorDetails.id,
      order: sample.jobs.jobs[0]!.order.id,
      part: sample.jobs.jobs[0]!.part.id,
    }),
    shows: t('issue.countHint', { left: '۶۰' }),
  },
  // Receiving work (2.9b): who has work, his work orders, the counts of one, and its own page.
  { name: 'receive', path: receiveAddress.who, shows: sample.contractorList[4]!.fullName },
  {
    name: 'receive-which',
    path: receiveAddress.which(sample.contractorDetails.id),
    shows: t('issue.workOrder', { number: '۲۴' }),
  },
  {
    name: 'receive-count',
    path: receiveAddress.count(sample.workOrder.id),
    shows: t('receive.workOrderOf', { number: '۳۱', name: sample.contractorDetails.fullName }),
  },
  {
    name: 'work-order',
    path: workOrderAddress(sample.workOrder.id),
    shows: t('workOrder.title', { number: '۳۱' }),
  },
  // The contractors' reports (2.11b), one picture per tab: a row of each has loaded.
  { name: 'reports-work-out', path: '/reports/work-out', shows: t('issue.workOrder', { number: '۳۳' }) },
  { name: 'reports-balances', path: '/reports/balances', shows: sample.balances.contractors[3]!.contractor.fullName },
  { name: 'reports-quality', path: '/reports/quality', shows: sample.quality[3]!.contractor.fullName },
  // The workshop's own accounts (7.1b): the list with what is in all; one with a row of each kind; one below zero, whose
  // opening balance can be written; and the new one's form, which loads nothing.
  { name: 'money', path: moneyAddress, shows: sample.moneyAccounts[0]!.name },
  {
    name: 'money-account',
    path: moneyAccountAddress(sample.moneyAccounts[0]!.id),
    shows: sample.moneyAccounts[0]!.name,
  },
  {
    name: 'money-account-below-zero',
    path: moneyAccountAddress(sample.moneyAccounts[2]!.id),
    shows: t('moneyAccount.openingWrite'),
  },
  // What each month cost (7.3b): this month so far, its rent not recorded (7.3c), beside the one its accounts were added in
  // the middle of.
  { name: 'money-spending', path: spendingAddress, shows: sample.expenseCategories[2]!.name },
  // What its money goes on (7.3): three of every month with their day (7.3c), one switched off, and the two that are no
  // ordinary expense last.
  { name: 'money-categories', path: expenseCategoriesAddress, shows: sample.expenseCategories[8]!.name },
  { name: 'money-account-new', path: `${moneyAddress}/new`, shows: null },
  { name: 'models', path: '/models', shows: sample.modelList[2]!.name },
  { name: 'model', path: `/models/${sample.model.id}`, shows: sample.model.name },
  // The category's own box: its list has loaded.
  { name: 'model-new', path: '/models/new', shows: t('model.category') },
  // The store's first page (11.4h): its places with a photo, empty, not in the store yet and switched off.
  { name: 'store-page', path: '/store', shows: sample.storePage.groups[0]!.name },
  // What the workshop buys and uses up (6.1); the new one's form loads nothing.
  { name: 'materials', path: '/materials', shows: sample.materialList[0]!.name },
  // Its rows have loaded (6.2b); and one nothing was written for yet, whose unit can still be changed.
  { name: 'material', path: `/materials/${sample.materialList[1]!.id}`, shows: t('stock.onHand') },
  { name: 'material-uncounted', path: `/materials/${sample.materialList[3]!.id}`, shows: t('movements.empty') },
  { name: 'material-new', path: '/materials/new', shows: null },
  { name: 'lists', path: '/lists/fabrics', shows: sample.fabrics[0]!.name },
  { name: 'lists-prints', path: '/lists/prints', shows: sample.prints[0]!.name },
  { name: 'stages', path: '/stages', shows: sample.stages[0]!.name },
  { name: 'contractors', path: '/contractors', shows: sample.contractorList[0]!.fullName },
  { name: 'contractor', path: `/contractors/${sample.contractorDetails.id}`, shows: sample.contractorDetails.fullName },
  // His account (2.10), the ledger folded; open, it is in account.spec.ts.
  { name: 'account', path: accountAddress(sample.contractorDetails.id), shows: t('account.ledger') },
  // A stage to tick: the stages have loaded.
  { name: 'contractor-new', path: '/contractors/new', shows: sample.stages[0]!.name },
  // Who made a save: the history itself has loaded, not only its heading.
  {
    name: 'contractor-history',
    path: `/contractors/${sample.contractorDetails.id}/history`,
    shows: sample.contractorHistory.saves[1]!.by!,
  },
  { name: 'workers', path: '/workers', shows: sample.workerList[0]!.fullName },
  { name: 'worker', path: `/workers/${sample.workerDetails.id}`, shows: sample.workerDetails.fullName },
  { name: 'users', path: '/users', shows: sample.users[2]!.fullName },
  // The owner's SMS page (10.1d): the messages have loaded, one of each state; and one group that
  // is off, with what the list says over it.
  { name: 'sms', path: '/sms', shows: t('sms.state.notDelivered') },
  {
    name: 'sms-group-off',
    path: '/sms?group=contractor_money',
    shows: t('sms.state.unknown'),
  },
  // The how-to (3.5b): its list, a piece, and one only the owner and the manager do. No data to wait for.
  { name: 'help', path: helpAddress, shows: null },
  { name: 'help-piece', path: topicAddress('give-work'), shows: null },
  // A question typed (3.11): what the search finds, and the assistant's button with what not to write.
  { name: 'help-search', path: `${helpAddress}?q=${encodeURIComponent(sample.asked.question)}`, shows: t('help.ask') },
  { name: 'help-managers', path: topicAddress('correct-delivery'), shows: null },
];

for (const screen of screens) {
  test(screen.name, async ({ page }) => {
    const pageErrors: string[] = [];
    page.on('pageerror', (error) => pageErrors.push(error.message));
    await page.clock.setFixedTime(sample.now);
    const unanswered = await answerApi(page, { signedIn: screen.signedIn ?? true });

    try {
      await page.goto(screen.path);
      await waitUntilLoaded(page, screen.shows);
    } finally {
      // The cause, when there is one, is reported instead of its symptom (a page that never
      // showed its data), with the request or the error named.
      expect(unanswered, `requests the sample API has no answer for: ${unanswered.join(', ')}`).toEqual([]);
      expect(pageErrors, `errors thrown in the page: ${pageErrors.join(' | ')}`).toEqual([]);
    }

    await expect(page).toHaveScreenshot(`${screen.name}.png`, { fullPage: true });
  });
}
