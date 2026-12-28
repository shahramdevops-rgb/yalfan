import { expect, test, type Page } from '@playwright/test';
import { accountAddress } from '../src/features/ledger/account';
import { formatRial } from '@yalfan/shared/format/money';
import { moneyAddress } from '../src/features/money/money';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage, onWholePixel } from './open';
import * as sample from './sample';

// Behaviour tests of a contractor's account (task 2.10, ADR 0039): the ledger and its sums, a payment, an
// advance and a deduction recorded with their summary first, an entry taken back, and a page that
// has gone stale; and settling his finished work orders (task 2.10b, ADR 0040). The names are one word
// each, which is how scripts/check.ps1 names a failed one.

const { account } = sample;
const him = account.contractor.fullName;
const path = accountAddress(account.contractor.id);
const title = t('account.title', { name: him });

type Kind = 'payment' | 'advance' | 'deduction';
const kindName = (kind: Kind) => t(`account.kind.${kind}`);

const openPay = (page: Page) => page.getByRole('button', { name: t('pay.open') });
const payForm = (page: Page) => page.getByRole('form', { name: t('pay.title', { name: him }) });
const amountField = (page: Page) => payForm(page).getByLabel(new RegExp(`^${t('pay.amount')} `));
const dayList = (page: Page) => payForm(page).getByLabel(t('date.day'));
const kindChip = (page: Page, kind: Kind) => payForm(page).getByRole('button', { name: kindName(kind), exact: true });
/** The workshop's accounts a payment can leave, and the last payment's (7.1c). */
const [melat, saman] = sample.paymentAccounts(sample.moneyAccounts).accounts as [
  { id: string; name: string },
  { id: string; name: string },
];
const fromChip = (page: Page, name: string) => payForm(page).getByRole('button', { name, exact: true });
const save = (page: Page, kind: Kind) =>
  payForm(page).getByRole('button', { name: t('pay.save', { kind: kindName(kind) }) });
const question = (page: Page) => page.getByRole('alertdialog');
const confirm = (page: Page, label: 'pay.save' | 'pay.saveAnyway', kind: Kind) =>
  question(page).getByRole('button', { name: t(label, { kind: kindName(kind) }), exact: true });
const cancel = (page: Page) => question(page).getByRole('button', { name: t('dialog.cancel') });
const ledgerButton = (page: Page, count: string) =>
  page.getByRole('button', { name: t('account.openLedger', { count }) });
const closeLedger = (page: Page) => page.getByRole('button', { name: t('account.closeLedger') });
const rows = (page: Page) => page.getByRole('table').getByRole('row');
const figure = (page: Page, amount: number) => page.getByRole('definition').filter({ hasText: formatRial(amount) });
const changed = (page: Page) => page.getByText(t('account.changed'));
const printStatement = (page: Page) => page.getByRole('button', { name: t('statement.print') });
const printReceipt = (page: Page, number: string) =>
  page.getByRole('button', { name: t('receipt.printLabel', { number }) });

/** «برگشت زدن» of the payment, the last entry but for what a test adds; one copy of a row is drawn. */
const takeBackPayment = (page: Page) =>
  page
    .getByRole('button', {
      name: t('account.takeBackLabel', { title: kindName('payment'), date: '۴ آذر ۱۴۰۵' }),
      exact: true,
    })
    .filter({ visible: true });
const takeBackDialog = (page: Page) =>
  page.getByRole('dialog', { name: t('account.takeBackTitle', { title: kindName('payment') }) });
const takeBackReason = (page: Page) => page.getByLabel(t('account.takeBackReason'));
const takeBackSave = (page: Page) =>
  takeBackDialog(page).getByRole('button', { name: t('account.takeBackSave', { title: kindName('payment') }) });

/** What was sent to the account, in order: the path's last word and the body. */
function recordWrites(page: Page): unknown[] {
  const sent: unknown[] = [];
  page.on('request', (request) => {
    const address = new URL(request.url()).pathname;
    if (request.method() === 'POST' && address.startsWith('/panel/ledger/')) {
      sent.push([address.split('/').at(-1), request.postDataJSON()]);
    }
  });
  return sent;
}

/** Answers the account as something else: no IBAN, in debt, an entry more. */
async function answerAccount(page: Page, change: Partial<typeof account>) {
  await page.route(`**/panel/ledger/contractors/${account.contractor.id}`, (route) =>
    route.fulfill({ json: { ...account, ...change } }),
  );
}

/** Answers which of the workshop's accounts a payment can leave as something else. */
async function answerAccounts(page: Page, accounts: { id: string; name: string }[], lastPaidFrom: string | null) {
  await page.route('**/panel/ledger/payment-accounts', (route) => route.fulfill({ json: { accounts, lastPaidFrom } }));
}

/** Answers one write with a refusal. */
async function refuse(page: Page, to: string, status: number, code: string) {
  await page.route(to, (route) => route.fulfill({ status, json: { code } }));
}

/** Holds one write until it is let go, then answers it. */
async function hold(page: Page, to: string, answer?: { status: number; code: string }) {
  let letGo = () => {};
  const held = new Promise<void>((resolve) => (letGo = resolve));
  await page.route(to, async (route) => {
    await held;
    await (answer ? route.fulfill({ status: answer.status, json: { code: answer.code } }) : route.fallback());
  });
  return () => letGo();
}

/** Answers the session as someone of another role. */
async function signedInAs(page: Page, role: 'manager' | 'operator') {
  await page.route('**/panel/auth/refresh', (route) =>
    route.fulfill({ json: { ...sample.session, user: { ...sample.session.user, role } } }),
  );
  await page.route('**/panel/auth/me', (route) => route.fulfill({ json: { ...sample.owner, role } }));
}

/** The payment's form with an amount, sent up to its summary. */
async function askPayment(page: Page, amount: string) {
  await openPay(page).click();
  await amountField(page).fill(amount);
  await save(page, 'payment').click();
}

const noIban = { contractor: { ...account.contractor, maskedIban: null } };

// Settling (task 2.10b, ADR 0040): his account once settling has started, work orders 33 and 35 finished.
const { settling } = sample;
const settleCard = (page: Page) => page.getByRole('region', { name: t('settle.title') });
const settlementsCard = (page: Page) => page.getByRole('region', { name: t('settle.settlements') });
const settleTitle = (page: Page) => settleCard(page).getByRole('heading', { name: t('settle.title') });
const tick = (page: Page, number: string) =>
  settleCard(page).getByRole('checkbox', { name: new RegExp(`^${t('workOrder.title', { number })}`) });
const settleButton = (page: Page, count: string) =>
  settleCard(page).getByRole('button', { name: t('settle.save', { count }) });
const settleConfirm = (page: Page, count: string) =>
  question(page).getByRole('button', { name: t('settle.save', { count }) });
const tickedSum = (page: Page) =>
  settleCard(page)
    .locator('div', { hasText: t('settle.sum') })
    .last();
const both = {
  workOrders: [
    { id: settling.unsettledWorkOrders[1]!.id, revision: 2 },
    { id: settling.unsettledWorkOrders[2]!.id, revision: 3 },
  ],
};

/**
 * Answers his account as `settling` and settles as the API would, the answer held until it is let go
 * when asked; `answer` changes what the account reads from then on.
 */
async function settlingApi(page: Page, from: typeof account = settling) {
  let now = from;
  let held: Promise<void> | null = null;
  await page.route(`**/panel/ledger/contractors/${account.contractor.id}`, (route) => route.fulfill({ json: now }));
  await page.route('**/settlements', async (route) => {
    await held;
    const { workOrders } = route.request().postDataJSON() as { workOrders: { id: string }[] };
    now = sample.settled(
      now,
      workOrders.map((each) => each.id),
    );
    await route.fulfill({ json: now });
  });
  return {
    answer: (next: typeof account) => (now = next),
    hold: () => {
      let letGo = () => {};
      held = new Promise<void>((resolve) => (letGo = resolve));
      return () => letGo();
    },
  };
}

test.describe('one width', () => {
  test.skip(({ isMobile }) => isMobile, 'behaviour without a picture: one width is enough');

  test('account-ledger', async ({ page }) => {
    await onPage(page, path, title, async () => {
      // Folded until it is asked for; then the last entry first, and the sums at the end.
      await expect(page.getByRole('table')).toHaveCount(0);
      await ledgerButton(page, '۱۰').click();
      await expect(rows(page)).toHaveCount(12);
      await expect(rows(page).nth(1)).toContainText(kindName('payment'));
      await expect(rows(page).nth(1)).toContainText('۱۴۰۵۰۹۰۳۱۲۰۰۴۵۷');
      await expect(rows(page).nth(1)).toContainText(formatRial(5_000_000));
      await expect(rows(page).nth(10)).toContainText(formatRial(50_000_000));
      await expect(rows(page).nth(10)).toContainText(t('workOrder.reversed'));
      await expect(rows(page).nth(10)).toContainText(t('account.debt'));

      // Net of what was taken back: the same three figures as at the top, earned − taken = balance.
      const sums = rows(page).last();
      await expect(sums.getByRole('rowheader', { name: t('account.sum') })).toBeVisible();
      for (const amount of [22_400_000, 17_400_000, 5_000_000]) {
        await expect(sums.getByText(formatRial(amount), { exact: true })).toBeVisible();
        await expect(figure(page, amount)).toHaveCount(1);
      }

      // Work opens its work order, and a credit the one it makes right.
      await expect(page.getByRole('link', { name: t('account.workOf', { number: '۳۱' }) })).toHaveAttribute(
        'href',
        `/work-orders/${sample.workOrder.id}`,
      );
      await expect(page.getByRole('link', { name: t('account.creditOf', { number: '۲۴' }) })).toBeVisible();

      await closeLedger(page).click();
      await expect(page.getByRole('table')).toHaveCount(0);
    });
  });

  test('account-card', async ({ page }) => {
    await onPage(page, `/contractors/${account.contractor.id}`, him, async () => {
      await expect(page.getByText(t('account.owed', { name: him }))).toBeVisible();
      await expect(page.getByText(formatRial(5_000_000))).toBeVisible();
      await page.getByRole('link', { name: t('account.open') }).click();
      await expect(page).toHaveURL(new RegExp(`${path}$`));
      await expect(page.getByRole('heading', { level: 1, name: title })).toBeVisible();
    });
  });

  test('pay-keyboard', async ({ page }) => {
    const sent = recordWrites(page);

    const steps = async () => {
      await openPay(page).focus();
      await page.keyboard.press('Enter');

      // He is owed, so it starts as a payment, with the amount empty and the focus on it.
      await expect(kindChip(page, 'payment')).toHaveAttribute('aria-pressed', 'true');
      await expect(amountField(page)).toBeFocused();
      await expect(amountField(page)).toHaveValue('');
      await page.keyboard.press('Escape');
      await expect(openPay(page)).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(fromChip(page, melat.name)).toBeVisible();

      // Through to the button with Enter alone: an amount left out is refused, and nothing is asked.
      for (let field = 0; field < 6; field++) {
        await page.keyboard.press('Enter');
      }
      await expect(save(page, 'payment')).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('pay.amountMissing'))).toBeVisible();
      await expect(amountField(page)).toBeFocused();
      await expect(question(page)).toHaveCount(0);

      await page.keyboard.type('۳۰۰۰۰۰۰');
      await page.keyboard.press('Enter');
      // The account the last payment left is ticked, so Enter goes past it.
      await expect(fromChip(page, melat.name)).toHaveAttribute('aria-pressed', 'true');
      await expect(fromChip(page, melat.name)).toBeFocused();
      await page.keyboard.press('Enter');
      await page.keyboard.type('۱۲۳ ۴۵۶');
      // The day, month and year are today's.
      for (let field = 0; field < 4; field++) {
        await page.keyboard.press('Enter');
      }
      await expect(save(page, 'payment')).toBeFocused();
      await page.keyboard.press('Enter');

      // The summary: the pieces out for rework, so it is paid all the same, and what is left after it.
      await expect(question(page)).toContainText(him);
      await expect(question(page)).toContainText(formatRial(3_000_000));
      await expect(question(page)).toContainText('سیصد هزار تومان');
      await expect(question(page)).toContainText('•••• ۲۰۰۲');
      await expect(question(page)).toContainText('۱۲۳ ۴۵۶');
      await expect(question(page)).toContainText(melat.name);
      await expect(question(page)).toContainText(t('account.reworkNote', { name: him, count: '۱۰' }));
      await expect(question(page)).toContainText(formatRial(2_000_000));
      await expect(confirm(page, 'pay.saveAnyway', 'payment')).toBeVisible();

      // «انصراف» has the focus, so an Enter from habit records nothing and loses nothing typed.
      await expect(cancel(page)).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(question(page)).toHaveCount(0);
      await expect(save(page, 'payment')).toBeFocused();
      await expect(amountField(page)).toHaveValue('۳٬۰۰۰٬۰۰۰');
      expect(sent).toEqual([]);

      await page.keyboard.press('Enter');
      await page.keyboard.press('Shift+Tab');
      await expect(confirm(page, 'pay.saveAnyway', 'payment')).toBeFocused();
      await page.keyboard.press('Enter');

      await expect(page.getByText(t('pay.done', { kind: kindName('payment') }))).toBeVisible();
      await expect(payForm(page)).toHaveCount(0);
      await expect(openPay(page)).toBeFocused();
      await expect(figure(page, 2_000_000)).toBeVisible();
      await expect(ledgerButton(page, '۱۱')).toBeVisible();
      await expect(changed(page)).toHaveCount(0);
      expect(sent).toEqual([
        [
          'transfers',
          {
            revision: 9,
            kind: 'payment',
            amount: 3_000_000,
            fromAccountId: melat.id,
            paidOn: sample.today,
            bankReference: '۱۲۳ ۴۵۶',
          },
        ],
      ]);
    };
    await onPage(page, path, title, steps, () => signedInAs(page, 'operator'));
  });

  test('pay-all', async ({ page }) => {
    await onPage(page, path, title, async () => {
      await openPay(page).click();
      await page.getByRole('button', { name: t('pay.all') }).click();
      await expect(amountField(page)).toHaveValue('۵٬۰۰۰٬۰۰۰');
      await expect(page.getByText(t('pay.beyond', { name: him }))).toHaveCount(0);

      // One zero too many is his debt, said as it is typed and again in the summary.
      await amountField(page).fill('50000000');
      await expect(payForm(page).getByText(t('pay.beyond', { name: him }))).toBeVisible();
      await expect(payForm(page).getByText(formatRial(45_000_000))).toBeVisible();
      await save(page, 'payment').click();
      await expect(question(page)).toContainText(t('pay.beyond', { name: him }));
      await expect(question(page)).toContainText(t('account.owes', { name: him }));
      await page.keyboard.press('Escape');

      // «همهٔ طلب» is a payment's only: an advance is paid ahead, and measured against nothing.
      await kindChip(page, 'advance').click();
      await expect(page.getByRole('button', { name: t('pay.all') })).toHaveCount(0);
      await expect(page.getByText(t('pay.beyond', { name: him }))).toHaveCount(0);
      await expect(page.getByText(t('pay.advanceHint'))).toBeVisible();
    });
  });

  test('pay-advance', async ({ page }) => {
    const sent = recordWrites(page);
    const steps = async () => {
      // He owes: it starts as an advance, with no word about what he is owed.
      await expect(page.getByText(t('account.debtNote'))).toBeVisible();
      await expect(page.getByText(t('account.owes', { name: him }))).toBeVisible();
      await openPay(page).click();
      await expect(kindChip(page, 'advance')).toHaveAttribute('aria-pressed', 'true');
      await amountField(page).fill('2000000');
      await save(page, 'advance').click();
      await confirm(page, 'pay.save', 'advance').click();
      await expect(payForm(page)).toHaveCount(0);
      expect(sent).toEqual([
        [
          'transfers',
          {
            revision: 9,
            kind: 'advance',
            amount: 2_000_000,
            fromAccountId: melat.id,
            paidOn: sample.today,
            bankReference: null,
          },
        ],
      ]);
    };
    await onPage(page, path, title, steps, () => answerAccount(page, { balance: -700_000, reworkOutstanding: 0 }));
  });

  test('pay-day', async ({ page }) => {
    const sent = recordWrites(page);
    await onPage(page, path, title, async () => {
      await openPay(page).click();
      await amountField(page).fill('1000000');

      // Tomorrow is not sent yet, and said so before anything is asked.
      await dayList(page).selectOption('5');
      await save(page, 'payment').click();
      await expect(page.getByText(errorMessage('ledger.paid_on_future'))).toBeVisible();
      await expect(dayList(page)).toBeFocused();

      await payForm(page).getByLabel(t('date.month')).selectOption('7');
      await save(page, 'payment').click();
      await expect(page.getByText(errorMessage('ledger.paid_on_too_old'))).toBeVisible();
      await expect(question(page)).toHaveCount(0);

      // Escape in the form closes it, and the day is today's again when it is opened.
      await amountField(page).press('Escape');
      await openPay(page).click();
      await expect(dayList(page)).toHaveValue('4');
      expect(sent).toEqual([]);
    });
  });

  test('pay-deduction', async ({ page }) => {
    const sent = recordWrites(page);
    const steps = async () => {
      // No IBAN: no money is recorded, with the way to write it; a deduction moves none.
      await expect(page.getByText(t('account.noIban', { name: him }))).toBeVisible();
      await openPay(page).click();
      await expect(kindChip(page, 'payment')).toBeFocused();
      await expect(payForm(page).getByText(t('pay.noIban', { name: him }))).toBeVisible();
      await expect(payForm(page).getByRole('link', { name: t('account.toProfile', { name: him }) })).toBeVisible();
      await expect(amountField(page)).toHaveCount(0);
      await expect(save(page, 'payment')).toHaveCount(0);

      await kindChip(page, 'deduction').click();
      await amountField(page).fill('400000');
      await save(page, 'deduction').click();
      await expect(page.getByText(t('pay.reasonMissing'))).toBeVisible();
      await expect(payForm(page).getByLabel(t('pay.reason'))).toBeFocused();
      await page.keyboard.type('یک تکهٔ خراب برگهٔ کار ۱۹');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');

      // It pays nobody, so the rework is not said and the button says only what it is.
      await expect(question(page)).toContainText(t('pay.from'));
      await expect(question(page)).not.toContainText(t('account.reworkNote', { name: him, count: '۱۰' }));
      await confirm(page, 'pay.save', 'deduction').click();
      await expect(page.getByText(t('pay.done', { kind: kindName('deduction') }))).toBeVisible();
      expect(sent).toEqual([['deductions', { revision: 9, amount: 400_000, reason: 'یک تکهٔ خراب برگهٔ کار ۱۹' }]]);
    };
    await onPage(page, path, title, steps, () => answerAccount(page, noIban));
  });

  test('pay-from', async ({ page }) => {
    const sent = recordWrites(page);
    const steps = async () => {
      // No payment left one of these yet: none is ticked, and it is asked for before anything else is.
      await openPay(page).click();
      await expect(fromChip(page, saman.name)).toHaveAttribute('aria-pressed', 'false');
      await amountField(page).fill('1000000');
      await save(page, 'payment').click();
      await expect(payForm(page).getByText(t('pay.fromMissing'))).toBeVisible();
      await expect(fromChip(page, melat.name)).toBeFocused();
      await expect(question(page)).toHaveCount(0);

      await fromChip(page, saman.name).click();
      await expect(payForm(page).getByText(t('pay.fromMissing'))).toHaveCount(0);
      await save(page, 'payment').click();
      await expect(question(page)).toContainText(saman.name);
      await expect(question(page)).not.toContainText(melat.name);
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page)).toHaveCount(0);
      expect(sent).toHaveLength(1);
      expect(sent[0]).toEqual(['transfers', expect.objectContaining({ fromAccountId: saman.id })]);

      // The next one starts with it. The ledger says it, and says nothing of a payment recorded before the accounts were.
      await openPay(page).click();
      await expect(fromChip(page, saman.name)).toHaveAttribute('aria-pressed', 'true');
      await page.keyboard.press('Escape');
      await ledgerButton(page, '۱۱').click();
      await expect(rows(page).nth(1)).toContainText(t('account.sentFrom', { name: saman.name }));
      await expect(rows(page).nth(2)).toContainText(t('account.sentFrom', { name: melat.name }));
      await expect(page.getByRole('table').getByText(/^از حساب/)).toHaveCount(2);
    };
    await onPage(page, path, title, steps, () => answerAccounts(page, [melat, saman], null));
  });

  test('pay-from-back', async ({ page }) => {
    await onPage(page, path, title, async () => {
      // Paid out of the wrong account and taken back: the next one starts with the last that stands, not with the mistake.
      await openPay(page).click();
      await amountField(page).fill('1000000');
      await fromChip(page, saman.name).click();
      await save(page, 'payment').click();
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page)).toHaveCount(0);
      await ledgerButton(page, '۱۱').click();
      await takeBackPayment(page).first().click();
      await takeBackReason(page).fill('از حساب دیگری رفته بود');
      await takeBackSave(page).click();
      await expect(takeBackDialog(page)).toHaveCount(0);
      await openPay(page).click();
      await expect(fromChip(page, melat.name)).toHaveAttribute('aria-pressed', 'true');
      await expect(fromChip(page, saman.name)).toHaveAttribute('aria-pressed', 'false');
    });
  });

  test('pay-from-one', async ({ page }) => {
    const sent = recordWrites(page);
    const steps = async () => {
      // With one account there is nothing to ask: it is only said, in the form and in the summary.
      await askPayment(page, '1000000');
      await expect(payForm(page).getByText(melat.name)).toBeVisible();
      await expect(fromChip(page, melat.name)).toHaveCount(0);
      await expect(question(page)).toContainText(melat.name);
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page)).toHaveCount(0);
      expect(sent[0]).toEqual(['transfers', expect.objectContaining({ fromAccountId: melat.id })]);
    };
    await onPage(page, path, title, steps, () => answerAccounts(page, [melat], null));
  });

  test('pay-from-none', async ({ page }) => {
    const sent = recordWrites(page);
    const steps = async () => {
      // No bank account yet: no money is recorded, and the operator is told whom to ask; a deduction moves none.
      await openPay(page).click();
      await expect(payForm(page).getByText(t('pay.noAccount'))).toBeVisible();
      await expect(payForm(page).getByText(t('pay.noAccountAsk', { page: t('moneyAccounts.title') }))).toBeVisible();
      await expect(payForm(page).getByRole('link')).toHaveCount(0);
      await expect(amountField(page)).toHaveCount(0);
      await expect(save(page, 'payment')).toHaveCount(0);
      await expect(kindChip(page, 'payment')).toBeFocused();

      await kindChip(page, 'deduction').click();
      await amountField(page).fill('400000');
      await payForm(page).getByLabel(t('pay.reason')).fill('یک تکهٔ خراب');
      await save(page, 'deduction').click();
      await confirm(page, 'pay.save', 'deduction').click();
      await expect(payForm(page)).toHaveCount(0);
      expect(sent).toHaveLength(1);

      // The owner and the manager add it themselves.
      await signedInAs(page, 'manager');
      await page.reload();
      await openPay(page).click();
      await expect(payForm(page).getByText(t('pay.noAccount'))).toBeVisible();
      await expect(payForm(page).getByText(t('pay.noAccountAsk', { page: t('moneyAccounts.title') }))).toHaveCount(0);
      await expect(
        payForm(page).getByRole('link', { name: t('pay.toAccounts', { page: t('moneyAccounts.title') }) }),
      ).toHaveAttribute('href', moneyAddress);
    };
    await onPage(page, path, title, steps, async () => {
      await signedInAs(page, 'operator');
      await answerAccounts(page, [], null);
    });
  });

  test('pay-from-unread', async ({ page }) => {
    const steps = async () => {
      // The accounts could not be read: nothing is saved without one, what was typed stays, and they are asked for again.
      await openPay(page).click();
      await amountField(page).fill('1000000');
      const failed = payForm(page).getByRole('alert');
      await expect(failed).toHaveText(errorMessage('network.unreachable'), { timeout: 10_000 });
      await expect(save(page, 'payment')).toBeDisabled();
      await page.unroute('**/panel/ledger/payment-accounts');
      await payForm(page)
        .getByRole('button', { name: t('list.retry') })
        .click();
      await expect(fromChip(page, melat.name)).toHaveAttribute('aria-pressed', 'true');
      await expect(amountField(page)).toHaveValue('۱٬۰۰۰٬۰۰۰');
      await expect(save(page, 'payment')).toBeEnabled();
      // The button pressed is gone; the focus stays in the form.
      await expect(kindChip(page, 'payment')).toBeFocused();
    };
    await onPage(page, path, title, steps, async () => {
      await page.route('**/panel/ledger/payment-accounts', (route) => route.abort());
    });
  });

  test('pay-from-gone', async ({ page }) => {
    await onPage(page, path, title, async () => {
      // Made the cash meanwhile, it is a payment's no longer: said beside the accounts, read again, with the rest kept.
      await refuse(page, '**/transfers', 404, 'ledger.payment_account_not_found');
      await askPayment(page, '1000000');
      await answerAccounts(page, [saman, { id: sample.account.contractor.id, name: 'تجارت' }], null);
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page).getByText(errorMessage('ledger.payment_account_not_found'))).toBeVisible();
      await expect(fromChip(page, melat.name)).toHaveCount(0);
      await expect(fromChip(page, saman.name)).toHaveAttribute('aria-pressed', 'false');
      await expect(fromChip(page, saman.name)).toBeFocused();
      await expect(amountField(page)).toHaveValue('۱٬۰۰۰٬۰۰۰');
      await expect(changed(page)).toHaveCount(0);
    });
  });

  test('pay-refused', async ({ page }) => {
    await onPage(page, path, title, async () => {
      // A refusal of a field is said beside it, with what was typed still there.
      await refuse(page, '**/transfers', 400, 'ledger.paid_on_too_old');
      await askPayment(page, '1000000');
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page).getByText(errorMessage('ledger.paid_on_too_old'))).toBeVisible();
      await expect(dayList(page)).toBeFocused();
      await expect(amountField(page)).toHaveValue('۱٬۰۰۰٬۰۰۰');

      await page.unroute('**/transfers');
      await refuse(page, '**/transfers', 500, 'server.unexpected');
      await save(page, 'payment').click();
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page).getByText(errorMessage('server.unexpected'))).toBeVisible();
      await expect(changed(page)).toHaveCount(0);
    });
  });

  test('pay-iban-removed', async ({ page }) => {
    await onPage(page, path, title, async () => {
      // His IBAN was removed meanwhile: the form says so, with the way to write it.
      await askPayment(page, '1000000');
      await refuse(page, '**/transfers', 422, 'ledger.iban_not_set');
      await answerAccount(page, noIban);
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page).getByText(t('pay.noIban', { name: him }))).toBeVisible();
      await expect(changed(page)).toHaveCount(0);
    });
  });

  test('pay-stale', async ({ page }) => {
    const sent = recordWrites(page);
    await onPage(page, path, title, async () => {
      // The answer is lost on the line; pressed again, the account has moved: it may be this very
      // payment, so it is not recorded twice and the ledger opens for it to be looked at.
      await page.route('**/transfers', (route) => route.abort());
      await askPayment(page, '1000000');
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page).getByText(errorMessage('network.unreachable'))).toBeVisible();

      await page.unroute('**/transfers');
      await refuse(page, '**/transfers', 409, 'ledger.account_changed');
      await answerAccount(page, sample.withEntry(account, 'payment', -1_000_000));
      await save(page, 'payment').click();
      await confirm(page, 'pay.saveAnyway', 'payment').click();

      await expect(changed(page)).toBeVisible();
      await expect(payForm(page)).toHaveCount(0);
      await expect(rows(page)).toHaveCount(13);
      await expect(rows(page).nth(1)).toContainText(formatRial(1_000_000));
      await expect(openPay(page)).toBeFocused();
      expect(sent).toHaveLength(2);

      // Opened again, it is on the account as it is now, and starts empty.
      await openPay(page).click();
      await expect(amountField(page)).toHaveValue('');
    });
  });

  test('pay-reconnected', async ({ page }) => {
    const sent = recordWrites(page);
    await onPage(page, path, title, async () => {
      // The line drops with the answer, and the account is read again by itself when it is back: the
      // form closes and the ledger opens, so the payment is seen before it is typed again.
      await page.route('**/transfers', (route) => route.abort());
      await askPayment(page, '1000000');
      await confirm(page, 'pay.saveAnyway', 'payment').click();
      await expect(payForm(page).getByText(errorMessage('network.unreachable'))).toBeVisible();
      await answerAccount(page, sample.withEntry(account, 'payment', -1_000_000));
      await page.evaluate(() => {
        window.dispatchEvent(new Event('offline'));
        window.dispatchEvent(new Event('online'));
      });

      await expect(changed(page)).toBeVisible();
      await expect(payForm(page)).toHaveCount(0);
      await expect(rows(page)).toHaveCount(13);
      await expect(openPay(page)).toBeFocused();
      expect(sent).toHaveLength(1);
    });
  });

  test('pay-once', async ({ page }) => {
    const sent = recordWrites(page);
    await onPage(page, path, title, async () => {
      // While it is saved nothing else is opened and nothing is sent twice.
      const letGo = await hold(page, '**/transfers');
      await ledgerButton(page, '۱۰').click();
      await askPayment(page, '1000000');
      await confirm(page, 'pay.saveAnyway', 'payment').dblclick();
      await expect(question(page)).toHaveCount(0);
      await expect(save(page, 'payment')).toBeDisabled();
      await expect(takeBackPayment(page)).toBeDisabled();
      // Nor printed, since the paper would say what the save may change (2.10c).
      await expect(printStatement(page)).toBeDisabled();
      await page.keyboard.press('Escape');
      await expect(payForm(page)).toBeVisible();
      letGo();
      await expect(payForm(page)).toHaveCount(0);
      await expect(takeBackPayment(page).first()).toBeEnabled();
      expect(sent).toHaveLength(1);
    });
  });

  test('take-back-keyboard', async ({ page }) => {
    const sent = recordWrites(page);
    const steps = async () => {
      await ledgerButton(page, '۱۰').click();
      await takeBackPayment(page).focus();
      await page.keyboard.press('Enter');
      await expect(takeBackReason(page)).toBeFocused();
      await expect(takeBackDialog(page)).toContainText(formatRial(12_000_000));
      await expect(takeBackDialog(page)).toContainText(formatRial(17_000_000));

      // Escape takes nothing back and gives the focus back; no reason is refused.
      await page.keyboard.press('Escape');
      await expect(takeBackDialog(page)).toHaveCount(0);
      await expect(takeBackPayment(page)).toBeFocused();
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(takeBackSave(page)).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(takeBackDialog(page).getByText(t('workOrder.reasonMissing'))).toBeVisible();
      await expect(takeBackReason(page)).toBeFocused();
      expect(sent).toEqual([]);

      await page.keyboard.type('مبلغ اشتباه بود');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');
      await expect(takeBackDialog(page)).toHaveCount(0);
      await expect(page.getByText(t('account.takenBack', { title: kindName('payment') }))).toBeVisible();

      // Both stay: the entry struck out, its reversal above it, and the balance as before it.
      await expect(rows(page)).toHaveCount(13);
      await expect(rows(page).nth(1)).toContainText(t('workOrder.reason', { reason: 'مبلغ اشتباه بود' }));
      await expect(rows(page).nth(2)).toContainText(t('workOrder.reversed'));
      await expect(takeBackPayment(page)).toHaveCount(0);
      await expect(closeLedger(page)).toBeFocused();
      await expect(figure(page, 17_000_000)).toBeVisible();
      await expect(changed(page)).toHaveCount(0);
      expect(sent).toEqual([['reversal', { revision: 9, reason: 'مبلغ اشتباه بود' }]]);
    };
    await onPage(page, path, title, steps, () => signedInAs(page, 'manager'));
  });

  test('take-back-offered', async ({ page }) => {
    await onPage(page, path, title, async () => {
      // Only a typed entry that stands: the right advance, two credits, the deduction and the payment.
      await ledgerButton(page, '۱۰').click();
      await expect(page.getByRole('table').getByRole('button')).toHaveCount(5);
    });
  });

  test('take-back-operator', async ({ page }) => {
    const steps = async () => {
      // The operator reads the ledger and records in the account, and takes nothing back.
      await ledgerButton(page, '۱۰').click();
      await expect(rows(page)).toHaveCount(12);
      await expect(page.getByRole('table').getByRole('button')).toHaveCount(0);
      await expect(openPay(page)).toBeVisible();
    };
    await onPage(page, path, title, steps, () => signedInAs(page, 'operator'));
  });

  test('take-back-stale', async ({ page }) => {
    await onPage(page, path, title, async () => {
      await ledgerButton(page, '۱۰').click();
      await takeBackPayment(page).click();
      await takeBackReason(page).fill('اشتباه بود');
      await refuse(page, '**/reversal', 409, 'ledger.account_changed');
      const reverses = account.entries.at(-1)!.id;
      await answerAccount(page, sample.withEntry(account, 'payment', 12_000_000, { reverses, reason: 'اشتباه بود' }));
      await takeBackSave(page).click();

      await expect(page.getByRole('dialog')).toHaveCount(0);
      await expect(changed(page)).toBeVisible();
      await expect(rows(page)).toHaveCount(13);
      await expect(closeLedger(page)).toBeFocused();
    });
  });

  test('take-back-held', async ({ page }) => {
    await onPage(page, path, title, async () => {
      // While it is saved the dialog stays, whatever is pressed, so its refusal is seen.
      const letGo = await hold(page, '**/reversal', { status: 422, code: 'ledger.work_entry_not_reversible' });
      await ledgerButton(page, '۱۰').click();
      await takeBackPayment(page).click();
      await takeBackReason(page).fill('اشتباه بود');
      await takeBackSave(page).click();
      for (let press = 0; press < 3; press++) {
        await page.keyboard.press('Escape');
      }
      await expect(takeBackDialog(page)).toBeVisible();
      letGo();
      await expect(takeBackDialog(page).getByText(errorMessage('ledger.work_entry_not_reversible'))).toBeVisible();
      await page.keyboard.press('Escape');
      await expect(takeBackDialog(page)).toHaveCount(0);
    });
  });

  test('settle-keyboard', async ({ page }) => {
    const sent = recordWrites(page);
    const steps = async () => {
      // The finished ones ticked, the one with pieces out not, with why and the way to its page.
      await expect(tick(page, '۳۳')).toBeChecked();
      await expect(tick(page, '۳۵')).toBeChecked();
      await expect(tick(page, '۳۱')).not.toBeChecked();
      await expect(tick(page, '۳۱')).toBeDisabled();
      await expect(settleCard(page)).toContainText(t('settle.outWithRework', { count: '۴۰', rework: '۱۰' }));
      await expect(settleCard(page).getByRole('link', { name: t('settle.see', { number: '۳۱' }) })).toHaveAttribute(
        'href',
        `/work-orders/${account.unsettledWorkOrders[0]!.id}`,
      );
      await expect(tick(page, '۳۳')).toHaveAccessibleName('برگهٔ کار ۳۳ · تنه، ۱۰۲ · کیف مدرسه‌ای دو زیپ');
      await expect(tick(page, '۳۵')).toHaveAccessibleDescription(
        t('settle.piecesRejected', { count: '۱۸', rejected: '۲' }),
      );
      await expect(tickedSum(page)).toContainText(formatRial(5_700_000));

      // Space unticks and ticks again; the sum and the button follow.
      await tick(page, '۳۵').focus();
      await page.keyboard.press('Space');
      await expect(tickedSum(page)).toContainText(formatRial(3_000_000));
      await expect(settleButton(page, '۱')).toBeVisible();
      await page.keyboard.press('Space');
      await page.keyboard.press('Tab');
      await expect(settleButton(page, '۲')).toBeFocused();

      // Both unticked: the button waits and says why, and the sum is nothing.
      await tick(page, '۳۳').uncheck();
      await tick(page, '۳۵').uncheck();
      await expect(settleCard(page).getByRole('button', { name: t('settle.noneTicked') })).toBeDisabled();
      await expect(tickedSum(page)).toContainText(formatRial(0));
      await tick(page, '۳۳').check();
      await tick(page, '۳۵').check();
      await settleButton(page, '۲').focus();

      // The question: which, what they earned, the balance it leaves as it is; «انصراف» has the focus.
      await page.keyboard.press('Enter');
      await expect(question(page)).toContainText(t('settle.askTitle', { count: '۲', name: him }));
      await expect(question(page)).toContainText('برگهٔ کار ۳۳ · تنه، ۱۰۲ · کیف مدرسه‌ای دو زیپ');
      await expect(question(page)).toContainText('برگهٔ کار ۳۵ · تنه، ۱۰۴ · کیف دستی زنانه');
      await expect(question(page)).not.toContainText('برگهٔ کار ۳۱');
      await expect(question(page)).toContainText(formatRial(5_700_000));
      await expect(question(page)).toContainText(formatRial(17_900_000));
      await expect(question(page)).toContainText(t('settle.askNote'));
      await expect(cancel(page)).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(question(page)).toHaveCount(0);
      await expect(settleButton(page, '۲')).toBeFocused();
      expect(sent).toEqual([]);

      await page.keyboard.press('Enter');
      await page.keyboard.press('Shift+Tab');
      await expect(settleConfirm(page, '۲')).toBeFocused();
      await page.keyboard.press('Enter');

      // Settled under the next number, the last first; he is owed, so the payment follows, empty.
      await expect(page.getByText(t('settle.done', { number: '۸', count: '۲' }))).toBeVisible();
      await expect(amountField(page)).toBeFocused();
      await expect(amountField(page)).toHaveValue('');
      await expect(kindChip(page, 'payment')).toHaveAttribute('aria-pressed', 'true');
      await expect(settlementsCard(page).getByRole('listitem').first()).toContainText(
        t('workOrder.settled', { number: '۸' }),
      );
      await expect(settlementsCard(page).getByRole('listitem').first()).toContainText(formatRial(5_700_000));
      await expect(settlementsCard(page).getByRole('listitem').last()).toContainText(
        t('workOrder.settled', { number: '۷' }),
      );
      await expect(settleCard(page).getByRole('checkbox')).toHaveCount(1);
      await expect(settleCard(page).getByRole('button')).toHaveCount(0);
      await expect(changed(page)).toHaveCount(0);
      expect(sent).toEqual([['settlements', both]]);
    };
    await onPage(page, path, title, steps, async () => {
      await signedInAs(page, 'operator');
      await settlingApi(page);
    });
  });

  test('settle-some', async ({ page }) => {
    const sent = recordWrites(page);
    const steps = async () => {
      // One unticked stays unticked, and only the other is sent; the settled one opens its page.
      await tick(page, '۳۳').click();
      await settleButton(page, '۱').click();
      await settleConfirm(page, '۱').click();
      await expect(page.getByText(t('settle.done', { number: '۸', count: '۱' }))).toBeVisible();
      await expect(tick(page, '۳۳')).not.toBeChecked();
      await expect(settleButton(page, '۱')).toHaveCount(0);
      expect(sent).toEqual([['settlements', { workOrders: [both.workOrders[1]] }]]);
      await expect(
        settlementsCard(page).getByRole('link', { name: t('workOrder.title', { number: '۳۵' }) }),
      ).toHaveAttribute('href', `/work-orders/${both.workOrders[1]!.id}`);
    };
    await onPage(page, path, title, steps, () => settlingApi(page).then(() => undefined));
  });

  test('settle-stale', async ({ page }) => {
    const sent = recordWrites(page);
    let api: Awaited<ReturnType<typeof settlingApi>>;
    const steps = async () => {
      // The answer is lost on the line: the page says so and the button has the focus again.
      await page.route('**/settlements', (route) => route.abort());
      await settleButton(page, '۲').click();
      await settleConfirm(page, '۲').click();
      await expect(settleCard(page).getByText(errorMessage('network.unreachable'))).toBeVisible();
      await expect(settleButton(page, '۲')).toBeFocused();

      // It was saved: pressed again, the work orders have moved, so the account is read again and the
      // page says it may be this very settlement, which stands in the settlements' card.
      await page.unroute('**/settlements');
      await refuse(page, '**/settlements', 409, 'ledger.account_changed');
      api.answer(
        sample.settled(
          settling,
          both.workOrders.map((each) => each.id),
        ),
      );
      await settleButton(page, '۲').click();
      await settleConfirm(page, '۲').click();
      await expect(settleCard(page).getByText(t('settle.changed'))).toBeVisible();
      await expect(settleCard(page).getByRole('checkbox')).toHaveCount(1);
      await expect(settlementsCard(page).getByRole('listitem')).toHaveCount(2);
      await expect(payForm(page)).toHaveCount(0);
      // Nothing is left to settle, so there is no button: the focus is on the card's title.
      await expect(settleButton(page, '۲')).toHaveCount(0);
      await expect(settleTitle(page)).toBeFocused();
      expect(sent).toHaveLength(2);
    };
    await onPage(page, path, title, steps, async () => {
      api = await settlingApi(page);
    });
  });

  test('settle-reconnected', async ({ page }) => {
    let api: Awaited<ReturnType<typeof settlingApi>>;
    const steps = async () => {
      // The line drops with the answer, and the account is read again by itself when it is back: the
      // settlement it shows may be this one, so the page says so in place of the lost line.
      await page.route('**/settlements', (route) => route.abort());
      await settleButton(page, '۲').click();
      await settleConfirm(page, '۲').click();
      await expect(settleCard(page).getByText(errorMessage('network.unreachable'))).toBeVisible();
      await expect(settleButton(page, '۲')).toBeFocused();
      api.answer(
        sample.settled(
          settling,
          both.workOrders.map((each) => each.id),
        ),
      );
      await page.evaluate(() => {
        window.dispatchEvent(new Event('offline'));
        window.dispatchEvent(new Event('online'));
      });
      await expect(settleCard(page).getByText(t('settle.changed'))).toBeVisible();
      await expect(settleCard(page).getByText(errorMessage('network.unreachable'))).toHaveCount(0);
      await expect(settlementsCard(page).getByRole('listitem')).toHaveCount(2);
      // The button had the focus and is gone with the work orders it settled: the title takes it.
      await expect(settleTitle(page)).toBeFocused();
    };
    await onPage(page, path, title, steps, async () => {
      api = await settlingApi(page);
    });
  });

  test('settle-refused', async ({ page }) => {
    let api: Awaited<ReturnType<typeof settlingApi>>;
    const steps = async () => {
      // A piece of 33 went back to him meanwhile: refused, read again, and 33 waits with its reason.
      await refuse(page, '**/settlements', 422, 'production.work_order_outstanding');
      const [first, out, last] = settling.unsettledWorkOrders;
      api.answer({
        ...settling,
        unsettledWorkOrders: [
          first!,
          { ...out!, revision: 3, isSettleable: false, outstanding: 2, reworkOutstanding: 2 },
          last!,
        ],
      });
      await settleButton(page, '۲').click();
      await settleConfirm(page, '۲').click();
      await expect(settleCard(page).getByText(errorMessage('production.work_order_outstanding'))).toBeVisible();
      await expect(tick(page, '۳۳')).toBeDisabled();
      await expect(settleCard(page)).toContainText(t('settle.outWithRework', { count: '۲', rework: '۲' }));
      await expect(settleButton(page, '۱')).toBeFocused();
      await expect(tickedSum(page)).toContainText(formatRial(2_700_000));
    };
    await onPage(page, path, title, steps, async () => {
      api = await settlingApi(page);
    });
  });

  test('settle-once', async ({ page }) => {
    const sent = recordWrites(page);
    let api: Awaited<ReturnType<typeof settlingApi>>;
    const steps = async () => {
      // While it is saved nothing else is opened or ticked, and it is sent once.
      const letGo = api.hold();
      await settleButton(page, '۲').click();
      await settleConfirm(page, '۲').dblclick();
      await expect(question(page)).toHaveCount(0);
      await expect(settleCard(page).getByRole('button', { name: t('settle.save', { count: '۲' }) })).toBeDisabled();
      await expect(tick(page, '۳۳')).toBeDisabled();
      await expect(openPay(page)).toBeDisabled();
      await expect(printStatement(page)).toBeDisabled();
      await expect(printReceipt(page, '۷')).toBeDisabled();
      letGo();
      await expect(page.getByText(t('settle.done', { number: '۸', count: '۲' }))).toBeVisible();
      await expect(printStatement(page)).toBeEnabled();
      await expect(printReceipt(page, '۸')).toBeEnabled();
      expect(sent).toHaveLength(1);
    };
    await onPage(page, path, title, steps, async () => {
      api = await settlingApi(page);
    });
  });

  test('settle-no-payment', async ({ page }) => {
    const steps = async () => {
      // His first settlement, with no IBAN, so no payment can follow: the focus goes to the settlements,
      // whose card is drawn only with the answer.
      await expect(settlementsCard(page)).toHaveCount(0);
      await settleButton(page, '۲').click();
      await settleConfirm(page, '۲').click();
      await expect(page.getByText(t('settle.done', { number: '۱', count: '۲' }))).toBeVisible();
      await expect(payForm(page)).toHaveCount(0);
      await expect(settlementsCard(page).getByRole('heading', { name: t('settle.settlements') })).toBeFocused();
    };
    await onPage(page, path, title, steps, () =>
      settlingApi(page, { ...settling, ...noIban, settlements: [] }).then(() => undefined),
    );
  });

  test('settle-meanwhile', async ({ page }) => {
    const steps = async () => {
      // A payment typed by someone else while the page was open comes with the settlement's answer: it is
      // said, the ledger opens for it, and no payment is offered, since it may be that very one.
      await settleButton(page, '۲').click();
      await settleConfirm(page, '۲').click();
      await expect(page.getByText(t('settle.done', { number: '۸', count: '۲' }))).toBeVisible();
      await expect(changed(page)).toBeVisible();
      await expect(payForm(page)).toHaveCount(0);
      await expect(closeLedger(page)).toBeVisible();
      await expect(settlementsCard(page).getByRole('heading', { name: t('settle.settlements') })).toBeFocused();
    };
    await onPage(page, path, title, steps, async () => {
      await settlingApi(page);
      await page.route('**/settlements', async (route) => {
        const { workOrders } = route.request().postDataJSON() as { workOrders: { id: string }[] };
        const typed = sample.withEntry(settling, 'payment', -1_000_000);
        await route.fulfill({
          json: sample.settled(
            typed,
            workOrders.map((each) => each.id),
          ),
        });
      });
    });
  });

  test('settle-after-told', async ({ page }) => {
    let api: Awaited<ReturnType<typeof settlingApi>>;
    const steps = async () => {
      // The page already says an entry came meanwhile, read again when the line came back: it may be its
      // own payment, its answer lost. A settlement after it, on that same revision, offers no payment,
      // which would have it typed twice; the focus goes to the settlements.
      api.answer(sample.withEntry(settling, 'payment', -1_000_000));
      await page.evaluate(() => {
        window.dispatchEvent(new Event('offline'));
        window.dispatchEvent(new Event('online'));
      });
      await expect(changed(page)).toBeVisible();
      await settleButton(page, '۲').click();
      await settleConfirm(page, '۲').click();
      await expect(page.getByText(t('settle.done', { number: '۸', count: '۲' }))).toBeVisible();
      await expect(payForm(page)).toHaveCount(0);
      await expect(settlementsCard(page).getByRole('heading', { name: t('settle.settlements') })).toBeFocused();
    };
    await onPage(page, path, title, steps, async () => {
      api = await settlingApi(page);
    });
  });

  test('settle-waiting', async ({ page }) => {
    await onPage(page, path, title, async () => {
      // His one unsettled work order still has pieces out: nothing is ticked, and no sum of nothing nor a
      // button that waits stands in the way.
      await expect(tick(page, '۳۱')).toBeDisabled();
      await expect(settleCard(page).getByRole('button')).toHaveCount(0);
      await expect(settleCard(page).getByText(t('settle.sum'))).toHaveCount(0);
      await expect(settlementsCard(page)).toHaveCount(0);
    });
  });

  test('account-missing', async ({ page }) => {
    // The sample API has no account of hers.
    const missing = t('parties.contractors.missing');
    await onPage(page, accountAddress(sample.contractorList[0]!.id), missing, async () => {
      await expect(openPay(page)).toHaveCount(0);
    });
  });

  test('account-empty', async ({ page }) => {
    const steps = async () => {
      await expect(page.getByText(t('account.even'))).toBeVisible();
      await expect(page.getByText(t('account.noEntries'))).toBeVisible();
      await expect(page.getByText(t('account.inactiveNote', { name: him }))).toBeVisible();
      await expect(settleCard(page)).toContainText(t('settle.none'));
      await expect(settleCard(page).getByRole('button')).toHaveCount(0);
      await expect(settlementsCard(page)).toHaveCount(0);
    };
    await onPage(page, path, title, steps, () =>
      answerAccount(page, {
        balance: 0,
        revision: 0,
        reworkOutstanding: 0,
        entries: [],
        unsettledWorkOrders: [],
        contractor: { ...account.contractor, isActive: false },
      }),
    );
  });
});

test('account-open', async ({ page }) => {
  await onPage(page, path, title, async () => {
    await ledgerButton(page, '۱۰').click();
    await expect(page).toHaveScreenshot('account-ledger.png', { fullPage: true });
  });
});

test('account-filled', async ({ page }) => {
  await onPage(page, path, title, async () => {
    await openPay(page).click();
    await amountField(page).fill('50000000');
    await payForm(page).getByLabel(t('pay.reference')).fill('140509041200457');
    await expect(page).toHaveScreenshot('account-pay.png', { fullPage: true });

    // The summary over the page, as the window shows it.
    await save(page, 'payment').click();
    await expect(question(page)).toBeVisible();
    await onWholePixel(page, question(page));
    await expect(page).toHaveScreenshot('account-summary.png');
  });
});

test('take-back-filled', async ({ page }) => {
  await onPage(page, path, title, async () => {
    await ledgerButton(page, '۱۰').click();
    await takeBackPayment(page).click();
    await takeBackReason(page).fill('مبلغ را اشتباه نوشته بودیم');
    // Without the focus: the dialog stands on half a pixel, where its ring's corners differ from run to run.
    await takeBackReason(page).blur();
    await expect(page).toHaveScreenshot('account-take-back.png');
  });
});

test('settle-open', async ({ page }) => {
  const steps = async () => {
    await expect(page).toHaveScreenshot('account-settle.png', { fullPage: true });
    expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);

    // The question over the page, as the window shows it.
    await settleButton(page, '۲').click();
    await expect(question(page)).toBeVisible();
    await onWholePixel(page, question(page));
    await expect(page).toHaveScreenshot('account-settle-ask.png');
  };
  await onPage(page, path, title, steps, () => settlingApi(page).then(() => undefined));
});

test('account-phone', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the cards are for a phone');

  await onPage(page, path, title, async () => {
    // No wider than the phone, and the sums are the last card.
    await ledgerButton(page, '۱۰').click();
    const last = page
      .getByRole('list', { name: t('account.ledger') })
      .getByRole('listitem')
      .last();
    await expect(last).toContainText(t('account.sum'));
    await expect(last).toContainText(formatRial(22_400_000));
    expect(await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)).toBe(false);
  });
});
