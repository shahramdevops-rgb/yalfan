import { useQuery } from '@tanstack/react-query';
import { magnitude } from '@yalfan/shared/format/balance';
import { formatDate } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Money } from '@yalfan/shared/ui/Money';
import { useId } from 'react';
import { useParams } from 'react-router';
import { ownApi, ownKeys, type OwnSettledWorkOrder, type OwnSettlement } from '../../shared/api/own';
import { t } from '../../shared/i18n/fa';
import { AppLink, BackLink, rowLink } from '../../shared/ui/Links';
import { LoadError, Skeleton } from '../../shared/ui/QueryStates';
import { jobOf, workOrderAddress } from '../work/work';
import { accountAddress, balanceThen, settlementNumberOf, settlementOf } from './account';

const digits = (value: number) => toPersianDigits(String(value));

/**
 * One of his settlements, as its receipt says it (10.4e, ADR 0040 point 36): its day, never today's,
 * each work order with what it sews, its good pieces, rate and work, what they come to, his balance at
 * its moment, and that a settlement moves no money. Read from his account, which holds only his own:
 * an address that is not a number of his reads as a settlement that does not exist.
 */
export function SettlementPage() {
  const number = settlementNumberOf(useParams().number);

  return (
    <div className="flex flex-col gap-6">
      <BackLink to={accountAddress} />
      {number === null ? <NotFound /> : <SettlementOf number={number} />}
    </div>
  );
}

function SettlementOf({ number }: { number: number }) {
  const account = useQuery({ queryKey: ownKeys.account, queryFn: ownApi.account });

  if (account.isPending) {
    return (
      <Card>
        <Skeleton rows={4} />
      </Card>
    );
  }

  if (account.isError) {
    return (
      <Card>
        <LoadError error={account.error} onRetry={() => void account.refetch()} />
      </Card>
    );
  }

  const settlement = settlementOf(account.data.settlements, number);
  return settlement ? <Receipt settlement={settlement} /> : <NotFound />;
}

function NotFound() {
  return <h1 className="text-2xl font-bold">{t('settlement.notFound')}</h1>;
}

function Receipt({ settlement }: { settlement: OwnSettlement }) {
  const titleId = useId();
  const { number, recordedAt, workOrders, work, balance } = settlement;

  return (
    <>
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-bold">{t('settlement.title', { number: digits(number) })}</h1>
        <p className="text-lg text-ink-soft">{formatDate(recordedAt)}</p>
      </div>
      <Card labelledBy={titleId} gap={4}>
        <CardHeader id={titleId} title={t('settlement.workOrders')} hint={t('settlement.workOrdersHint')} />
        <ul className="-my-3 flex flex-col divide-y divide-line-soft">
          {workOrders.map((workOrder) => (
            <WorkOrderLine key={workOrder.id} workOrder={workOrder} />
          ))}
        </ul>
        <div className="flex items-start justify-between gap-4 border-t border-line-soft pt-4">
          <span className="font-bold">{t('settlement.sum')}</span>
          <span className="shrink-0">
            <Money amount={work} large />
          </span>
        </div>
      </Card>
      <Card gap={4}>
        <div className="flex flex-col gap-1">
          <span className="font-medium text-body">{balanceThen(balance)}</span>
          <Money amount={magnitude(balance)} large />
        </div>
        <p className="text-sm text-body">{t('settlement.note')}</p>
      </Card>
    </>
  );
}

/** A work order it closed, opening its page: what it sews, its good pieces at its rate, and its work. */
function WorkOrderLine({ workOrder }: { workOrder: OwnSettledWorkOrder }) {
  return (
    <li>
      <AppLink to={workOrderAddress(workOrder.id)} className={`${rowLink} gap-1 hover:bg-subtle`}>
        <span className="flex items-start justify-between gap-4">
          <span className="flex min-w-0 flex-col gap-0.5">
            <span className="font-bold text-brand">{t('work.workOrder', { number: digits(workOrder.number) })}</span>
            <span className="text-ink-soft">{jobOf(workOrder)}</span>
          </span>
          <span className="flex shrink-0 flex-col items-end gap-0.5">
            <span className="text-xs text-muted">{t('settlement.work')}</span>
            <Money amount={workOrder.work} />
          </span>
        </span>
        <span className="flex flex-wrap items-baseline gap-x-2 text-sm text-body">
          {t('settlement.pieces', { count: digits(workOrder.pieces) })}
          <Money amount={workOrder.rate} />
        </span>
      </AppLink>
    </li>
  );
}
