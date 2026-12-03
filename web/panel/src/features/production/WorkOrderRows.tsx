import { useQueryClient } from '@tanstack/react-query';
import { useId, useLayoutEffect, useRef, useState, type FormEvent, type KeyboardEvent, type RefObject } from 'react';
import { toProblem } from '../../shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { formatDate, formatTime } from '../../shared/format/dates';
import { toPersianDigits } from '../../shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Button } from '../../shared/ui/Button';
import { Card, CardHeader } from '../../shared/ui/Card';
import { InsetForm } from '../../shared/ui/Form';
import { TextLink } from '../../shared/ui/Links';
import { Money } from '../../shared/ui/Money';
import { Notice } from '../../shared/ui/Notice';
import { StatusBadge } from '../../shared/ui/StatusBadge';
import { TextField } from '../../shared/ui/TextField';
import { toast } from '../../shared/ui/toasts';
import { CheckCounts } from './CheckCounts';
import {
  correctionStart,
  countNames,
  countsOf,
  countsText,
  missingCounts,
  payChange,
  staysText,
  totalOf,
  typedOf,
  workOrderAddress,
  type CheckCount,
} from './receiveSteps';
import { keepWorkOrder, workOrderChanged, workOrdersApi, type WorkOrderDetails } from './workOrdersApi';

type Row = WorkOrderDetails['deliveries'][number];

const digits = (value: number) => toPersianDigits(String(value));

/** The longest reason, as the API takes it (`WorkOrderDelivery.ReasonMaxLength`). */
const reasonMaxLength = 200;

interface RowsProps {
  workOrder: WorkOrderDetails;
  /** The owner or the manager, on a work order neither cancelled nor settled. */
  canCorrect: boolean;
  /** The revision a correction answered, before the work order is kept. */
  onSaved: (revision: number) => void;
  onStale: () => Promise<void>;
}

/**
 * Everything written on the work order, in order (ADR 0035, ADR 0036): deliveries, the reversals of
 * wrong ones, pieces moved to someone else, and the cancellation. A list edited where it stands,
 * not a table: a standing check opens its correction under itself, one at a time.
 */
export function WorkOrderRows({ workOrder, canCorrect, onSaved, onStale }: RowsProps) {
  const titleId = useId();
  // The revision the correction was opened from: once the work order has another, it was filled in
  // from what the page no longer shows, so it closes (the page says why).
  const [correcting, setCorrecting] = useState<{ id: string; revision: number } | null>(null);
  const open = correcting?.revision === workOrder.revision && canCorrect ? correcting.id : null;

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('workOrder.rows')} />
      {workOrder.deliveries.length === 0 ? (
        <p className="text-muted">{t('workOrder.noRows')}</p>
      ) : (
        <ol className="flex flex-col divide-y divide-line-soft">
          {workOrder.deliveries.map((row) => (
            <DeliveryRow
              key={row.id}
              row={row}
              workOrder={workOrder}
              canCorrect={canCorrect && row.kind === 'check' && row.reversedBy === null}
              correcting={open === row.id}
              onCorrect={() => setCorrecting({ id: row.id, revision: workOrder.revision })}
              onClose={() => setCorrecting(null)}
              onSaved={onSaved}
              onStale={onStale}
            />
          ))}
        </ol>
      )}
    </Card>
  );
}

/** «تحویل ۲», «برگشت تحویل ۱», or the pieces taken back. */
function rowTitle(row: Row): string {
  switch (row.kind) {
    case 'check':
      return t('workOrder.check', { number: digits(row.number) });
    case 'reversal':
      return t('workOrder.reversal', { number: digits(row.reverses ?? 0) });
    case 'move':
      return t('workOrder.move', { count: digits(row.takenBack) });
    case 'cancellation':
      return t('workOrder.cancellation', { count: digits(row.takenBack) });
  }
}

/** Only a check that stands reads as counted: one taken back is struck out, and its reversal is quiet. */
function countsTone(row: Row): string {
  if (row.reversedBy !== null) {
    return 'text-faint line-through';
  }

  return row.kind === 'reversal' ? 'text-muted' : 'text-ink-soft';
}

function DeliveryRow({
  row,
  workOrder,
  canCorrect,
  correcting,
  onCorrect,
  onClose,
  onSaved,
  onStale,
}: {
  row: Row;
  workOrder: WorkOrderDetails;
  canCorrect: boolean;
  correcting: boolean;
  onCorrect: () => void;
  onClose: () => void;
  onSaved: (revision: number) => void;
  onStale: () => Promise<void>;
}) {
  const item = useRef<HTMLLIElement>(null);
  const button = useRef<HTMLButtonElement>(null);
  // Where the focus goes when the correction closes: its button, or the row itself once it is
  // corrected and has none.
  const line = useRef<HTMLElement>(null);
  useLayoutEffect(() => {
    line.current = button.current ?? item.current;
  });

  const reversed = row.reversedBy !== null;
  const counts = countsText(row);

  return (
    <li ref={item} tabIndex={-1} className="flex flex-col gap-3 py-3 outline-none first:pt-0 last:pb-0">
      <div className="flex flex-wrap items-start justify-between gap-x-4 gap-y-1">
        <div className="flex min-w-0 flex-col gap-0.5">
          <p className="flex flex-wrap items-center gap-2">
            <span className={`font-medium ${reversed ? 'text-faint' : 'text-ink'}`}>{rowTitle(row)}</span>
            {reversed && <StatusBadge>{t('workOrder.reversed')}</StatusBadge>}
          </p>
          {counts && <p className={countsTone(row)}>{counts}</p>}
          {row.movedTo && (
            <p>
              <TextLink to={workOrderAddress(row.movedTo.id)}>
                {t('receive.workOrderOf', {
                  number: digits(row.movedTo.number),
                  name: row.movedTo.contractor.fullName,
                })}
              </TextLink>
            </p>
          )}
          {row.reason && <p className="text-sm text-body">{t('workOrder.reason', { reason: row.reason })}</p>}
          <p className="text-sm text-muted">
            {t('workOrder.at', { date: formatDate(row.recordedAt), time: formatTime(row.recordedAt) })}
          </p>
        </div>
        {canCorrect && !correcting && (
          <Button
            ref={button}
            variant="link"
            onClick={onCorrect}
            aria-label={t('workOrder.correctLabel', { number: digits(row.number) })}
          >
            {t('workOrder.correct')}
          </Button>
        )}
      </div>
      {correcting && (
        <CorrectionForm
          row={row}
          workOrder={workOrder}
          line={line}
          onClose={onClose}
          onSaved={onSaved}
          onStale={onStale}
        />
      )}
    </li>
  );
}

/**
 * A wrong check corrected (ADR 0035 points 7 to 9): filled in with the counts as typed, since
 * usually one of them is wrong, less the rework that has come back since (`correctionStart`), and
 * refused while nothing is changed, which would only write a reversal for nothing (decided on the
 * plan of 2.9b). What it adds to his account or takes from it
 * is said before the save, and the button says what it records; three zeros only take it back.
 */
function CorrectionForm({
  row,
  workOrder,
  line,
  onClose,
  onSaved,
  onStale,
}: {
  row: Row;
  workOrder: WorkOrderDetails;
  line: RefObject<HTMLElement | null>;
  onClose: () => void;
  onSaved: (revision: number) => void;
  onStale: () => Promise<void>;
}) {
  const queryClient = useQueryClient();
  const headingId = useId();
  const start = correctionStart(row, workOrder);
  const [typed, setTyped] = useState(() => typedOf(start));
  const [reason, setReason] = useState('');
  const [missing, setMissing] = useState<readonly CheckCount[]>([]);
  const [error, setError] = useState<{ counts?: string; reason?: string; form?: string }>({});
  const [busy, setBusy] = useState(false);

  const name = workOrder.contractor.fullName;
  const number = digits(row.number);
  // The pieces the wrong check counted as back are with him again until the right counts say.
  const out = workOrder.outstanding + row.accepted + row.rejected;
  const counts = countsOf(typed);
  const total = totalOf(counts);
  const over = total > out;
  const allTyped = missingCounts(typed).length === 0;
  const same = countNames.every((count) => counts[count] === start[count]);
  const change = payChange(workOrder.rate, row.accepted, counts.accepted);

  async function save(event: FormEvent) {
    event.preventDefault();
    const notTyped = missingCounts(typed);
    const why = reason.trim();
    const found = {
      counts: allTyped && same ? t('workOrder.same') : undefined,
      reason: why ? undefined : t('workOrder.reasonMissing'),
    };
    setMissing(notTyped);
    setError(found);
    if (!allTyped || over || found.counts || found.reason) {
      return;
    }

    setBusy(true);
    try {
      const next = await workOrdersApi.correct(workOrder.id, row.id, workOrder.revision, why, counts);
      onSaved(next.revision);
      onClose();
      keepWorkOrder(queryClient, next);
      toast(t('workOrder.corrected', { number }));
    } catch (refused) {
      setBusy(false);
      const { code } = toProblem(refused);
      if (code === workOrderChanged) {
        await onStale();
      } else if (code.startsWith('production.reason_')) {
        setError({ reason: refusalMessage(refused) });
      } else if (code.startsWith('production.delivery_')) {
        setError({ counts: refusalMessage(refused) });
      } else {
        setError({ form: refusalMessage(refused, 'reason') });
      }
    }
  }

  function onKeyDown(event: KeyboardEvent<HTMLFormElement>) {
    if (event.key === 'Escape' && !busy) {
      event.preventDefault();
      onClose();
    }
  }

  return (
    <InsetForm labelledBy={headingId} onSubmit={save} onKeyDown={onKeyDown} returnFocus={line}>
      <div>
        <h3 id={headingId} className="font-bold">
          {t('workOrder.correctTitle', { number })}
        </h3>
        <p className="mt-1 text-sm text-muted">{t('workOrder.correctHint')}</p>
      </div>
      {start.rework < row.rework && (
        <Notice tone="warning">
          {t('workOrder.reworkBack', { rework: digits(row.rework), back: digits(row.rework - start.rework) })}
        </Notice>
      )}
      <CheckCounts
        label={t('receive.step.count')}
        typed={typed}
        onChange={(next) => {
          setTyped(next);
          setMissing([]);
          setError((before) => ({ reason: before.reason }));
        }}
        missing={missing}
        error={error.counts ?? (over ? t('workOrder.over', { out: digits(out) }) : undefined)}
        disabled={busy}
      />
      <TextField
        label={t('workOrder.reasonField')}
        autoComplete="off"
        maxLength={reasonMaxLength}
        value={reason}
        onChange={(event) => {
          setReason(event.target.value);
          setError((before) => ({ counts: before.counts }));
        }}
        hint={t('workOrder.reasonHint')}
        error={error.reason}
        disabled={busy}
      />
      {/* Always present, so a screen reader hears what is said in it as the counts are typed. */}
      <div aria-live="polite" className="flex flex-col gap-3">
        {allTyped && !over && !same && (
          <>
            <p className="text-sm text-body">
              {staysText({ pieces: out - counts.accepted - counts.rejected, rework: 0 })}
            </p>
            {change ? (
              <div className="flex flex-col gap-1">
                <span className="text-xs text-muted">
                  {t(change.direction === 'add' ? 'workOrder.adds' : 'workOrder.takes', { name })}
                </span>
                <Money amount={change.amount} large />
              </div>
            ) : (
              <p className="text-sm text-body">{t('workOrder.noChange', { name })}</p>
            )}
          </>
        )}
      </div>
      {error.form && <Notice tone="danger">{error.form}</Notice>}
      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={busy}>
          {allTyped && total === 0
            ? t('workOrder.takeBack', { number })
            : allTyped && !over && !same
              ? t('workOrder.saveCorrect', { counts: countsText(counts) })
              : t('workOrder.saveCorrection')}
        </Button>
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('rates.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
