import { useQuery } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { t } from '../../shared/i18n/fa';
import { Card } from '@yalfan/shared/ui/Card';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { Money } from '@yalfan/shared/ui/Money';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { accountAddress } from '../ledger/account';
import { balanceSides } from './reports';
import { reportKey, reportsApi, type ContractorBalance, type ContractorBalances } from './reportsApi';

/**
 * A balance in the column of whose it is, each row filling one, so no amount needs a minus; the totals
 * row is the API's two sums, apart, never netted (ADR 0043 point 4). A switched-off contractor is
 * marked, not greyed: what the workshop owes him is still paid (ADR 0039).
 */
function columnsOf(report: ContractorBalances): Column<ContractorBalance>[] {
  return [
    {
      header: t('list.columnName'),
      place: 'title',
      cell: (row) => row.contractor.fullName,
      footer: t('account.sum'),
    },
    {
      header: t('reports.balances.columnOwed'),
      place: 'amount',
      cell: (row) => {
        const { owed } = balanceSides(row.balance);
        return owed !== null && <Money amount={owed} />;
      },
      footer: <Money amount={report.owedByWorkshop} />,
    },
    {
      header: t('reports.balances.columnOwes'),
      place: 'amount',
      cell: (row) => {
        const { owes } = balanceSides(row.balance);
        return owes !== null && <Money amount={owes} />;
      },
      footer: <Money amount={report.owedToWorkshop} />,
    },
    {
      header: t('issue.columnMarks'),
      place: 'end',
      cell: (row) => !row.contractor.isActive && <StatusBadge>{t('list.inactive')}</StatusBadge>,
    },
  ];
}

/**
 * Owed per contractor (ADR 0043 point 4): the accounts that are not square, the most owed first and the
 * largest debt last, each opening his account, since the list is read to pay. The two sums stand first,
 * because what the workshop owes in all is the first question. Drawn only from a read made on opening, so
 * no one is paid from a balance a payment has since changed.
 */
export function BalancesReport() {
  const report = useQuery({ queryKey: reportKey.balances, queryFn: reportsApi.balances });
  const onlyKept = useOnlyKept(report);

  return (
    <Card gap={5}>
      <p className="text-sm text-muted">{t('reports.balances.hint')}</p>
      {isReading(report) ? (
        <ListSkeleton />
      ) : report.data && !onlyKept ? (
        <>
          <dl className="grid gap-3 sm:grid-cols-2">
            <Figure label={t('reports.balances.owedByWorkshop')}>
              <Money amount={report.data.owedByWorkshop} large />
            </Figure>
            <Figure label={t('reports.balances.owedToWorkshop')}>
              <Money amount={report.data.owedToWorkshop} large />
            </Figure>
          </dl>
          <DataTable
            rows={report.data.contractors}
            columns={columnsOf(report.data)}
            rowKey={(row) => row.contractor.id}
            rowLink={(row) => accountAddress(row.contractor.id)}
            label={t('reports.tab.balances')}
            emptyText={t('reports.balances.empty')}
          />
        </>
      ) : (
        <LoadError error={report.error} onRetry={() => void report.refetch()} />
      )}
    </Card>
  );
}

function Figure({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-1 rounded-xl bg-subtle p-4">
      <dt className="text-sm text-body">{label}</dt>
      <dd>{children}</dd>
    </div>
  );
}
