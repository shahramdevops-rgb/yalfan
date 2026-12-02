import { useEffect, useRef } from 'react';
import { formatDay } from '../../shared/format/dates';
import { toPersianDigits } from '../../shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Card, CardHeader } from '../../shared/ui/Card';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { TextLink } from '../../shared/ui/Links';
import { Notice } from '../../shared/ui/Notice';
import { StatusBadge } from '../../shared/ui/StatusBadge';
import { focusVisible } from '../../shared/ui/focusVisible';
import { addressOf, jobTitle, reworkOf } from './issueSteps';
import type { ContractorJob, ContractorJobs, OpenWorkOrder } from './workOrdersApi';

const digits = (value: number) => toPersianDigits(String(value));

/** «فلانی ۵ تکهٔ برگشتی برای تعمیر دارد که هنوز نیاورده»: said before he is given more work, as drawn in 2.0. */
export function ReworkNotice({ name, open }: { name: string; open: readonly OpenWorkOrder[] }) {
  const rework = reworkOf(open);
  return rework > 0 ? <Notice tone="warning">{t('issue.rework', { name, count: digits(rework) })}</Notice> : null;
}

function jobColumns(): Column<ContractorJob>[] {
  return [
    { header: t('issue.columnOrder'), place: 'lead', cell: (job) => digits(job.order.number) },
    { header: t('issue.columnJob'), place: 'title', cell: (job) => jobTitle(job.part, job.product) },
    {
      header: t('issue.columnLeft'),
      place: 'detail',
      cell: (job) => t('issue.left', { count: digits(job.piecesLeft) }),
    },
    {
      header: t('issue.columnDue'),
      place: 'detail',
      cell: (job) => (job.order.dueOn ? t('orders.due', { date: formatDay(job.order.dueOn) }) : t('orders.noDue')),
    },
    {
      header: t('issue.noRate'),
      place: 'end',
      cell: (job) => !job.hasRate && <TextLink to={`/models/${job.product.id}`}>{t('issue.writeRate')}</TextLink>,
    },
  ];
}

const jobKey = (job: ContractorJob) => `${job.order.id}/${job.part.id}`;

/**
 * Step 2, «چه کاری؟» (as drawn in 2.0): the open orders' outside parts of his kinds of work that
 * have pieces left, oldest order first (decided on the plan of 2.9), each row opening the next step;
 * a part with no rate is greyed, opens nothing, and links to its model's page, since a work order
 * copies the rate of the day (ADR 0003). Under them, the work still with him. The focus goes to the
 * first job, so the keyboard picks it with Enter.
 */
export function JobStep({
  jobs,
  open,
  refusal,
}: {
  jobs: ContractorJobs;
  open: readonly OpenWorkOrder[];
  refusal: string | null;
}) {
  const { contractor } = jobs;
  const name = contractor.fullName;
  const box = useRef<HTMLDivElement>(null);
  const link = (job: ContractorJob) =>
    job.hasRate && contractor.isActive
      ? addressOf('count', { contractor: contractor.id, order: job.order.id, part: job.part.id })
      : undefined;
  // Only when the step is drawn: a refetch must not pull the focus back.
  const first = useRef(jobs.jobs.map(link).find((address) => address !== undefined));
  useEffect(() => {
    if (first.current) {
      focusVisible(box.current, `a[href="${first.current}"]`);
    }
  }, []);

  if (!contractor.isActive) {
    return (
      <div className="flex flex-col items-start gap-2">
        <Notice tone="warning">{t('issue.inactive', { name })}</Notice>
        <TextLink to={`/contractors/${contractor.id}`}>{t('issue.toContractor', { name })}</TextLink>
      </div>
    );
  }

  return (
    <>
      {refusal && <Notice tone="danger">{refusal}</Notice>}
      <ReworkNotice name={name} open={open} />
      <div ref={box}>
        <Card gap={4}>
          <CardHeader title={t('issue.jobsTitle', { name })} hint={t('issue.jobsHint')} />
          <DataTable
            rows={jobs.jobs}
            columns={jobColumns()}
            rowKey={jobKey}
            rowLink={link}
            inactive={(job) => !job.hasRate}
            inactiveLabel={t('issue.noRate')}
            label={t('issue.jobsTitle', { name })}
            emptyText={t('issue.noJobs')}
          />
          {jobs.jobs.some((job) => !job.hasRate) && <p className="text-sm text-muted">{t('issue.noRateHint')}</p>}
        </Card>
      </div>
      {open.length > 0 && <OpenWorkCard name={name} open={open} />}
    </>
  );
}

const openColumns: Column<OpenWorkOrder>[] = [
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
 * The work still with him (as drawn in 2.0): each work order, what it is, how many pieces are with
 * him, the day due, late and rework marked in words. Read only here; receiving builds on it (2.9b).
 */
export function OpenWorkCard({ name, open }: { name: string; open: readonly OpenWorkOrder[] }) {
  return (
    <Card gap={4}>
      <CardHeader title={t('issue.openTitle', { name })} />
      <DataTable
        rows={open}
        columns={openColumns}
        rowKey={(row) => row.id}
        label={t('issue.openTitle', { name })}
        emptyText=""
        wrapDetails
      />
    </Card>
  );
}
