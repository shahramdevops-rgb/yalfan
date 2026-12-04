import { expect, test, type Page } from '@playwright/test';
import { accountAddress } from '../src/features/ledger/account';
import { formatRial } from '../src/shared/format/money';
import { errorMessage, t } from '../src/shared/i18n/fa';
import { onPage } from './open';
import * as sample from './sample';

// Behaviour tests of a contractor's account (task 2.10, ADR 0039): the ledger and its sums, a payment, an
// advance and a deduction recorded with their summary first, an entry taken back, and a page that
// has gone stale. The names are one word each, which is how scripts/check.ps1 names a failed one.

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

      // Through to the button with Enter alone: an amount left out is refused, and nothing is asked.
      for (let field = 0; field < 5; field++) {
        await page.keyboard.press('Enter');
      }
      await expect(save(page, 'payment')).toBeFocused();
      await page.keyboard.press('Enter');
      await expect(page.getByText(t('pay.amountMissing'))).toBeVisible();
      await expect(amountField(page)).toBeFocused();
      await expect(question(page)).toHaveCount(0);

      await page.keyboard.type('۳۰۰۰۰۰۰');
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
          { revision: 9, kind: 'payment', amount: 3_000_000, paidOn: sample.today, bankReference: '۱۲۳ ۴۵۶' },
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
        ['transfers', { revision: 9, kind: 'advance', amount: 2_000_000, paidOn: sample.today, bankReference: null }],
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
      await page.keyboard.type('یک تکهٔ خراب برگهٔ ۱۹');
      await page.keyboard.press('Enter');
      await page.keyboard.press('Enter');

      // It pays nobody, so the rework is not said and the button says only what it is.
      await expect(question(page)).toContainText(t('pay.from'));
      await expect(question(page)).not.toContainText(t('account.reworkNote', { name: him, count: '۱۰' }));
      await confirm(page, 'pay.save', 'deduction').click();
      await expect(page.getByText(t('pay.done', { kind: kindName('deduction') }))).toBeVisible();
      expect(sent).toEqual([['deductions', { revision: 9, amount: 400_000, reason: 'یک تکهٔ خراب برگهٔ ۱۹' }]]);
    };
    await onPage(page, path, title, steps, () => answerAccount(page, noIban));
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
    };
    await onPage(page, path, title, steps, () =>
      answerAccount(page, {
        balance: 0,
        revision: 0,
        reworkOutstanding: 0,
        entries: [],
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
