import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';

type Schemas = components['schemas'];

export type ContractorAccount = Schemas['ContractorAccount'];
export type LedgerEntry = Schemas['LedgerEntryDetails'];
/** One of the workshop's bank accounts a payment can leave: its name alone, never what is in it (ADR 0093). */
export type PaymentAccount = Schemas['PaymentAccount'];
export type PaymentAccounts = Schemas['PaymentAccounts'];

/** «کم‌پرداخت» (ADR 0041): what it names, in Rial, and what it is for. */
export interface NewCredit {
  workOrderId: string;
  amount: number;
  reason: string;
}

/**
 * An advance or a payment sent to his IBAN (ADR 0039): in Rial, which of the workshop's accounts it left (task 7.1c),
 * the day it was sent, and the bank's number if known.
 */
export interface NewTransfer {
  kind: 'payment' | 'advance';
  amount: number;
  fromAccountId: string;
  paidOn: string;
  bankReference: string | null;
}

/** «کسر» (ADR 0039): in Rial, and what it is for. */
export interface NewDeduction {
  amount: number;
  reason: string;
}

const at = (contractorId: string) => ({ params: { path: { contractorId } } });

/**
 * A contractor's account (ADR 0037): read by its own page (2.10), by his page and by a work order's. Every
 * typed entry sends the account's revision its page was showing and answers the whole account.
 */
export const accountApi = {
  get: (contractorId: string) => unwrap(api.GET('/panel/ledger/contractors/{contractorId}', at(contractorId))),
  credit: (contractorId: string, revision: number, credit: NewCredit) =>
    unwrap(
      api.POST('/panel/ledger/contractors/{contractorId}/credits', {
        ...at(contractorId),
        body: { revision, ...credit },
      }),
    ),
  /** The workshop's bank accounts in use, and the one the last payment left. */
  paymentAccounts: () => unwrap(api.GET('/panel/ledger/payment-accounts')),
  transfer: (contractorId: string, revision: number, transfer: NewTransfer) =>
    unwrap(
      api.POST('/panel/ledger/contractors/{contractorId}/transfers', {
        ...at(contractorId),
        body: { revision, ...transfer },
      }),
    ),
  deduct: (contractorId: string, revision: number, deduction: NewDeduction) =>
    unwrap(
      api.POST('/panel/ledger/contractors/{contractorId}/deductions', {
        ...at(contractorId),
        body: { revision, ...deduction },
      }),
    ),
  /**
   * Settles his work orders (ADR 0040): each with the revision the page showed. It writes nothing to the
   * account, so it sends no account revision; it answers the account with the settlement in it.
   */
  settle: (contractorId: string, workOrders: { id: string; revision: number }[]) =>
    unwrap(
      api.POST('/panel/ledger/contractors/{contractorId}/settlements', {
        ...at(contractorId),
        body: { workOrders },
      }),
    ),
  /** Takes a typed entry back, with why: the owner and the manager only. */
  takeBack: (contractorId: string, entryId: string, revision: number, reason: string) =>
    unwrap(
      api.POST('/panel/ledger/contractors/{contractorId}/entries/{entryId}/reversal', {
        params: { path: { contractorId, entryId } },
        body: { revision, reason },
      }),
    ),
};

/** An account: every check, correction and typed entry of his changes it. */
export const accountKey = (contractorId: string) => ['ledger', 'account', contractorId] as const;

/** The accounts a payment can leave: read again each time a contractor's account opens, since one may have been added. */
export const paymentAccountsKey = ['ledger', 'payment-accounts'] as const;

/** The code of an entry refused because another was typed in the account since its page read it (ADR 0039). */
export const accountChanged = 'ledger.account_changed';
