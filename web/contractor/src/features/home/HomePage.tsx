import { useQuery } from '@tanstack/react-query';
import { magnitude, sideOf } from '@yalfan/shared/format/balance';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { useId } from 'react';
import { t } from '../../shared/i18n/fa';
import { LoadError, Skeleton } from '../../shared/ui/QueryStates';
import { useSession } from '../auth/useSession';
import { balanceTitle, jobOf, outLine, returnLine, workWithHim } from './home';
import { homeApi, queryKeys, type OwnWorkOrder } from './homeApi';

/**
 * His home (10.4b, ADR 0049): what the workshop owes him, or he owes it, and the work still with
 * him. Two large parts and nothing to learn: a contractor with no training finds his balance.
 */
export function HomePage() {
  const session = useSession();
  const name = session.status === 'signedIn' ? session.user.fullName : '';

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-2xl font-bold">{t('home.greeting', { name })}</h1>
      <BalanceCard />
      <WorkCard />
    </div>
  );
}

/** His balance as his statement ends it, with no minus: the words say whose it is (ADR 0039). */
function BalanceCard() {
  const titleId = useId();
  const account = useQuery({ queryKey: queryKeys.account, queryFn: homeApi.account });

  if (account.isPending || account.isError) {
    return (
      <Card gap={4}>
        {account.isPending ? <Skeleton /> : <LoadError error={account.error} onRetry={() => void account.refetch()} />}
      </Card>
    );
  }

  const { balance } = account.data;
  return (
    <Card labelledBy={titleId} gap={4}>
      <h2 id={titleId} className="font-medium text-body">
        {balanceTitle(balance)}
      </h2>
      <Money amount={magnitude(balance)} hero />
      {sideOf(balance) === 'owes' && <Notice tone="warning">{t('home.debtNote')}</Notice>}
    </Card>
  );
}

/** The work orders of which pieces are still with him, the soonest due first. */
function WorkCard() {
  const titleId = useId();
  const work = useQuery({ queryKey: queryKeys.work, queryFn: homeApi.work });

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('home.work')} hint={t('home.workHint')} />
      {work.isPending ? (
        <Skeleton rows={3} />
      ) : work.isError ? (
        <LoadError error={work.error} onRetry={() => void work.refetch()} />
      ) : (
        <WorkList workOrders={workWithHim(work.data.workOrders)} />
      )}
    </Card>
  );
}

function WorkList({ workOrders }: { workOrders: OwnWorkOrder[] }) {
  if (workOrders.length === 0) {
    return <p className="text-body">{t('home.noWork')}</p>;
  }

  return (
    <ul className="flex flex-col divide-y divide-line-soft">
      {workOrders.map((workOrder) => (
        <li key={workOrder.id} className="flex flex-col gap-1 py-3 first:pt-0 last:pb-0">
          <div className="flex items-center justify-between gap-2">
            <span className="font-bold text-ink">
              {t('home.workOrder', { number: toPersianDigits(String(workOrder.number)) })}
            </span>
            {workOrder.isLate && <StatusBadge tone="warning">{t('home.late')}</StatusBadge>}
          </div>
          <p className="text-ink-soft">{jobOf(workOrder)}</p>
          <p className="text-sm text-body">{outLine(workOrder)}</p>
          <p className={`text-sm ${workOrder.isLate ? 'text-warning' : 'text-muted'}`}>{returnLine(workOrder)}</p>
        </li>
      ))}
    </ul>
  );
}
