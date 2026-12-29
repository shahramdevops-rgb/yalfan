import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useLayoutEffect, useRef, useState, type RefObject } from 'react';
import { useParams } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { formatDate, formatWeekdayDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { payOf } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { ButtonLink, TextLink } from '../../shared/ui/Links';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { useSession } from '../auth/useSession';
import { CancelForm } from './CancelForm';
import { MoveForm, type ChangeFormProps } from './MoveForm';
import { modelTitle } from './orderForm';
import { PrintSlip } from './PrintSlip';
import { mayCorrect, receiveAddress, workOrderAddress } from './receiveSteps';
import { SummaryRow } from '../../shared/ui/SummaryRow';
import { useOneForm } from '../../shared/ui/useOneForm';
import type { WorkOrderForm, WorkOrderForms } from './workOrderForms';
import { useOthersChanges } from '../../shared/ui/useOthersChanges';
import { allMoved, mayCancel, mayCredit, mayHoldCredits, mayMove } from './workOrderChanges';
import { WorkOrderCredits } from './WorkOrderCredits';
import { WorkOrderRows } from './WorkOrderRows';
import { keepWorkOrder, workOrderKey, workOrdersApi, type WorkOrderDetails } from './workOrdersApi';

const digits = (value: number) => toPersianDigits(String(value));

/**
 * One work order (task 2.9b, ADR 0003, ADR 0035): what it was issued with, which never changes; what
 * came back, added up; and its rows in the order they were written, reversals, moves and
 * cancellation included. Changed here, one form at a time: its pieces moved to someone else, a
 * mistaken one cancelled (task 2.9c, ADR 0036), a wrong check corrected and an underpaid work order
 * made right with a credit (ADR 0041), the last two by the owner or the manager. Receiving has its
 * own page.
 */
export function WorkOrderPage() {
  const { id = '' } = useParams();
  const workOrder = useQuery({ queryKey: workOrderKey(id), queryFn: () => workOrdersApi.get(id) });
  const onlyKept = useOnlyKept(workOrder, id);

  // Read afresh when the page opens: what is with him is money, and a correction is made from it.
  if (workOrder.isPending || isReading(workOrder)) {
    return <ListSkeleton rows={6} />;
  }

  if (!workOrder.data || onlyKept) {
    return (
      <div className="flex max-w-3xl flex-col gap-4">
        <PageHeader back={{ to: receiveAddress.who, label: t('receive.toAll') }} />
        {toProblem(workOrder.error).code === 'production.work_order_not_found' ? (
          <p className="text-body">{t('workOrder.notFound')}</p>
        ) : (
          <LoadError error={workOrder.error} onRetry={() => void workOrder.refetch()} />
        )}
      </div>
    );
  }

  // Keyed by the work order, so nothing typed for one carries over to another.
  return <WorkOrderView key={workOrder.data.id} workOrder={workOrder.data} reload={() => workOrder.refetch()} />;
}

function WorkOrderView({ workOrder, reload }: { workOrder: WorkOrderDetails; reload: () => Promise<unknown> }) {
  const session = useSession();
  const queryClient = useQueryClient();
  const others = useOthersChanges(workOrder.revision);
  const form = useOneForm<WorkOrderForm>(workOrder.revision);
  // The row a move or the cancellation has just written, which takes the focus.
  const [written, setWritten] = useState<string | null>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const him = workOrder.contractor;
  const closed = workOrder.isCancelled || workOrder.settlement !== null;
  const role = session.status === 'signedIn' ? session.user.role : undefined;

  const onSaved: ChangeFormProps['onSaved'] = (next, movedTo) => {
    others.saved(next.revision);
    form.close();
    keepWorkOrder(queryClient, next, movedTo);
  };
  const onStale = async () => {
    others.refused();
    await reload();
  };

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader back={{ to: receiveAddress.which(him.id), label: t('receive.toList', { name: him.fullName }) }} />

      <Card gap={5}>
        <div className="flex flex-wrap items-center gap-3">
          <h1 ref={heading} tabIndex={-1} className="text-2xl font-bold outline-none">
            {t('workOrder.title', { number: digits(workOrder.number) })}
          </h1>
          <State workOrder={workOrder} />
        </div>
        {others.changed && (
          <div role="alert">
            <Notice tone="warning">{t('workOrder.changed')}</Notice>
          </div>
        )}
        <Issued workOrder={workOrder} />
        <Actions
          workOrder={workOrder}
          form={form}
          onSaved={(next, movedTo) => {
            onSaved(next, movedTo);
            setWritten(next.deliveries.at(-1)?.id ?? null);
          }}
          onStale={onStale}
          heading={heading}
        />
        {workOrder.settlement && (
          <Notice tone="warning">{t('workOrder.settledNote', { number: digits(workOrder.settlement.number) })}</Notice>
        )}
      </Card>

      <CameBack workOrder={workOrder} form={form} canCredit={mayCredit(role)} />

      <WorkOrderRows
        workOrder={workOrder}
        canCorrect={!closed && mayCorrect(role)}
        form={form}
        onSaved={onSaved}
        onStale={onStale}
        written={written}
      />
    </div>
  );
}

/**
 * What is done with the pieces still out: received, moved to someone else, or, while none has come
 * back, the whole work order cancelled; and its slip printed. What cannot be done is not shown, so a cancelled or settled
 * one shows nothing.
 */
function Actions({
  workOrder,
  form,
  onSaved,
  onStale,
  heading,
}: Omit<ChangeFormProps, 'line'> & { heading: RefObject<HTMLElement | null> }) {
  const moveButton = useRef<HTMLButtonElement>(null);
  const cancelButton = useRef<HTMLButtonElement>(null);
  // Where the focus goes when a form closes: the button that opened it, drawn again, or the work
  // order's number when it is not (moved, cancelled or settled meanwhile by someone else).
  const moveLine = useRef<HTMLElement>(null);
  const cancelLine = useRef<HTMLElement>(null);
  useLayoutEffect(() => {
    moveLine.current = moveButton.current ?? heading.current;
    cancelLine.current = cancelButton.current ?? heading.current;
  });

  const canMove = mayMove(workOrder);
  const canCancel = mayCancel(workOrder);
  const moving = canMove && form.open === 'move';
  const cancelling = canCancel && form.open === 'cancel';

  if (workOrder.outstanding === 0) {
    return null;
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap gap-3">
        <ButtonLink to={receiveAddress.count(workOrder.id)}>{t('workOrder.receive')}</ButtonLink>
        {canMove && !moving && (
          <Button ref={moveButton} variant="secondary" disabled={form.busy} onClick={() => form.show('move')}>
            {t('moveWork.open')}
          </Button>
        )}
        {canCancel && !cancelling && (
          <Button ref={cancelButton} variant="danger" disabled={form.busy} onClick={() => form.show('cancel')}>
            {t('cancelWork.open')}
          </Button>
        )}
        <PrintSlip workOrder={workOrder} variant="link" disabled={form.busy} />
      </div>
      {moving && <MoveForm workOrder={workOrder} form={form} line={moveLine} onSaved={onSaved} onStale={onStale} />}
      {cancelling && (
        <CancelForm workOrder={workOrder} form={form} line={cancelLine} onSaved={onSaved} onStale={onStale} />
      )}
    </div>
  );
}

/** The work order's state beside its number, in words: cancelled, its settlement, all back, or late. */
function State({ workOrder }: { workOrder: WorkOrderDetails }) {
  if (workOrder.isCancelled) {
    return <StatusBadge>{t('workOrder.cancelled')}</StatusBadge>;
  }

  if (workOrder.settlement) {
    return (
      <StatusBadge tone="brand">{t('workOrder.settled', { number: digits(workOrder.settlement.number) })}</StatusBadge>
    );
  }

  if (allMoved(workOrder)) {
    return <StatusBadge>{t('workOrder.allMoved')}</StatusBadge>;
  }

  if (workOrder.outstanding === 0) {
    return <StatusBadge>{t('workOrder.finished')}</StatusBadge>;
  }

  return workOrder.isLate ? <StatusBadge tone="warning">{t('orders.late')}</StatusBadge> : null;
}

/** What it was issued with (ADR 0003): none of it ever changes. */
function Issued({ workOrder }: { workOrder: WorkOrderDetails }) {
  const { contractor, product, productionOrder, movedFrom } = workOrder;
  const otherRate = workOrder.rate !== workOrder.modelRate;

  return (
    <dl className="flex flex-col gap-3">
      <SummaryRow label={t('workOrder.contractor')}>
        <span className="flex flex-wrap items-center gap-2">
          <TextLink to={`/contractors/${contractor.id}`}>{contractor.fullName}</TextLink>
          {!contractor.isActive && <StatusBadge>{t('list.inactive')}</StatusBadge>}
        </span>
      </SummaryRow>
      <SummaryRow label={t('issue.jobLabel')}>
        {workOrder.part.name}
        {t('receive.comma')}
        <TextLink to={`/models/${product.id}`}>{modelTitle(product)}</TextLink>
      </SummaryRow>
      <SummaryRow label={t('issue.columnOrder')}>
        <TextLink to={`/orders/${productionOrder.id}`}>
          {t('issue.orderOf', { number: digits(productionOrder.number) })}
        </TextLink>
      </SummaryRow>
      {movedFrom && (
        <SummaryRow label={t('workOrder.movedFrom')}>
          <TextLink to={workOrderAddress(movedFrom.id)}>
            {t('receive.workOrderOf', { number: digits(movedFrom.number), name: movedFrom.contractor.fullName })}
          </TextLink>
        </SummaryRow>
      )}
      <SummaryRow label={t('workOrder.issued')}>{formatDate(workOrder.issuedAt)}</SummaryRow>
      <SummaryRow label={t('issue.returnLabel')}>{formatWeekdayDay(workOrder.dueOn)}</SummaryRow>
      <SummaryRow label={t('issue.rateLabel')}>
        <Money amount={workOrder.rate} />
        {otherRate && (
          <span className="mt-2 flex flex-col gap-0.5">
            <span className="text-sm text-muted">{t('workOrder.otherRate')}</span>
            <Money amount={workOrder.modelRate} muted />
          </span>
        )}
      </SummaryRow>
    </dl>
  );
}

/** What came back, added up from the checks that stand (ADR 0035 point 5), and what it has paid, credits included. */
function CameBack({
  workOrder,
  form,
  canCredit,
}: {
  workOrder: WorkOrderDetails;
  form: WorkOrderForms;
  canCredit: boolean;
}) {
  const titleId = useId();
  const { quantity, accepted, rejected, takenBack, outstanding, reworkOutstanding } = workOrder;

  return (
    <Card labelledBy={titleId}>
      <CardHeader id={titleId} title={t('workOrder.counts')} hint={t('workOrder.countsHint')} />
      <dl className="flex flex-wrap gap-x-10 gap-y-4">
        <Figure label={t('workOrder.given')} count={quantity} />
        <Figure label={t('receive.accepted')} count={accepted} />
        <Figure label={t('receive.rejected')} count={rejected} />
        {takenBack > 0 && <Figure label={t('workOrder.takenBack')} count={takenBack} />}
        <Figure
          label={t('workOrder.withHim')}
          count={outstanding}
          note={reworkOutstanding > 0 ? t('receive.nRework', { count: digits(reworkOutstanding) }) : undefined}
        />
      </dl>
      <div className="flex flex-col gap-1 border-t border-line-soft pt-4">
        <span className="text-xs text-muted">{t('workOrder.pay')}</span>
        <Money amount={payOf(accepted, workOrder.rate)} large />
      </div>
      {mayHoldCredits(workOrder) && <WorkOrderCredits workOrder={workOrder} form={form} canCredit={canCredit} />}
    </Card>
  );
}

/** One number with its word over it, and under it what part of it needs noticing. */
function Figure({ label, count, note }: { label: string; count: number; note?: string }) {
  return (
    <div className="flex flex-col items-start gap-1">
      <dt className="text-sm text-muted">{label}</dt>
      <dd className="flex flex-col items-start gap-1 text-2xl font-bold text-ink">
        {digits(count)}
        {note && <StatusBadge tone="warning">{note}</StatusBadge>}
      </dd>
    </div>
  );
}
