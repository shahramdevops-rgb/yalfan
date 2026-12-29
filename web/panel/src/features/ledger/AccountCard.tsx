import { useQuery } from '@tanstack/react-query';
import { useId } from 'react';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { t } from '../../shared/i18n/fa';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { ButtonLink } from '../../shared/ui/Links';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { accountAddress } from './account';
import { accountApi, accountKey } from './accountApi';
import { Balance } from './Balance';

/** A contractor's account on his own page: the balance, and the way to the rest (task 2.10). */
export function AccountCard({ contractorId, name }: { contractorId: string; name: string }) {
  const titleId = useId();
  const account = useQuery({ queryKey: accountKey(contractorId), queryFn: () => accountApi.get(contractorId) });
  const onlyKept = useOnlyKept(account, contractorId);

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('account.card')} />
      {isReading(account) ? (
        <ListSkeleton rows={1} />
      ) : account.data && !onlyKept ? (
        <div className="flex flex-wrap items-end justify-between gap-4">
          <Balance name={name} balance={account.data.balance} />
          <ButtonLink to={accountAddress(contractorId)} variant="secondary">
            {t('account.open')}
          </ButtonLink>
        </div>
      ) : (
        <LoadError error={account.error} onRetry={() => void account.refetch()} />
      )}
    </Card>
  );
}
