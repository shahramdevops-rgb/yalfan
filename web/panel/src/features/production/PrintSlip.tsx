import type { ReactNode } from 'react';
import { formatDate, formatWeekdayDay } from '../../shared/format/dates';
import { toPersianDigits } from '../../shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Button } from '../../shared/ui/Button';
import type { ButtonVariant } from '../../shared/ui/buttonStyle';
import { Money } from '../../shared/ui/Money';
import { PrintSheet } from '../../shared/ui/PrintSheet';
import { jobTitle } from './issueSteps';
import { mayPrint } from './workOrderChanges';
import type { WorkOrderDetails } from './workOrdersApi';

const digits = (value: number) => toPersianDigits(String(value));

/**
 * «چاپ برگه» and the paper it prints (task 2.9d, ADR 0003 points 23 to 27). Printing is optional: the
 * workshop may never do it, so it never opens by itself, never takes the focus and records nothing.
 * Nothing is drawn for a work order that has nothing out.
 */
export function PrintSlip({
  workOrder,
  variant,
  disabled,
}: {
  workOrder: WorkOrderDetails;
  variant: ButtonVariant;
  disabled?: boolean;
}) {
  if (!mayPrint(workOrder)) {
    return null;
  }

  return (
    <>
      <Button variant={variant} disabled={disabled} onClick={() => window.print()}>
        {t('slip.print')}
      </Button>
      <PrintSheet paper="a5">
        <Slip workOrder={workOrder} />
      </PrintSheet>
    </>
  );
}

/**
 * The paper: what the work order was issued with, and nothing else. Never the model's rate, which
 * would tell him that his differs, nor his account, IBAN or mobile: a paper is read by others.
 */
function Slip({ workOrder }: { workOrder: WorkOrderDetails }) {
  const { number, contractor, part, product, productionOrder, quantity, takenBack, rate, issuedAt, dueOn } = workOrder;

  return (
    <section className="flex flex-col gap-6 text-ink" aria-label={t('workOrder.title', { number: digits(number) })}>
      <header className="flex items-end justify-between gap-4 border-b-2 border-ink pb-3">
        <span className="text-lg font-bold">{t('slip.workshop')}</span>
        <span className="shrink-0 text-3xl font-bold">{t('workOrder.title', { number: digits(number) })}</span>
      </header>
      <dl className="flex flex-col">
        <Row label={t('workOrder.contractor')}>
          <span className="text-lg font-bold">{contractor.fullName}</span>
        </Row>
        <Row label={t('issue.jobLabel')}>{jobTitle(part, product)}</Row>
        <Row label={t('issue.columnOrder')}>{digits(productionOrder.number)}</Row>
        <Row label={t('issue.countLabel')}>
          <span className="text-xl font-bold">{t('issue.pieces', { count: digits(quantity) })}</span>
          <span className="block text-sm text-body">
            {takenBack > 0
              ? t('slip.takenBack', { taken: digits(takenBack), given: digits(quantity - takenBack) })
              : t('slip.countNote')}
          </span>
        </Row>
        <Row label={t('workOrder.issued')}>{formatDate(issuedAt)}</Row>
        <Row label={t('issue.returnLabel')}>
          <span className="font-bold">{formatWeekdayDay(dueOn)}</span>
        </Row>
        <Row label={t('issue.rateLabel')}>
          <Money amount={rate} />
        </Row>
      </dl>
    </section>
  );
}

/** Like `SummaryRow`, but always side by side: the paper is narrower than the screen that puts one under the other. */
function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-baseline gap-4 border-b border-line-strong py-2.5">
      <dt className="w-20 shrink-0 text-sm text-body">{label}</dt>
      <dd className="min-w-0 flex-1 wrap-break-word">{children}</dd>
    </div>
  );
}
