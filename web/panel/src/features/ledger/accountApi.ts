import { api } from '../../shared/api/client';
import { unwrap } from '../../shared/api/request';
import type { components } from '../../shared/api/schema';

type Schemas = components['schemas'];

export type ContractorAccount = Schemas['ContractorAccount'];
export type LedgerEntry = Schemas['LedgerEntryDetails'];

/** «جبران» (ADR 0041): what it names, in Rial, and what it is for. */
export interface NewCredit {
  workOrderId: string;
  amount: number;
  reason: string;
}

/**
 * A contractor's account (ADR 0037). Its first use in the panel is the credit on a work order's page
 * (task 2.9c); its own page comes with 2.10. Every typed entry sends the account's revision its page
 * was showing and answers the whole account.
 */
export const accountApi = {
  get: (contractorId: string) =>
    unwrap(api.GET('/panel/ledger/contractors/{contractorId}', { params: { path: { contractorId } } })),
  credit: (contractorId: string, revision: number, credit: NewCredit) =>
    unwrap(
      api.POST('/panel/ledger/contractors/{contractorId}/credits', {
        params: { path: { contractorId } },
        body: { revision, ...credit },
      }),
    ),
};

/** An account: every check, correction and typed entry of his changes it. */
export const accountKey = (contractorId: string) => ['ledger', 'account', contractorId] as const;

/** The code of an entry refused because another was typed in the account since its page read it (ADR 0039). */
export const accountChanged = 'ledger.account_changed';
