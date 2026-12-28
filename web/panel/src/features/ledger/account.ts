// What a contractor's account page works out (task 2.10): which entries may be taken back, whose the
// balance is, and what the payment's form says before it is sent, kept apart from the components so it
// is tested without a browser. The ledger's figures (the balance after each entry, the two columns'
// sums) are web/shared's, which the contractor's app reads too (task 10.4e). Every sum is a whole number
// of Rial, never a floating-point one (ADR 0002). The API decides; the page only says it first.
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { sideOf } from '@yalfan/shared/format/balance';
import type { Sum } from '@yalfan/shared/format/ledger';
import type { RialAmount } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import type { LedgerEntry, PaymentAccount, PaymentAccounts } from './accountApi';

const asSum = (value: bigint) => value.toString() as Sum;

/** His account's own page. */
export const accountAddress = (contractorId: string) => `/contractors/${contractorId}/account`;

/** Whose the balance is, in words: what he is owed, what he owes, or nothing either way. */
export function balanceWord(name: string, balance: RialAmount): string {
  switch (sideOf(balance)) {
    case 'owed':
      return t('account.owed', { name });
    case 'owes':
      return t('account.owes', { name });
    case 'even':
      return t('account.even');
  }
}

/** What an entry is, in one line: «کارکرد برگهٔ کار ۳۱», «کم‌پرداخت برگهٔ کار ۳۱», «پرداخت», «کسر». */
export function entryTitle(entry: LedgerEntry): string {
  if (entry.payLine) {
    return t('account.workOf', { number: toPersianDigits(String(entry.payLine.workOrderNumber)) });
  }

  if (entry.workOrder) {
    return t('account.creditOf', { number: toPersianDigits(String(entry.workOrder.number)) });
  }

  return t(`account.kind.${entry.kind}`);
}

/**
 * Taken back here: a typed entry that stands (an advance, a payment, a deduction, a credit), never a
 * reversal, and never work, which only its delivery's correction takes back (ADR 0038, ADR 0039).
 */
export const mayBeTakenBack = (entry: Pick<LedgerEntry, 'kind' | 'reverses' | 'reversedBy'>) =>
  entry.kind !== 'work' && entry.reverses === null && entry.reversedBy === null;

/** Only the owner and the manager take an entry back (ADR 0039 point 16); the API decides, this only shows it. */
export const mayTakeBack = (role: string | undefined) => role === 'owner' || role === 'manager';

/** What is recorded on the account's page, in the order of its chips. */
export type PaymentKind = 'payment' | 'advance' | 'deduction';
export const paymentKinds: readonly PaymentKind[] = ['payment', 'advance', 'deduction'];

/** A contractor who is owed is paid; one who is not is given an advance (as drawn in 2.0). */
export const startKind = (balance: RialAmount): PaymentKind => (sideOf(balance) === 'owed' ? 'payment' : 'advance');

/** Money that goes to his IBAN, unlike a deduction, which moves none. */
export const isTransfer = (kind: PaymentKind): kind is 'payment' | 'advance' => kind !== 'deduction';

/**
 * The workshop's account a payment leaves (task 7.1c): the one picked, else the only one there is, else the one the last
 * payment left. Undefined when none of these is there, so the person picks it.
 */
export const accountPaidFrom = (
  { accounts, lastPaidFrom }: PaymentAccounts,
  pickedId: string | undefined,
): PaymentAccount | undefined =>
  accounts.find((each) => each.id === pickedId) ??
  (accounts.length === 1 ? accounts[0] : accounts.find((each) => each.id === lastPaidFrom));

/**
 * How much of an amount is beyond what he is owed, which becomes his debt; null for none. Only
 * said, never refused (ADR 0039 point 2), and not of an advance, which is paid ahead of the work.
 */
export function beyondBalance(kind: PaymentKind, amount: string, balance: RialAmount): Sum | null {
  if (kind === 'advance' || amount === '') {
    return null;
  }

  const owed = BigInt(balance);
  const beyond = BigInt(amount) - (owed > 0n ? owed : 0n);
  return beyond > 0n ? asSum(beyond) : null;
}

/** The balance once an amount is paid to him or taken off. */
export const balanceAfter = (balance: RialAmount, amount: RialAmount): Sum => asSum(BigInt(balance) - BigInt(amount));

/** How far back the day of a transfer may be (`BankTransfer.PaidOnMaxDaysBack`). */
const paidOnMaxDaysBack = 30;

/** The earliest day a transfer may say it was sent. */
export function earliestPaidOn(today: string): string {
  const day = new Date(`${today}T00:00:00Z`);
  day.setUTCDate(day.getUTCDate() - paidOnMaxDaysBack);
  return day.toISOString().slice(0, 10);
}

/** The code the API would refuse a transfer's day with, known before it is sent; null for a day it takes. */
export function paidOnProblem(day: string, today: string) {
  if (day > today) {
    return 'ledger.paid_on_future';
  }

  return day < earliestPaidOn(today) ? 'ledger.paid_on_too_old' : null;
}

/** The longest reason and the longest bank's number, as the API takes them. */
export const reasonMaxLength = 200;
export const referenceMaxLength = 40;

/** The field of the payment's form a refusal belongs to, said beside it; `form` is the whole of it. */
export type PaymentField = 'amount' | 'fromAccount' | 'reference' | 'paidOn' | 'reason' | 'form';

const refusedField: Readonly<Record<string, PaymentField>> = {
  'ledger.amount_not_positive': 'amount',
  'ledger.amount_too_large': 'amount',
  'ledger.payment_account_not_found': 'fromAccount',
  'ledger.paid_on_future': 'paidOn',
  'ledger.paid_on_too_old': 'paidOn',
  'ledger.bank_reference_too_long': 'reference',
  'ledger.reason_required': 'reason',
  'ledger.reason_too_long': 'reason',
};

/** The names the API gives the fields, each to the form's own. */
const apiFields: Readonly<Record<string, PaymentField>> = {
  amount: 'amount',
  fromAccountId: 'fromAccount',
  bankReference: 'reference',
  paidOn: 'paidOn',
  reason: 'reason',
};

/** Where a refusal is said, and the code said there: a validation error's own, or the request's. */
export function refusedAt(problem: { code: string; errors?: { field: string; code: string }[] }): {
  field: PaymentField;
  code: string;
} {
  const error = problem.errors?.find((each) => apiFields[each.field]);
  return error
    ? { field: apiFields[error.field]!, code: error.code }
    : { field: refusedField[problem.code] ?? 'form', code: problem.code };
}
