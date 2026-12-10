import { useQuery } from '@tanstack/react-query';
import { toProblem } from '@yalfan/shared/api/problem';
import { formatDate, formatWeekdayDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { payOf, payWithCredits } from '@yalfan/shared/format/money';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Money } from '@yalfan/shared/ui/Money';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { useId, type ReactNode } from 'react';
import { useParams } from 'react-router';
import {
  ownApi,
  ownKeys,
  type OwnWorkOrder,
  type OwnWorkOrderDetails,
  type OwnWorkOrderRow,
} from '../../shared/api/own';
import { errorMessage, t } from '../../shared/i18n/fa';
import { AppLink, BackLink, thumbLink } from '../../shared/ui/Links';
import { settlementAddress } from '../account/account';
import { LoadError, Skeleton } from '../../shared/ui/QueryStates';
import {
  countNote,
  countsText,
  creditsOf,
  isId,
  jobOf,
  rowMoment,
  rowTitle,
  stateOf,
  workAddress,
  type OwnCredit,
} from './work';

const digits = (value: number) => toPersianDigits(String(value));
const notFound = 'production.work_order_not_found';

/**
 * One of his work orders (10.4c, ADR 0050): what his slip says, what came back and what it has paid,
 * and every row written on it with the reason the office typed. Read only: nothing is done here.
 */
export function WorkOrderPage() {
  const { id } = useParams();
  return (
    <div className="flex flex-col gap-6">
      <BackLink to={workAddress} />
      {isId(id) ? <WorkOrderOf id={id} /> : <NotFound />}
    </div>
  );
}

function WorkOrderOf({ id }: { id: string }) {
  const details = useQuery({
    queryKey: ownKeys.workOrder(id),
    queryFn: () => ownApi.workOrder(id),
    // Another contractor's, or none: asking again finds nothing more (ADR 0047 point 3).
    retry: (count, error) => count < 1 && toProblem(error).code !== notFound,
  });

  if (details.isPending) {
    return (
      <Card>
        <Skeleton rows={5} />
      </Card>
    );
  }

  if (details.isError) {
    return toProblem(details.error).code === notFound ? (
      <NotFound />
    ) : (
      <Card>
        <LoadError error={details.error} onRetry={() => void details.refetch()} />
      </Card>
    );
  }

  return <WorkOrderView details={details.data} />;
}

function NotFound() {
  return <h1 className="text-2xl font-bold">{errorMessage(notFound)}</h1>;
}

function WorkOrderView({ details: { workOrder, rows } }: { details: OwnWorkOrderDetails }) {
  return (
    <>
      <Slip workOrder={workOrder} />
      <CameBack workOrder={workOrder} />
      <Rows rows={rows} />
    </>
  );
}

/** What his slip says (ADR 0003 point 26): his rate, never the model's; and its settlement once settled. */
function Slip({ workOrder }: { workOrder: OwnWorkOrder }) {
  const state = stateOf(workOrder);
  const note = countNote(workOrder);
  const late = workOrder.isLate && workOrder.outstanding > 0;

  return (
    <Card gap={4}>
      <div className="flex flex-col gap-1">
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-2xl font-bold">{t('work.workOrder', { number: digits(workOrder.number) })}</h1>
          {state && <StatusBadge tone={state.tone}>{state.word}</StatusBadge>}
        </div>
        <p className="text-lg text-ink-soft">{jobOf(workOrder)}</p>
      </div>
      <dl className="flex flex-col">
        <Row label={t('workOrder.stage')}>{workOrder.stage}</Row>
        <Row label={t('workOrder.order')}>{digits(workOrder.productionOrderNumber)}</Row>
        <Row label={t('workOrder.count')}>
          <span className="text-lg font-bold">{t('workOrder.pieces', { count: digits(workOrder.quantity) })}</span>
          {note && <span className="block text-sm text-body">{note}</span>}
        </Row>
        <Row label={t('workOrder.issued')}>{formatDate(workOrder.issuedAt)}</Row>
        <Row label={t('workOrder.returnBy')}>
          <span className={`font-bold ${late ? 'text-warning' : ''}`}>{formatWeekdayDay(workOrder.dueOn)}</span>
        </Row>
        <Row label={t('workOrder.rate')}>
          <Money amount={workOrder.rate} />
        </Row>
      </dl>
      {workOrder.settlementNumber !== null && (
        <div className="flex flex-col">
          <p className="text-sm text-body">
            {t('workOrder.settledNote', { number: digits(workOrder.settlementNumber) })}
          </p>
          <AppLink to={settlementAddress(workOrder.settlementNumber)} className={thumbLink}>
            {t('workOrder.receipt', { number: digits(workOrder.settlementNumber) })}
          </AppLink>
        </div>
      )}
    </Card>
  );
}

/** A line of the slip: its word, and beside it what it says. */
function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-baseline gap-4 border-b border-line-soft py-2.5 last:border-b-0">
      <dt className="w-24 shrink-0 text-sm text-muted">{label}</dt>
      <dd className="min-w-0 flex-1 wrap-break-word text-ink">{children}</dd>
    </div>
  );
}

/** What came back, added up from the checks that stand (ADR 0035 point 5), and what it has paid. */
function CameBack({ workOrder }: { workOrder: OwnWorkOrder }) {
  const titleId = useId();
  const { quantity, accepted, rejected, takenBack, outstanding, reworkOutstanding } = workOrder;

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('workOrder.cameBack')} hint={t('workOrder.cameBackHint')} />
      <dl className="grid grid-cols-3 gap-4">
        <Figure label={t('workOrder.given')} count={quantity} />
        <Figure label={t('workOrder.accepted')} count={accepted} />
        <Figure label={t('workOrder.rejected')} count={rejected} />
        {takenBack > 0 && <Figure label={t('workOrder.takenBack')} count={takenBack} />}
        <Figure
          label={t('workOrder.withHim')}
          count={outstanding}
          note={reworkOutstanding > 0 ? t('work.nRework', { count: digits(reworkOutstanding) }) : undefined}
        />
      </dl>
      <div className="flex flex-col gap-1 border-t border-line-soft pt-4">
        <span className="text-sm text-muted">{t('workOrder.pay')}</span>
        <Money amount={payOf(accepted, workOrder.rate)} large />
      </div>
      <Credits workOrder={workOrder} />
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

/**
 * The credits the office gave on it, read from his account (ADR 0041), each with why, and the pay
 * with those that stand, as the panel's page of the same work order says it.
 */
function Credits({ workOrder }: { workOrder: OwnWorkOrder }) {
  const account = useQuery({ queryKey: ownKeys.account, queryFn: ownApi.account });

  if (account.isPending) {
    return <Skeleton rows={1} />;
  }

  if (account.isError) {
    return <LoadError error={account.error} onRetry={() => void account.refetch()} />;
  }

  const credits = creditsOf(account.data.entries, workOrder.id);
  if (credits.length === 0) {
    return null;
  }

  const total = payWithCredits(workOrder, credits);
  return (
    <>
      <ul className="flex flex-col gap-3">
        {credits.map((credit) => (
          <CreditLine key={credit.id} credit={credit} />
        ))}
      </ul>
      {total !== null && (
        <div className="flex flex-col gap-1 border-t border-line-soft pt-4">
          <span className="text-sm text-muted">{t('workOrder.payWithCredits')}</span>
          <Money amount={total} large />
        </div>
      )}
    </>
  );
}

function CreditLine({ credit }: { credit: OwnCredit }) {
  return (
    <li className="flex items-start justify-between gap-4">
      <span className="flex min-w-0 flex-col gap-0.5">
        <span className="flex flex-wrap items-center gap-2">
          <span className={credit.takenBack ? 'text-faint' : 'font-medium text-ink'}>{t('workOrder.credit')}</span>
          {credit.takenBack && <StatusBadge>{t('workOrder.reversed')}</StatusBadge>}
        </span>
        {credit.reason && (
          <span className="text-sm text-body">{t('workOrder.creditFor', { reason: credit.reason })}</span>
        )}
        {credit.takenBackFor && (
          <span className="text-sm text-body">{t('workOrder.reason', { reason: credit.takenBackFor })}</span>
        )}
        <span className="text-xs text-muted">{formatDate(credit.recordedAt)}</span>
      </span>
      <span className={`shrink-0 ${credit.takenBack ? 'line-through' : ''}`}>
        <Money amount={credit.amount} muted={credit.takenBack} />
      </span>
    </li>
  );
}

/**
 * Every row written on it, in order (ADR 0035, ADR 0036): his deliveries, a wrong check taken back
 * with the office's reason and the check that replaced it, pieces taken back from him, and the
 * cancellation. Nothing is rubbed out: a check taken back stays, struck out.
 */
function Rows({ rows }: { rows: OwnWorkOrderRow[] }) {
  const titleId = useId();
  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('workOrder.rows')} hint={t('workOrder.rowsHint')} />
      {rows.length === 0 ? (
        <p className="text-body">{t('workOrder.noRows')}</p>
      ) : (
        <ol className="flex flex-col divide-y divide-line-soft">
          {rows.map((row) => (
            <RowLine key={row.number} row={row} />
          ))}
        </ol>
      )}
    </Card>
  );
}

function RowLine({ row }: { row: OwnWorkOrderRow }) {
  const reversed = row.reversedBy !== null;
  const counts = countsText(row);
  const tone = reversed ? 'text-faint line-through' : row.kind === 'reversal' ? 'text-muted' : 'text-ink-soft';

  return (
    <li className="flex flex-col gap-0.5 py-3 first:pt-0 last:pb-0">
      <p className="flex flex-wrap items-center gap-2">
        <span className={`font-medium ${reversed ? 'text-faint' : 'text-ink'}`}>{rowTitle(row)}</span>
        {reversed && <StatusBadge>{t('workOrder.reversed')}</StatusBadge>}
      </p>
      {counts && row.kind !== 'move' && row.kind !== 'cancellation' && <p className={tone}>{counts}</p>}
      {row.reason && <p className="text-sm text-body">{t('workOrder.reason', { reason: row.reason })}</p>}
      <p className="text-xs text-muted">{rowMoment(row)}</p>
    </li>
  );
}
