import { useQuery } from '@tanstack/react-query';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { useId, type ReactNode } from 'react';
import { ownApi, ownKeys, type OwnWorkOrder } from '../../shared/api/own';
import { t } from '../../shared/i18n/fa';
import { BackLink } from '../../shared/ui/Links';
import { LoadError, Skeleton } from '../../shared/ui/QueryStates';
import { workDone, workWithHim } from './work';
import { WorkOrderList } from './WorkOrderItem';

/**
 * Every work order ever given to him (10.4c, ADR 0050): what is still with him, the soonest due
 * first as on his home, then what is all back, the newest first. Each opens its own page.
 */
export function WorkListPage() {
  const work = useQuery({ queryKey: ownKeys.work, queryFn: ownApi.work });

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <BackLink to="/" />
        <h1 className="text-2xl font-bold">{t('work.title')}</h1>
      </div>
      {work.isPending ? (
        <Card>
          <Skeleton rows={4} />
        </Card>
      ) : work.isError ? (
        <Card>
          <LoadError error={work.error} onRetry={() => void work.refetch()} />
        </Card>
      ) : (
        <Groups workOrders={work.data.workOrders} />
      )}
    </div>
  );
}

function Groups({ workOrders }: { workOrders: OwnWorkOrder[] }) {
  const withHim = workWithHim(workOrders);
  const done = workDone(workOrders);

  return (
    <>
      <Group title={t('work.withHim')} hint={t('work.withHimHint')}>
        {withHim.length === 0 ? (
          <p className="text-body">{t('home.noWork')}</p>
        ) : (
          <WorkOrderList workOrders={withHim} />
        )}
      </Group>
      <Group title={t('work.done')} hint={t('work.doneHint')}>
        {done.length === 0 ? <p className="text-body">{t('work.noneDone')}</p> : <WorkOrderList workOrders={done} />}
      </Group>
    </>
  );
}

function Group({ title, hint, children }: { title: string; hint: string; children: ReactNode }) {
  const titleId = useId();
  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={title} hint={hint} />
      {children}
    </Card>
  );
}
