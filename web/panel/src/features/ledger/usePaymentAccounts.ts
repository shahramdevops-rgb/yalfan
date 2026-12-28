import { useQuery, useQueryClient } from '@tanstack/react-query';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { accountApi, paymentAccountsKey, type PaymentAccounts } from './accountApi';

/** The workshop's accounts a payment can leave, as far as the page knows them. */
export interface PaymentAccountsRead {
  /** Undefined until they are read; what was kept from an earlier visit is not taken for what is there now. */
  data?: PaymentAccounts;
  reading: boolean;
  error: unknown;
  read: () => Promise<unknown>;
  /** The account a payment has just left, for the next one to start with. */
  paid: (accountId: string) => void;
}

/**
 * Read as the contractor's account opens, not with the payment's form (task 7.1c): an Enter pressed from habit would
 * pass the accounts by while they are still on their way. Not at all for a contractor nothing can be sent to.
 */
export function usePaymentAccounts(hasIban: boolean): PaymentAccountsRead {
  const queryClient = useQueryClient();
  const accounts = useQuery({ queryKey: paymentAccountsKey, queryFn: accountApi.paymentAccounts, enabled: hasIban });
  const onlyKept = useOnlyKept(accounts);
  const reading = isReading(accounts);

  return {
    data: reading || onlyKept ? undefined : accounts.data,
    reading,
    error: accounts.error,
    read: () => (hasIban ? accounts.refetch() : Promise.resolve()),
    paid: (accountId) =>
      queryClient.setQueryData<PaymentAccounts>(
        paymentAccountsKey,
        (before) => before && { ...before, lastPaidFrom: accountId },
      ),
  };
}
