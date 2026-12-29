import { useQuery } from '@tanstack/react-query';
import { useId } from 'react';
import { dayInTehran, formatDay } from '@yalfan/shared/format/dates';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { monthOf } from '../../shared/format/jalaliMonth';
import { t } from '../../shared/i18n/fa';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { TextLink } from '../../shared/ui/Links';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { moneyAddress } from '../money/money';
import { isReminded, unrecordedNow, type Unrecorded } from '../money/reminders';
import { spendingApi, spendingKey } from '../money/spendingApi';

const columns: Column<Unrecorded>[] = [
  { header: t('spending.columnFor'), place: 'title', cell: ({ name }) => name },
  {
    header: t('dashboard.unrecordedSince'),
    place: 'detail',
    cell: ({ due }) => formatDay(due),
    cardCell: ({ due }) => t('dashboard.unrecordedFrom', { date: formatDay(due) }),
  },
];

/**
 * The expenses of every month whose day came and that are not recorded (task 7.3c, ADR 0096), for the owner and the
 * manager, as the accounts are. It is there once one of them has a day, and stays when all are recorded, as the other cards
 * do. It is the page's last, so nothing moves when it is first known to be there. A read that failed says so, though none
 * had a day when it was last read: one may have been given since (ADR 0094).
 */
export function UnrecordedCard() {
  const titleId = useId();
  const today = dayInTehran();
  const month = monthOf(today);
  const query = useQuery({ queryKey: spendingKey(month), queryFn: () => spendingApi.read(month) });
  const onlyKept = useOnlyKept(query);
  if (query.data && !onlyKept ? !query.data.categories.some(isReminded) : query.isPending) {
    return null;
  }

  return (
    <Card labelledBy={titleId} gap={4}>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <CardHeader id={titleId} title={t('dashboard.unrecorded')} hint={t('dashboard.unrecordedHint')} />
        <TextLink to={moneyAddress}>{t('nav.money')}</TextLink>
      </div>
      {isReading(query) ? (
        <ListSkeleton rows={2} />
      ) : query.data && !onlyKept ? (
        <DataTable
          rows={unrecordedNow(query.data, today)}
          columns={columns}
          rowKey={({ id }) => id}
          label={t('dashboard.unrecorded')}
          emptyText={t(
            query.data.spending.recordedSince === null ? 'dashboard.noAccounts' : 'dashboard.noneUnrecorded',
          )}
        />
      ) : (
        <LoadError error={query.error} onRetry={() => void query.refetch()} />
      )}
    </Card>
  );
}
