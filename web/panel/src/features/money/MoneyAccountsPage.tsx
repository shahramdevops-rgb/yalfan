import { useQuery } from '@tanstack/react-query';
import { Card } from '@yalfan/shared/ui/Card';
import { NotFoundPage } from '../../app/NotFoundPage';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { t } from '../../shared/i18n/fa';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { PlusIcon } from '../../shared/ui/icons';
import { ButtonLink } from '../../shared/ui/Links';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { useSession } from '../auth/useSession';
import { AccountBalance } from './AccountBalance';
import { inAll, maySeeMoney, moneyAccountAddress, moneyAddress } from './money';
import { moneyApi, moneyListKey, type MoneyAccount } from './moneyApi';

const columns: Column<MoneyAccount>[] = [
  { header: t('moneyAccounts.columnName'), place: 'title', cell: ({ name }) => name },
  { header: t('moneyAccounts.columnKind'), place: 'detail', cell: ({ kind }) => t(`moneyKind.${kind}`) },
  {
    header: t('moneyAccounts.columnBalance'),
    place: 'amount',
    cell: ({ balance }) => <AccountBalance amount={balance} />,
  },
];

/**
 * «بانک و صندوق» (task 7.1b, ADR 0093): the workshop's own bank accounts and its cash, with what is in each and in all
 * of them. Only the owner and the manager see it; the API refuses everyone else as well.
 */
export function MoneyAccountsPage() {
  const session = useSession();
  if (!maySeeMoney(session.status === 'signedIn' ? session.user.role : undefined)) {
    return <NotFoundPage />;
  }

  return <Accounts />;
}

function Accounts() {
  const accounts = useQuery({ queryKey: moneyListKey, queryFn: moneyApi.list });
  const onlyKept = useOnlyKept(accounts);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader
        title={t('moneyAccounts.title')}
        hint={t('moneyAccounts.hint')}
        actions={
          <ButtonLink to={`${moneyAddress}/new`}>
            <PlusIcon />
            {t('moneyAccounts.new')}
          </ButtonLink>
        }
      />

      <Card gap={4}>
        {/* Read afresh each time: a number kept from before is not what is in the account. */}
        {isReading(accounts) ? (
          <ListSkeleton rows={3} />
        ) : !accounts.data || onlyKept ? (
          <LoadError error={accounts.error} onRetry={() => void accounts.refetch()} />
        ) : (
          <>
            {accounts.data.length > 1 && (
              <dl className="flex flex-col gap-1 rounded-xl bg-brand-soft p-4">
                <dt className="text-sm text-body">{t('moneyAccounts.inAll')}</dt>
                <dd>
                  <AccountBalance amount={inAll(accounts.data)} hero />
                </dd>
              </dl>
            )}
            <DataTable
              rows={accounts.data}
              columns={columns}
              rowKey={(account) => account.id}
              rowLink={(account) => moneyAccountAddress(account.id)}
              inactive={(account) => !account.isActive}
              label={t('moneyAccounts.title')}
              emptyText={t('moneyAccounts.empty')}
            />
          </>
        )}
      </Card>
    </div>
  );
}
