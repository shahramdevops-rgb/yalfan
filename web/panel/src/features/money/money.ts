// What the pages of the workshop's own accounts work out (task 7.1b, ADR 0093): how a row is named and which way its
// money went, what will be in the account once a form is saved, and which day a row may say, kept apart from the
// components so it is tested without a browser. Every sum is a whole number of Rial, never a floating-point one (ADR
// 0002). The API decides; the page only says it first.
import type { RialAmount } from '@yalfan/shared/format/money';
import type { Sum } from '@yalfan/shared/format/ledger';
import { addDays } from '../../shared/format/days';
import { t } from '../../shared/i18n/fa';
import type { MoneyAccount, MoneyMovement } from './moneyApi';

const asSum = (value: bigint) => value.toString() as Sum;

export const moneyAddress = '/money';
export const moneyAccountAddress = (id: string) => `${moneyAddress}/${id}`;

/** Only the owner and the manager see what is in an account (ADR 0093 point 13); the API decides, this only shows it. */
export const maySeeMoney = (role: string | undefined) => role === 'owner' || role === 'manager';

/** What the workshop has in all, the accounts switched off too: what is left in one is still the workshop's. */
export const inAll = (accounts: readonly Pick<MoneyAccount, 'balance'>[]): Sum =>
  asSum(accounts.reduce((sum, account) => sum + BigInt(account.balance), 0n));

export const isBelowZero = (amount: RialAmount) => BigInt(amount) < 0n;

/** The number of the last row the page shows, which every row it writes sends back; 0 before the first. */
export const lastNumber = (latest: { items: readonly Pick<MoneyMovement, 'number'>[] }) => latest.items[0]?.number ?? 0;

type Direction = Pick<MoneyMovement, 'amount' | 'reverses'>;

/**
 * Whether a row's money came in; of a row that takes another back, whether the other's did. It then stands in the other's
 * column, because it moves no money: it says that the other one never happened.
 */
export const cameIn = ({ amount, reverses }: Direction) => amount > 0 === (reverses === null);

/**
 * What a row is: «ورود پول», «اجاره», «انتقال به صندوق», «پرداخت به …»; one that takes another back is named by the
 * other. Money that went out is named by its category (ADR 0096), and by no more than that when it was written before
 * there were any.
 */
export function movementTitle(
  movement: Direction &
    Pick<MoneyMovement, 'kind' | 'otherAccount'> & {
      expenseCategory: Pick<NonNullable<MoneyMovement['expenseCategory']>, 'name'> | null;
      payment: Pick<NonNullable<MoneyMovement['payment']>, 'kind' | 'fullName'> | null;
    },
): string {
  switch (movement.kind) {
    case 'opening':
      return t('moneyRows.opening');
    case 'in':
      return t('moneyRows.in');
    case 'out':
      return movement.expenseCategory?.name ?? t('moneyRows.out');
    case 'transfer':
      return t(cameIn(movement) ? 'moneyRows.transferFrom' : 'moneyRows.transferTo', {
        name: movement.otherAccount?.name ?? '',
      });
    case 'payment':
      return t('moneyRows.paidTo', {
        kind: t(`account.kind.${movement.payment?.kind ?? 'payment'}`),
        name: movement.payment?.fullName ?? '',
      });
  }
}

/**
 * A row nothing has taken back, which can still be. A contractor's payment never is from here: it is in the contractor's
 * account as well, and is taken back there, in both (ADR 0093 point 26).
 */
export const mayBeTakenBack = (movement: Pick<MoneyMovement, 'kind' | 'reverses' | 'reversedBy'>) =>
  movement.kind !== 'payment' && movement.reverses === null && movement.reversedBy === null;

/** What the form records: money that came in, that went out, or that went to another of the workshop's accounts. */
export type RecordKind = 'in' | 'out' | 'transfer';

/** What will be in the account once so much is recorded. */
export const balanceWith = (balance: RialAmount, kind: RecordKind, amount: RialAmount): Sum =>
  asSum(BigInt(balance) + (kind === 'in' ? BigInt(amount) : -BigInt(amount)));

/** What will be in the account once a row is taken back. */
export const balanceWithout = (balance: RialAmount, amount: RialAmount): Sum => asSum(BigInt(balance) - BigInt(amount));

/** How far back a row's day may be (`MoneyMovement.OccurredMaxDaysBack`). */
const occurredMaxDaysBack = 30;

/** The accounts a row is written in: a transfer is held to the first day of both. */
type OpenedAccounts = readonly Pick<MoneyAccount, 'openedOn'>[];

/** The earliest day a row may say: a month ago, and never before its accounts were added. */
export const earliestDay = (today: string, accounts: OpenedAccounts) =>
  accounts.reduce(
    (earliest, { openedOn }) => (openedOn > earliest ? openedOn : earliest),
    addDays(today, -occurredMaxDaysBack),
  );

/** The code the API would refuse a row's day with, known before it is sent; null for a day it takes. */
export function dayProblem(day: string, today: string, accounts: OpenedAccounts) {
  if (day > today) {
    return 'money_account.occurred_on_future';
  }

  if (day < addDays(today, -occurredMaxDaysBack)) {
    return 'money_account.occurred_on_too_old';
  }

  return accounts.some(({ openedOn }) => day < openedOn) ? 'money_account.occurred_before_opening' : null;
}

type NamedAccount = Pick<MoneyAccount, 'name' | 'openedOn'>;

/**
 * Money that moved before one of a transfer's two accounts was added, or on its first day: it is, or may be, in that
 * account's opening balance already, so it is written in the other alone, as money that went out of it or came in to it.
 * Null when that is so of neither or of both.
 */
export function oneSided(day: string, from: NamedAccount, to: NamedAccount) {
  const addedLater = (account: NamedAccount) => account.openedOn > day;
  const has = addedLater(from) || addedLater(to) ? addedLater : (account: NamedAccount) => account.openedOn === day;
  if (has(from) === has(to)) {
    return null;
  }

  return has(from)
    ? ({ added: from.name, other: to.name, kind: 'in' } as const)
    : ({ added: to.name, other: from.name, kind: 'out' } as const);
}

/** The longest name and the longest reason, as the API takes them. */
export const nameMaxLength = 60;
export const reasonMaxLength = 200;

/** The field of a form a refusal belongs to, said beside it; `form` is the whole of it. */
export type MoneyField =
  | 'name'
  | 'kind'
  | 'openingBalance'
  | 'amount'
  | 'occurredOn'
  | 'toAccountId'
  | 'expenseCategoryId'
  | 'reason'
  | 'form';

const refusedField: Readonly<Record<string, MoneyField>> = {
  'money_account.name_required': 'name',
  'money_account.name_too_long': 'name',
  'money_account.name_taken': 'name',
  'money_account.occurred_on_future': 'occurredOn',
  'money_account.occurred_on_too_old': 'occurredOn',
  'money_account.occurred_before_opening': 'occurredOn',
  'money_account.other_account_not_found': 'toAccountId',
  'money_account.same_account': 'toAccountId',
  'expense_category.not_found': 'expenseCategoryId',
  'ledger.amount_not_positive': 'amount',
  'ledger.amount_too_large': 'amount',
  'ledger.reason_required': 'reason',
  'ledger.reason_too_long': 'reason',
};

const apiFields: readonly string[] = [
  'name',
  'kind',
  'openingBalance',
  'amount',
  'occurredOn',
  'toAccountId',
  'expenseCategoryId',
  'reason',
] satisfies MoneyField[];

/** Where a refusal is said, and the code said there: a validation error's own, or the request's. */
export function refusedAt(problem: { code: string; errors?: { field: string; code: string }[] }): {
  field: MoneyField;
  code: string;
} {
  const error = problem.errors?.find((each) => apiFields.includes(each.field));
  return error
    ? { field: error.field as MoneyField, code: error.code }
    : { field: refusedField[problem.code] ?? 'form', code: problem.code };
}
