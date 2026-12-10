import { formatDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { jobTitle } from './issueSteps';
import type { OpenWorkOrder } from './workOrdersApi';

const digits = (value: number) => toPersianDigits(String(value));

const columns: Column<OpenWorkOrder>[] = [
  {
    header: t('issue.columnWorkOrder'),
    place: 'title',
    cell: (row) => t('issue.workOrder', { number: digits(row.number) }),
  },
  { header: t('issue.columnJob'), place: 'detail', cell: (row) => jobTitle(row.part, row.product) },
  {
    header: t('issue.columnOut'),
    place: 'detail',
    cell: (row) => t('issue.out', { out: digits(row.outstanding), quantity: digits(row.quantity) }),
  },
  {
    header: t('issue.columnReturn'),
    place: 'detail',
    cell: (row) => t('issue.returnOn', { date: formatDay(row.dueOn) }),
  },
  {
    header: t('issue.columnMarks'),
    place: 'end',
    cell: (row) =>
      (row.isLate || row.reworkOutstanding > 0) && (
        <span className="flex flex-wrap justify-end gap-1">
          {row.isLate && <StatusBadge tone="warning">{t('orders.late')}</StatusBadge>}
          {row.reworkOutstanding > 0 && (
            <StatusBadge tone="warning">{t('issue.reworkBadge', { count: digits(row.reworkOutstanding) })}</StatusBadge>
          )}
        </span>
      ),
  },
];

/**
 * A contractor's work orders: what each is, how many pieces are with him, the day due, late and
 * rework marked in words. One all back and not settled yet is greyed and marked «تمام‌شده». Shown
 * where he is given work (2.9), each opening its page, and where the one he brought is picked (2.9b).
 */
export function OpenWorkTable({
  rows,
  label,
  rowLink,
  emptyText,
}: {
  rows: readonly OpenWorkOrder[];
  label: string;
  rowLink: (row: OpenWorkOrder) => string;
  emptyText: string;
}) {
  return (
    <DataTable
      rows={rows}
      columns={columns}
      rowKey={(row) => row.id}
      rowLink={rowLink}
      inactive={(row) => row.outstanding === 0}
      inactiveLabel={t('workOrder.finished')}
      label={label}
      emptyText={emptyText}
      wrapDetails
    />
  );
}
