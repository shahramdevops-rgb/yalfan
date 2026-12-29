import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useId } from 'react';
import { useSearchParams } from 'react-router';
import { dayInTehran, formatDay } from '@yalfan/shared/format/dates';
import { Button } from '@yalfan/shared/ui/Button';
import { Card } from '@yalfan/shared/ui/Card';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { NotFoundPage } from '../../app/NotFoundPage';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import {
  compareMonths,
  monthAfter,
  monthBefore,
  monthOf,
  monthTitle,
  writeMonth,
  type JalaliMonth,
} from '../../shared/format/jalaliMonth';
import { t } from '../../shared/i18n/fa';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { useSession } from '../auth/useSession';
import { maySeeMoney } from './money';
import { MoneyHeader } from './MoneyHeader';
import { unrecordedIn, type Unrecorded } from './reminders';
import {
  beganIn,
  monthAsked,
  monthCaption,
  spendingRows,
  takenByOwner,
  type Spending,
  type SpendingRow,
} from './spending';
import { spendingApi, spendingKey } from './spendingApi';

/**
 * «خرج هر ماه» (task 7.3b, ADR 0096): what the workshop's money went on in a Jalali month, beside the month before it.
 * Only the owner and the manager see it, as they alone see the accounts; the API refuses everyone else as well.
 */
export function SpendingPage() {
  const session = useSession();
  if (!maySeeMoney(session.status === 'signedIn' ? session.user.role : undefined)) {
    return <NotFoundPage />;
  }

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <MoneyHeader />
      <Months />
    </div>
  );
}

/** One month at a time, in the address, so the back button returns to the one before. */
function Months() {
  const titleId = useId();
  const [params, setParams] = useSearchParams();
  const today = dayInTehran();
  const current = monthOf(today);
  const month = monthAsked(params.get('month'), today);

  // The last month's answer stays while the next is read, for the one thing in it that is of no month: since when there is
  // anything to go back to. Its figures are not drawn (`isReading`).
  const query = useQuery({
    queryKey: spendingKey(month),
    queryFn: () => spendingApi.read(month),
    placeholderData: keepPreviousData,
  });
  const onlyKept = useOnlyKept(query, writeMonth(month));
  const since = query.data?.spending.recordedSince ?? null;

  const goTo = (next: JalaliMonth) => setParams(compareMonths(next, current) === 0 ? {} : { month: writeMonth(next) });

  return (
    <Card labelledBy={titleId}>
      <nav aria-label={t('spending.months')} className="flex items-center justify-between gap-3">
        <Button
          variant="secondary"
          disabled={since === null || compareMonths(month, monthOf(since)) <= 0}
          onClick={() => goTo(monthBefore(month))}
        >
          {t('spending.previous')}
        </Button>
        <h2 id={titleId} aria-live="polite" className="text-center text-lg font-bold">
          {monthTitle(month)}
        </h2>
        <Button
          variant="secondary"
          disabled={compareMonths(month, current) === 0}
          onClick={() => goTo(monthAfter(month))}
        >
          {t('spending.next')}
        </Button>
      </nav>

      {isReading(query) ? (
        <ListSkeleton rows={6} />
      ) : !query.data || onlyKept ? (
        <LoadError error={query.error} onRetry={() => void query.refetch()} />
      ) : since === null ? (
        <p className="py-6 text-center text-muted">{t('spending.noAccounts')}</p>
      ) : compareMonths(month, monthOf(since)) < 0 ? (
        <p className="py-6 text-center text-muted">{t('spending.beforeAccounts')}</p>
      ) : (
        <MonthSpending
          month={month}
          today={today}
          since={since}
          spending={query.data.spending}
          // A month nothing was written in would be read as one nothing was spent in.
          before={compareMonths(monthBefore(month), monthOf(since)) >= 0 ? query.data.before : null}
          unrecorded={unrecordedIn(month, query.data.spending, query.data.categories, today)}
        />
      )}
    </Card>
  );
}

interface MonthSpendingProps {
  month: JalaliMonth;
  today: string;
  since: string;
  spending: Spending;
  before: Spending | null;
  /** What comes every month and is not in this one, or a sum without the rent would be read as a cheap month (7.3c). */
  unrecorded: readonly Unrecorded[];
}

function MonthSpending({ month, today, since, spending, before, unrecorded }: MonthSpendingProps) {
  const previous = monthBefore(month);
  const caption = monthCaption(month, today, since);
  const captionBefore = monthCaption(previous, today, since);
  const taken = takenByOwner(spending, before);
  const began = beganIn(month, since) || beganIn(previous, since);

  const columns: Column<SpendingRow>[] = [
    { header: t('spending.columnFor'), place: 'title', cell: ({ name }) => name, footer: t('account.sum') },
    {
      header: caption,
      place: 'amount',
      cell: ({ amount }) => <Spent amount={amount} />,
      footer: <Spent amount={spending.total} />,
    },
    ...(before
      ? [
          {
            header: captionBefore,
            place: 'amount' as const,
            cell: (row: SpendingRow) => <Spent amount={row.before} />,
            footer: <Spent amount={before.total} />,
          },
        ]
      : []),
  ];

  return (
    <>
      <dl className="flex flex-col gap-1 rounded-xl bg-brand-soft p-4">
        <dt className="text-sm text-body">{t('spending.total', { month: caption })}</dt>
        <dd>
          <Money amount={spending.total} hero />
        </dd>
      </dl>
      <p className="text-sm text-muted">
        {t('spending.hint')}
        {began && ` ${t('spending.since', { date: formatDay(since) })}`}
      </p>
      {unrecorded.length > 0 && (
        <Notice tone="warning">
          {t('spending.unrecorded', { names: unrecorded.map(({ name }) => name).join(t('list.separator')) })}
        </Notice>
      )}
      <DataTable
        rows={spendingRows(spending, before)}
        columns={columns}
        rowKey={({ key }) => key}
        label={t('spending.tab')}
        emptyText={t('spending.empty')}
      />
      {taken && (
        <section aria-label={taken.name} className="flex flex-col gap-3 rounded-xl bg-subtle p-4">
          <div>
            <h3 className="font-medium">{taken.name}</h3>
            <p className="mt-1 text-sm text-muted">{t('spending.notInTotal')}</p>
          </div>
          <dl className="flex flex-wrap gap-x-12 gap-y-3 text-sm">
            <div>
              <dt className="text-muted">{caption}</dt>
              <dd>
                <Spent amount={taken.amount} />
              </dd>
            </div>
            {before && (
              <div>
                <dt className="text-muted">{captionBefore}</dt>
                <dd>
                  <Spent amount={taken.before} />
                </dd>
              </div>
            )}
          </dl>
        </section>
      )}
    </>
  );
}

/** Nothing spent is said, but quieter than what was. */
const Spent = ({ amount }: { amount: number }) => <Money amount={amount} muted={amount === 0} />;
