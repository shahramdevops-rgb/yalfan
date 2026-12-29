import { useQuery } from '@tanstack/react-query';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Card } from '@yalfan/shared/ui/Card';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { shareText } from './reports';
import { reportKey, reportsApi, type ContractorQuality } from './reportsApi';

const digits = (value: number) => toPersianDigits(String(value));

/** A count with its share of the pieces finished beside it, or alone when nothing is finished yet. */
const withShare = (count: string, share: string | null) =>
  share === null ? count : t('reports.withShare', { count, share });

const reworkShare = (row: ContractorQuality) => shareText(row.rework, row.finished);
const rejectedShare = (row: ContractorQuality) => shareText(row.rejected, row.finished);

// Bare counts under their headings in the table; on a phone's card, which has no headings, each with its word.
const columns: Column<ContractorQuality>[] = [
  { header: t('list.columnName'), place: 'title', cell: (row) => row.contractor.fullName },
  {
    header: t('reports.quality.columnFinished'),
    place: 'detail',
    cell: (row) => (row.finished > 0 ? digits(row.finished) : t('reports.quality.noneFinished')),
    cardCell: (row) =>
      row.finished > 0
        ? t('reports.quality.finished', { count: digits(row.finished) })
        : t('reports.quality.noneFinished'),
  },
  {
    header: t('receive.accepted'),
    place: 'detail',
    cell: (row) => digits(row.accepted),
    cardCell: (row) => t('progress.accepted', { count: digits(row.accepted) }),
  },
  {
    header: t('reports.quality.columnRework'),
    place: 'detail',
    cell: (row) => withShare(digits(row.rework), reworkShare(row)),
    cardCell: (row) => withShare(t('reports.quality.rework', { count: digits(row.rework) }), reworkShare(row)),
  },
  {
    header: t('receive.rejected'),
    place: 'detail',
    cell: (row) => withShare(digits(row.rejected), rejectedShare(row)),
    cardCell: (row) => withShare(t('progress.rejected', { count: digits(row.rejected) }), rejectedShare(row)),
  },
  {
    header: t('issue.columnMarks'),
    place: 'end',
    cell: (row) => !row.contractor.isActive && <StatusBadge>{t('list.inactive')}</StatusBadge>,
  },
];

/**
 * The quality of each contractor's work over all time (ADR 0043 points 2, 3 and 6): the worst first, the
 * counts beside every share, because 1 of 2 is not 50 of 100. Each row opens the contractor's page.
 */
export function QualityReport() {
  const report = useQuery({ queryKey: reportKey.quality, queryFn: reportsApi.quality });
  const onlyKept = useOnlyKept(report);

  return (
    <Card gap={5}>
      <p className="text-sm text-muted">{t('reports.quality.hint')}</p>
      {isReading(report) ? (
        <ListSkeleton />
      ) : report.data && !onlyKept ? (
        <DataTable
          rows={report.data}
          columns={columns}
          rowKey={(row) => row.contractor.id}
          rowLink={(row) => `/contractors/${row.contractor.id}`}
          label={t('reports.tab.quality')}
          emptyText={t('reports.quality.empty')}
          wrapDetails
        />
      ) : (
        <LoadError error={report.error} onRetry={() => void report.refetch()} />
      )}
    </Card>
  );
}
