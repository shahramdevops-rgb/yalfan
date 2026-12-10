// What his work orders' screens say (10.4b, 10.4c; ADR 0049, ADR 0050), kept apart from the
// components so it is tested without a browser. It says what his slip says, to him, and never names
// another contractor: a move says how many pieces were taken back, not to whom (ADR 0047 point 7).
import { formatDate, formatDay, formatTime } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import type { RialAmount } from '@yalfan/shared/format/money';
import type { OwnLedgerEntry, OwnWorkOrder, OwnWorkOrderRow } from '../../shared/api/own';
import { t, type MessageKey } from '../../shared/i18n/fa';

const digits = (value: number) => toPersianDigits(String(value));

/** His work orders, and one of them. No page of the app is under /app/, the API's (ADR 0049 point 2). */
export const workAddress = '/work';
export const workOrderAddress = (id: string) => `${workAddress}/${id}`;

const idPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** An id as the API writes one: anything else in the address is a work order that does not exist. */
export const isId = (value: string | undefined): value is string => value !== undefined && idPattern.test(value);

/**
 * The work still with him: every work order of which pieces are still out with him, the soonest
 * due first, so what he must bring back first is read first; a late one is then on top by itself.
 * Two due the same day go in the order they were given.
 */
export function workWithHim(workOrders: readonly OwnWorkOrder[]): OwnWorkOrder[] {
  return workOrders
    .filter((workOrder) => workOrder.outstanding > 0)
    .sort((a, b) => a.dueOn.localeCompare(b.dueOn) || a.number - b.number);
}

/** The work orders of which nothing is with him any more, the newest first, as the API sends them. */
export const workDone = (workOrders: readonly OwnWorkOrder[]): OwnWorkOrder[] =>
  workOrders.filter((workOrder) => workOrder.outstanding === 0);

/** What a work order sews: «دسته، ۱۴ · کولهٔ مدرسه», as the panel names a job. */
export function jobOf(workOrder: Pick<OwnWorkOrder, 'part' | 'modelNumber' | 'modelName'>): string {
  const model = t('work.model', { number: digits(workOrder.modelNumber), name: workOrder.modelName });
  return t('work.job', { part: workOrder.part, model });
}

/** How much of it is still with him, and of that how much is back with him for rework. */
export function outLine(workOrder: OwnWorkOrder): string {
  const counts = { out: digits(workOrder.outstanding), quantity: digits(workOrder.quantity) };
  return workOrder.reworkOutstanding > 0
    ? t('work.outRework', { ...counts, rework: digits(workOrder.reworkOutstanding) })
    : t('work.out', counts);
}

/** The day it is to come back: «برگشت تا ۲۵ آذر ۱۴۰۵». */
export const returnLine = (workOrder: OwnWorkOrder) => t('work.returnOn', { date: formatDay(workOrder.dueOn) });

/** «۵۵ سالم، ۳ برای تعمیر، ۲ خراب»: the counts that are not zero; nothing when all are. */
export function countsText(counts: {
  accepted: number;
  rework?: number;
  rejected: number;
  takenBack?: number;
}): string {
  const parts: [number | undefined, MessageKey][] = [
    [counts.accepted, 'work.nAccepted'],
    [counts.rework, 'work.nRework'],
    [counts.rejected, 'work.nRejected'],
    [counts.takenBack, 'work.nTakenBack'],
  ];

  return parts
    .filter(([count]) => count !== undefined && count > 0)
    .map(([count, key]) => t(key, { count: digits(count!) }))
    .join(t('work.comma'));
}

/** What became of a work order that is all back: its good, its beyond repair and what was taken back. */
export const doneLine = (workOrder: OwnWorkOrder) =>
  countsText({ accepted: workOrder.accepted, rejected: workOrder.rejected, takenBack: workOrder.takenBack });

export type StateTone = 'warning' | 'brand' | 'muted';

/**
 * A work order's state beside its number, in a word, as the panel's: cancelled, its settlement, all
 * taken back, all back, or late; nothing for work on time still with him.
 */
export function stateOf(workOrder: OwnWorkOrder): { word: string; tone: StateTone } | null {
  if (workOrder.isCancelled) {
    return { word: t('work.cancelled'), tone: 'muted' };
  }

  if (workOrder.settlementNumber !== null) {
    return { word: t('work.settled', { number: digits(workOrder.settlementNumber) }), tone: 'brand' };
  }

  if (workOrder.takenBack === workOrder.quantity) {
    return { word: t('work.allTakenBack'), tone: 'muted' };
  }

  if (workOrder.outstanding === 0) {
    return { word: t('work.finished'), tone: 'muted' };
  }

  return workOrder.isLate ? { word: t('work.late'), tone: 'warning' } : null;
}

/**
 * The line under the count, as his slip has it, while pieces are out with him: what must come back,
 * and what was taken back of it. Nothing once all is back, when «آنچه برگشته» says it all.
 */
export function countNote(workOrder: OwnWorkOrder): string | null {
  if (workOrder.isCancelled || workOrder.outstanding === 0) {
    return null;
  }

  return workOrder.takenBack > 0
    ? t('workOrder.takenBackNote', {
        taken: digits(workOrder.takenBack),
        given: digits(workOrder.quantity - workOrder.takenBack),
      })
    : t('workOrder.countNote');
}

/** «تحویل ۲», «برگشت تحویل ۱», or the pieces taken back from him, never saying to whom. */
export function rowTitle(row: OwnWorkOrderRow): string {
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

/** When a row was written: «۲۸ آبان ۱۴۰۵، ساعت ۱۱:۳۰». */
export const rowMoment = (row: Pick<OwnWorkOrderRow, 'recordedAt'>) =>
  t('workOrder.at', { date: formatDate(row.recordedAt), time: formatTime(row.recordedAt) });

/** A credit the office gave on a work order (ADR 0041), with why, and why it was taken back if it was. */
export interface OwnCredit {
  id: string;
  amount: RialAmount;
  reason: string | null;
  recordedAt: string;
  takenBack: boolean;
  takenBackFor: string | null;
}

/**
 * The credits that name a work order, read from his account, in the order they were given. A
 * reversal names no work order; the credit it takes back says that it was, and the reversal why.
 */
export function creditsOf(entries: readonly OwnLedgerEntry[], workOrderId: string): OwnCredit[] {
  const byId = new Map(entries.map((entry) => [entry.id, entry]));
  return entries
    .filter((entry) => entry.kind === 'credit' && entry.reverses === null && entry.workOrder?.id === workOrderId)
    .map((entry) => ({
      id: entry.id,
      amount: entry.amount,
      reason: entry.reason,
      recordedAt: entry.recordedAt,
      takenBack: entry.reversedBy !== null,
      takenBackFor: (entry.reversedBy !== null && byId.get(entry.reversedBy)?.reason) || null,
    }));
}
