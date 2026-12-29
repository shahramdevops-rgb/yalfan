import { useQuery } from '@tanstack/react-query';
import type { ComponentType } from 'react';
import { Navigate, useParams } from 'react-router';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { t } from '../../shared/i18n/fa';
import { Card } from '@yalfan/shared/ui/Card';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { TabLinks } from '../../shared/ui/TabLinks';
import { BalancesReport } from './BalancesReport';
import { QualityReport } from './QualityReport';
import { isReportTab, reportAddress, reportTabs, workOutSummary, type ReportTab } from './reports';
import { reportKey, reportsApi } from './reportsApi';
import { WorkOutTable } from './WorkOutTable';

const reports: Record<ReportTab, ComponentType> = {
  'work-out': WorkOutReport,
  balances: BalancesReport,
  quality: QualityReport,
};

/**
 * The contractors' three reports (task 2.11b, ADR 0043 point 8), a tab each, the tab in the address so a
 * link, a reload and the back button open the same one. Every staff role reads them: they show nothing an
 * account does not, and no IBAN (point 7). No search and no pages: about forty contractors and a few
 * dozen work orders out fit one table (point 9).
 */
export function ReportsPage() {
  const { tab } = useParams();
  if (!isReportTab(tab)) {
    return <Navigate to={reportAddress(reportTabs[0])} replace />;
  }

  const Report = reports[tab];

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t('reports.title')} hint={t('reports.hint')} />

      <TabLinks
        label={t('reports.title')}
        tabs={reportTabs.map((each) => ({ to: reportAddress(each), label: t(`reports.tab.${each}`) }))}
      />

      <Report key={tab} />
    </div>
  );
}

/**
 * Every work order with pieces still out, the late ones first. Drawn only from a read made on opening:
 * the report is read to call about a slip, and a list kept from an earlier visit may name one already
 * brought back.
 */
function WorkOutReport() {
  const report = useQuery({ queryKey: reportKey.workOut, queryFn: reportsApi.workOut });
  const onlyKept = useOnlyKept(report);

  return (
    <Card gap={4}>
      {isReading(report) ? (
        <ListSkeleton />
      ) : report.data && !onlyKept ? (
        <>
          {report.data.length > 0 && <p className="text-body">{workOutSummary(report.data)}</p>}
          <WorkOutTable rows={report.data} label={t('reports.tab.work-out')} emptyText={t('reports.workOut.empty')} />
        </>
      ) : (
        <LoadError error={report.error} onRetry={() => void report.refetch()} />
      )}
    </Card>
  );
}
