import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';
import { expenseCategoriesApi } from './categoriesApi';

type Schemas = components['schemas'];

export type MoneyAccount = Schemas['MoneyAccountDetails'];
export type MoneyMovement = Schemas['MoneyMovementDetails'];
export type MoneyAccountKind = Schemas['MoneyAccountKind'];

/** What an account's page saves together: it changes one and sends the other as it is. */
export type MoneyAccountFields = Pick<MoneyAccount, 'name' | 'kind'>;

/**
 * Money that came in or went out, in Rial, on the day it moved, and what it was: in words when it came in, by its
 * category when it went out, with words only where they are needed (ADR 0096).
 */
export interface NewMovement {
  kind: 'in' | 'out';
  amount: number;
  occurredOn: string;
  reason: string | null;
  expenseCategoryId: string | null;
}

/** Money moved to another of the workshop's own accounts. */
export interface NewTransfer {
  toAccountId: string;
  amount: number;
  occurredOn: string;
}

const at = (id: string) => ({ params: { path: { id } } });

const movements = (id: string, page: number) =>
  unwrap(api.GET('/panel/money-accounts/{id}/movements', { params: { path: { id }, query: { page } } }));

/**
 * The workshop's own bank accounts and its cash (task 7.1, ADR 0093), for the owner and the manager alone. Every row
 * written sends the number of the last row its page was showing, and answers the account with what is in it now.
 */
export const moneyApi = {
  list: () => unwrap(api.GET('/panel/money-accounts')),
  /**
   * What an account's page shows: the account, its last rows, the other accounts, which money can go to, and what it can
   * go on. The rows are read first, so a row landing meanwhile is in the balance and not among them, never the other way
   * round.
   */
  read: async (id: string) => {
    const latest = await movements(id, 1);
    const [account, all, categories] = await Promise.all([
      unwrap(api.GET('/panel/money-accounts/{id}', at(id))),
      unwrap(api.GET('/panel/money-accounts')),
      expenseCategoriesApi.list(),
    ]);
    return { account, latest, others: all.filter((each) => each.id !== id), categories };
  },
  movements,
  create: (fields: MoneyAccountFields & { openingBalance: number }) =>
    unwrap(api.POST('/panel/money-accounts', { body: fields })),
  update: (id: string, { name, kind }: MoneyAccountFields) =>
    unwrap(api.PUT('/panel/money-accounts/{id}', { ...at(id), body: { name, kind } })),
  setActive: (id: string, isActive: boolean) =>
    unwrap(
      isActive
        ? api.POST('/panel/money-accounts/{id}/activate', at(id))
        : api.POST('/panel/money-accounts/{id}/deactivate', at(id)),
    ),
  record: (id: string, revision: number, movement: NewMovement) =>
    unwrap(api.POST('/panel/money-accounts/{id}/movements', { ...at(id), body: { revision, ...movement } })),
  transfer: (id: string, revision: number, transfer: NewTransfer) =>
    unwrap(api.POST('/panel/money-accounts/{id}/transfers', { ...at(id), body: { revision, ...transfer } })),
  /** What was in it on its first day, written again after a wrong one was taken back. */
  open: (id: string, revision: number, amount: number) =>
    unwrap(api.POST('/panel/money-accounts/{id}/opening', { ...at(id), body: { revision, amount } })),
  /** Takes a row back, with why; a transfer in both its accounts at once. */
  takeBack: (id: string, movementId: string, revision: number, reason: string) =>
    unwrap(
      api.POST('/panel/money-accounts/{id}/movements/{movementId}/reversal', {
        params: { path: { id, movementId } },
        body: { revision, reason },
      }),
    ),
};

export type MoneyAccountPageData = Awaited<ReturnType<typeof moneyApi.read>>;

export const moneyListKey = ['money', 'list'] as const;
export const moneyAccountKey = (id: string) => ['money', 'one', id] as const;
/** The older rows, a page at a time; named by the last row too, since one more moves every row down. */
export const olderMovementsKey = (id: string, revision: number, page: number) =>
  ['money', 'older', id, revision, page] as const;

/** The code of a row refused because another was written in the account since its page read it (ADR 0093 point 14). */
export const moneyChanged = 'money_account.changed';
