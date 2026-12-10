import { formatDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { jobTitle } from '../production/issueSteps';
import { workOrderAddress } from '../production/receiveSteps';
import type { WorkOrderOut } from './reportsApi';

const digits = (value: number) => toPersianDigits(String(value));

const columns: Column<WorkOrderOut>[] = [
  {
    header: t('issue.columnWorkOrder'),
    place: 'title',
    cell: (row) => t('issue.workOrder', { number: digits(row.number) }),
  },
  {
    header: t('reports.columnContractor'),
    place: 'detail',
    // Marked, not greyed: a switched-off contractor still holding pieces is the one to call first.
    cell: (row) => (
      <>
        {row.contractor.fullName}
        {!row.contractor.isActive && (
          <>
            {' '}
            <StatusBadge>{t('list.inactive')}</StatusBadge>
          </>
        )}
      </>
    ),
  },
  { header: t('issue.columnJob'), place: 'detail', cell: (row) => jobTitle(row.part, row.product) },
  {
    header: t('issue.columnOut'),
    place: 'detail',
    cell: (row) => t('issue.out', { out: digits(row.outstanding), quantity: digits(row.given) }),
  },
  {
    header: t('issue.columnReturn'),
    place: 'detail',
    cell: (row) => formatDay(row.dueOn),
    cardCell: (row) => t('issue.returnOn', { date: formatDay(row.dueOn) }),
  },
  {
    header: t('issue.columnMarks'),
    place: 'end',
    cell: (row) =>
      (row.daysLate > 0 || row.reworkOutstanding > 0) && (
        <span className="flex flex-wrap justify-end gap-1">
          {row.daysLate > 0 && (
            <StatusBadge tone="warning">{t('reports.daysLate', { count: digits(row.daysLate) })}</StatusBadge>
          )}
          {row.reworkOutstanding > 0 && (
            <StatusBadge tone="warning">{t('issue.reworkBadge', { count: digits(row.reworkOutstanding) })}</StatusBadge>
          )}
        </span>
      ),
  },
];

/**
 * Work orders with pieces still out (ADR 0043 point 5): the work order, which opens its page, its
 * contractor, the job, the pieces still with him of those it holds, the day due back, and the days late
 * and the rework in words. In the order the API gives, the late ones first. Shown in the report and, the
 * late ones only, on the panel's home page.
 */
export function WorkOutTable({
  rows,
  label,
  emptyText,
}: {
  rows: readonly WorkOrderOut[];
  label: string;
  emptyText: string;
}) {
  return (
    <DataTable
      rows={rows}
      columns={columns}
      rowKey={(row) => row.id}
      rowLink={(row) => workOrderAddress(row.id)}
      label={label}
      emptyText={emptyText}
      wrapDetails
    />
  );
}
