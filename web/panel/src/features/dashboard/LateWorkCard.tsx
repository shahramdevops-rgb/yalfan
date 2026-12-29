import { useQuery } from '@tanstack/react-query';
import { useId } from 'react';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { t } from '../../shared/i18n/fa';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { TextLink } from '../../shared/ui/Links';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { lateOnly, reportAddress } from '../reports/reports';
import { reportKey, reportsApi } from '../reports/reportsApi';
import { WorkOutTable } from '../reports/WorkOutTable';

/**
 * Every late work order, on the page the panel opens at, so the manager is told without looking for it
 * (added 1405/09/08; the SMS comes in 10.5). All of them, never the first few: one hidden behind «more» is
 * the one the card is there for. With none late the card stays and says so, because a missing card reads
 * as one that did not load. It reads the work out report and keeps its late rows.
 */
export function LateWorkCard() {
  const titleId = useId();
  const workOut = useQuery({ queryKey: reportKey.workOut, queryFn: reportsApi.workOut });
  const onlyKept = useOnlyKept(workOut);

  return (
    <Card labelledBy={titleId} gap={4}>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <CardHeader id={titleId} title={t('dashboard.late')} hint={t('dashboard.lateHint')} />
        <TextLink to={reportAddress('work-out')}>{t('dashboard.allWorkOut')}</TextLink>
      </div>
      {isReading(workOut) ? (
        <ListSkeleton rows={2} />
      ) : workOut.data && !onlyKept ? (
        <WorkOutTable rows={lateOnly(workOut.data)} label={t('dashboard.late')} emptyText={t('dashboard.noneLate')} />
      ) : (
        <LoadError error={workOut.error} onRetry={() => void workOut.refetch()} />
      )}
    </Card>
  );
}
