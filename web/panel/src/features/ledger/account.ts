// What a contractor's account page works out (task 2.10): the ledger with its running balance, its sums,
// which entries may be taken back, and what the payment's form says before it is sent, kept apart
// from the components so it is tested without a browser. Every sum is a whole number of Rial, never a
// floating-point one (ADR 0002). The API decides; the page only says it first.
import { toPersianDigits } from '@yalfan/shared/format/digits';
import type { RialAmount } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import type { LedgerEntry } from './accountApi';

/** A whole amount of Rial, as text: a sum may be larger than a number holds exactly. */
type Sum = `${number}`;

const asSum = (value: bigint) => value.toString() as Sum;
const add = (entries: readonly Pick<LedgerEntry, 'amount'>[]) =>
  entries.reduce((sum, entry) => sum + BigInt(entry.amount), 0n);

/** His account's own page. */
export const accountAddress = (contractorId: string) => `/contractors/${contractorId}/account`;

/** Work and credits are what he earned; the rest is what was paid to him or taken from it (ADR 0037 point 2). */
const isEarned = (kind: LedgerEntry['kind']) => kind === 'work' || kind === 'credit';

/** One line of the ledger: the entry, what it did in its column, and the balance after it. */
export interface LedgerRow {
  entry: LedgerEntry;
  /** The entry a reversal takes back, which says what it was. */
  takesBack: LedgerEntry | null;
  /** In the column of what he earned: negative on a reversal, so the column adds up to what stands. */
  earned: Sum | null;
  /** In the column of what he was paid or had taken off, typed positive; negative on a reversal. */
  taken: Sum | null;
  /** Everything up to and including it. */
  balance: Sum;
}

/**
 * The ledger as the page shows it: the last entry first, so what was just recorded is at the top, each
 * with the balance after it. The account reads in the order the entries were saved (ADR 0037 point
 * 10), and the balance is added up in that order.
 */
export function ledgerRows(entries: readonly LedgerEntry[]): LedgerRow[] {
  const byId = new Map(entries.map((entry) => [entry.id, entry]));
  let balance = 0n;
  const rows = entries.map((entry): LedgerRow => {
    const amount = BigInt(entry.amount);
    balance += amount;
    const earned = isEarned(entry.kind);
    return {
      entry,
      takesBack: (entry.reverses && byId.get(entry.reverses)) || null,
      earned: earned ? asSum(amount) : null,
      taken: earned ? null : asSum(-amount),
      balance: asSum(balance),
    };
  });

  return rows.reverse();
}

/** The two columns added up, net of what was taken back: earned − taken is the balance. */
export function accountSums(entries: readonly LedgerEntry[]): { earned: Sum; taken: Sum } {
  return {
    earned: asSum(add(entries.filter((entry) => isEarned(entry.kind)))),
    taken: asSum(-add(entries.filter((entry) => !isEarned(entry.kind)))),
  };
}

/** Whose the balance is: the workshop owes him, he owes the workshop, or nobody owes. */
export type Side = 'owed' | 'owes' | 'even';

export function sideOf(balance: RialAmount): Side {
  const value = BigInt(balance);
  return value > 0n ? 'owed' : value < 0n ? 'owes' : 'even';
}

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

/** What an entry is, in one line: «کارکرد برگهٔ ۳۱», «جبران برگهٔ ۳۱», «پرداخت», «کسر». */
export function entryTitle(entry: LedgerEntry): string {
  if (entry.payLine) {
    return t('account.workOf', { number: toPersianDigits(String(entry.payLine.workOrderNumber)) });
  }

  if (entry.workOrder) {
    return t('account.creditOf', { number: toPersianDigits(String(entry.workOrder.number)) });
  }

  return t(`account.kind.${entry.kind}`);
}

/** The figure beside the word that says whose it is («بدهی …»), so without its minus. */
export function magnitude(amount: RialAmount): Sum {
  const value = BigInt(amount);
  return asSum(value < 0n ? -value : value);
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
export type PaymentField = 'amount' | 'reference' | 'paidOn' | 'reason' | 'form';

const refusedField: Readonly<Record<string, PaymentField>> = {
  'ledger.amount_not_positive': 'amount',
  'ledger.amount_too_large': 'amount',
  'ledger.paid_on_future': 'paidOn',
  'ledger.paid_on_too_old': 'paidOn',
  'ledger.bank_reference_too_long': 'reference',
  'ledger.reason_required': 'reason',
  'ledger.reason_too_long': 'reason',
};

/** The names the API gives the fields, each to the form's own. */
const apiFields: Readonly<Record<string, PaymentField>> = {
  amount: 'amount',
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
