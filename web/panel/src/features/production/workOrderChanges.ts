// What the changes made on a work order's page work out (task 2.9c): moving pieces to someone else and
// cancelling (ADR 0036), and a credit (ADR 0041), and when its slip is printed (2.9d), kept apart from
// the components so it is tested without a browser. The API decides each change; the page only says
// it before it is sent.
import type { LedgerEntry } from '../ledger/accountApi';
import { payOf } from './issueSteps';
import type { WorkOrderDetails } from './workOrdersApi';

const isClosed = (workOrder: Pick<WorkOrderDetails, 'isCancelled' | 'settlement'>) =>
  workOrder.isCancelled || workOrder.settlement !== null;

/** Pieces still with its contractor may be moved, rework included, while it is neither cancelled nor settled. */
export const mayMove = (workOrder: Pick<WorkOrderDetails, 'isCancelled' | 'settlement' | 'outstanding'>) =>
  !isClosed(workOrder) && workOrder.outstanding > 0;

/**
 * Its slip is printed while pieces of it are still out, exactly when they may be moved: a paper for one
 * cancelled, settled, all back or all moved would say what no longer holds (ADR 0003 point 25).
 */
export const mayPrint = mayMove;

/**
 * A mistaken work order is cancelled while no check of it stands, even one that only sent pieces
 * back for rework, and some of its pieces are still out (ADR 0036 point 14).
 */
export const mayCancel = (
  workOrder: Pick<WorkOrderDetails, 'isCancelled' | 'settlement' | 'outstanding' | 'deliveries'>,
) => mayMove(workOrder) && !workOrder.deliveries.some((row) => row.kind === 'check' && row.reversedBy === null);

/** Every piece of it was moved before any came back: it holds nothing, though it is not cancelled. */
export const allMoved = (workOrder: Pick<WorkOrderDetails, 'isCancelled' | 'quantity' | 'takenBack'>) =>
  !workOrder.isCancelled && workOrder.takenBack === workOrder.quantity;

/**
 * What a move leaves with the first contractor and takes from him, as the Domain will count it (ADR
 * 0036 point 6): the untouched pieces go first, so the rework stays with him as long as any piece
 * does, and what goes of it loses its mark.
 */
export function afterMove(
  now: Pick<WorkOrderDetails, 'outstanding' | 'reworkOutstanding'>,
  count: number,
): { pieces: number; rework: number; reworkMoved: number } {
  const pieces = now.outstanding - count;
  const rework = Math.min(now.reworkOutstanding, pieces);
  return { pieces, rework, reworkMoved: now.reworkOutstanding - rework };
}

/** The part of the move's form a refusal belongs to, said beside it; `form` is the whole of it. */
export type MovePart = 'count' | 'contractor' | 'rate' | 'days' | 'form';

const refusedPart: Readonly<Record<string, MovePart>> = {
  'production.take_back_over_outstanding': 'count',
  'production.work_quantity_invalid': 'count',
  'production.quantity_over_remaining': 'count',
  'production.move_same_contractor': 'contractor',
  'production.contractor_not_found': 'contractor',
  'production.contractor_inactive': 'contractor',
  'production.contractor_stage_missing': 'contractor',
  'production.rate_changed': 'rate',
  'production.due_date_past': 'days',
};

export const movePart = (code: string): MovePart => refusedPart[code] ?? 'form';

/** One credit for a work order, in the order they were recorded: struck out once taken back. */
export interface Credit {
  id: string;
  amount: number;
  reason: string;
  recordedAt: string;
  takenBack: boolean;
}

/** The credits that name a work order, read from its contractor's account (ADR 0041). */
export const creditsOf = (entries: readonly LedgerEntry[], workOrderId: string): Credit[] =>
  entries
    .filter((entry) => entry.kind === 'credit' && entry.workOrder?.id === workOrderId)
    .map((entry) => ({
      id: entry.id,
      amount: entry.amount,
      reason: entry.reason ?? '',
      recordedAt: entry.recordedAt,
      takenBack: entry.reversedBy !== null,
    }));

/** A work order's pay with its credits that stand, as a whole amount of Rial; null with none of them. */
export function payWithCredits(
  workOrder: Pick<WorkOrderDetails, 'accepted' | 'rate'>,
  credits: readonly Credit[],
): `${number}` | null {
  const standing = credits.filter((credit) => !credit.takenBack);
  if (standing.length === 0) {
    return null;
  }

  const work = BigInt(payOf(workOrder.accepted, workOrder.rate));
  return standing.reduce((sum, credit) => sum + BigInt(credit.amount), work).toString() as `${number}`;
}

/**
 * A credit may name it: a piece came back, good or rejected, and it is not cancelled (ADR 0041 point
 * 4). Settled or not: an open one's wrong rate has no other fix.
 */
export const mayBeCredited = (workOrder: Pick<WorkOrderDetails, 'isCancelled' | 'accepted' | 'rejected'>) =>
  !workOrder.isCancelled && workOrder.accepted + workOrder.rejected > 0;

/** A credit may have named it once: a check was written on it, even one taken back since. */
export const mayHoldCredits = (workOrder: Pick<WorkOrderDetails, 'deliveries'>) =>
  workOrder.deliveries.some((row) => row.kind === 'check');

/**
 * Whether a credit looks mistyped: more than all the pieces that came back would pay at the work
 * order's own rate, which is most often a zero too many. Only a warning: a rate copied a tenth of
 * the right one takes such a credit (ADR 0041 point 5).
 */
export const overWholePay = (
  amount: string,
  workOrder: Pick<WorkOrderDetails, 'accepted' | 'rejected' | 'rate'>,
): boolean => amount !== '' && BigInt(amount) > BigInt(payOf(workOrder.accepted + workOrder.rejected, workOrder.rate));

/** Only the owner and the manager record a credit (ADR 0041 point 6); the API decides, this only shows it. */
export const mayCredit = (role: string | undefined) => role === 'owner' || role === 'manager';
