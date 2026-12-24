// What a production order's progress card works out (ADR 0042), kept apart from the components so
// it is tested without a browser: the cut and ready counts typed, and the revision every save of
// the order's page is sent from.
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { typedDigits } from './orderForm';
import type { OrderCounts, OrderDetails } from './ordersApi';

/** One outside part's numbers on the order. */
export type PartRow = OrderDetails['progress']['parts'][number];

/**
 * Why work cannot be given out of an order's part now, or null when it can: what the API would refuse
 * (ADR 0003 point 8), so the order's page offers nothing it then refuses, and the steps opened from it
 * say which it is when that has changed since.
 */
export type GiveProblem = 'closed' | 'missing' | 'inactive' | 'allGiven';

export function giveProblem(order: Pick<OrderDetails, 'status'>, row: PartRow | undefined): GiveProblem | null {
  if (order.status !== 'open') {
    return 'closed';
  }

  if (!row?.part.stage) {
    return 'missing';
  }

  if (!row.part.isActive) {
    return 'inactive';
  }

  return row.left > 0 ? null : 'allGiven';
}

/**
 * One save of the order's page, sent once the saves before it have answered, from the revision its
 * change was made from moved on by the page's own saves (`revisionToSend`). `send` gets that
 * revision, and the order as the last answer left it, to build what it sends.
 */
export type OrderWrite = (
  from: number,
  send: (revision: number, current: OrderDetails) => Promise<OrderDetails>,
) => Promise<OrderDetails>;

/** The largest count the API takes (`ProductionOrder.MaxCount`): more is a runaway number, not a count. */
export const maxCount = 50_000_000;

/** What a count's box keeps while it is typed: its digits only, Persian or Latin typed, as Latin digits. */
export const typedCount = (text: string) => typedDigits(text, String(maxCount).length);

/** A count as typed: none when the box is emptied (not typed yet, which is not 0), the number, or too large. */
export type ReadCount = { kind: 'none' } | { kind: 'count'; value: number } | { kind: 'tooLarge' };

export function readCount(typed: string): ReadCount {
  const digits = typedCount(typed);
  if (digits === '') {
    return { kind: 'none' };
  }

  const value = Number(digits);
  return value > maxCount ? { kind: 'tooLarge' } : { kind: 'count', value };
}

/** One of the two counts typed on the order. */
export type CountName = keyof OrderCounts;

/**
 * What is sent when one count is typed: the other one as the order has it, because the two go
 * together and a count left out is cleared (ADR 0042 point 8).
 */
export function countsWith(saved: OrderCounts, name: CountName, value: number | null): OrderCounts {
  return { cut: saved.cut, ready: saved.ready, [name]: value };
}

/** A count as the card shows it: Persian digits, or a dash while it is not typed or does not exist. */
export const countText = (count: number | null) =>
  count === null ? t('progress.none') : toPersianDigits(String(count));

/**
 * The revisions the page's own counts raised, each with the revision the pieces' form was drawn at
 * before it. Why: the form is drawn anew whenever the order comes with another revision (its own
 * save, or a stale page loaded again), so what is typed starts from the order as saved; but a
 * count saved on the page changes nothing of the pieces, and drawing the form anew then would drop
 * the numbers typed and not saved (ADR 0042, "The screen"). Read from the order itself, not set
 * after a save: the query tells the page of a new answer a moment later, and a form drawn anew
 * before then would be drawn from the order as it was.
 */
export type FormRevisions = ReadonlyMap<number, number>;

/** The revision the pieces' form is drawn at while the order is at `revision`. */
export function formRevision(kept: FormRevisions, revision: number): number {
  return kept.get(revision) ?? revision;
}

/** The page's own counts took the order from `from` to `to`: the pieces' form drawn before `from` stays. */
export function keepForm(kept: FormRevisions, from: number, to: number): FormRevisions {
  return to > from ? new Map(kept).set(to, formRevision(kept, from)) : kept;
}

/**
 * The revisions the order's page raised by its own saves: each revision a save was sent from, and
 * the one it answered.
 */
export type RaisedRevisions = Map<number, number>;

/** A save sent from `from` answered `to`; one that changed nothing kept the revision, and is not kept here. */
export function recordRaised(raised: RaisedRevisions, from: number, to: number) {
  if (to > from) {
    raised.set(from, to);
  }
}

/**
 * The revision to send a change made on the page from `from`: moved on by every save the page
 * made itself since, and by nothing else. Why: the counts, the pieces and the switch are saved by
 * three routes, and each raises the order's revision (ADR 0034 point 10, ADR 0042 point 6).
 * Pieces typed from revision 2 are still typed from what the page shows once its own count took it
 * to 3, so they are sent from 3 and kept; a revision raised by anyone else is not followed, so that
 * save is refused as from a stale page (Q.13) and nobody's change is written over.
 */
export function revisionToSend(raised: ReadonlyMap<number, number>, from: number): number {
  let revision = from;
  for (let next = raised.get(revision); next !== undefined && next > revision; next = raised.get(revision)) {
    revision = next;
  }

  return revision;
}
