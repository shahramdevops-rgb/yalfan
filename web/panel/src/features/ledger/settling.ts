// What settling a contractor's work orders works out on his account's page (task 2.10b, ADR 0040): which
// are ticked, what they earned together, why one cannot be settled yet, and where a refusal sends the
// page. Kept apart from the components so it is tested without a browser. The API decides; the page
// only says it first.
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import type { ContractorAccount } from './accountApi';

export type UnsettledWorkOrder = ContractorAccount['unsettledWorkOrders'][number];
export type Settlement = ContractorAccount['settlements'][number];

const digits = (value: number) => toPersianDigits(String(value));

/**
 * The work orders ticked: every settleable one, as the owner chose in 2.0 («برگهٔ کاری که تمام شده و بررسی
 * شده تیک خورده است»), but those the person unticked. The page keeps what was unticked, not what was
 * ticked, so a work order finished while the page was open comes ticked, as on a page opened afresh.
 */
export const ticked = (workOrders: readonly UnsettledWorkOrder[], unticked: ReadonlySet<string>) =>
  workOrders.filter((workOrder) => workOrder.isSettleable && !unticked.has(workOrder.id));

/** What the ticked work orders earned together, in whole Rial: a sum may be larger than a number holds exactly. */
export const tickedWork = (workOrders: readonly UnsettledWorkOrder[]) =>
  workOrders.reduce((sum, workOrder) => sum + BigInt(workOrder.work), 0n).toString() as `${number}`;

/** Why a work order cannot be settled yet: the pieces still with him, and how many of them are out to be fixed. */
export function whyNotYet(workOrder: UnsettledWorkOrder): string | null {
  if (workOrder.isSettleable) {
    return null;
  }

  return workOrder.reworkOutstanding > 0
    ? t('settle.outWithRework', {
        count: digits(workOrder.outstanding),
        rework: digits(workOrder.reworkOutstanding),
      })
    : t('settle.out', { count: digits(workOrder.outstanding) });
}

/**
 * What the settlement sends: each ticked work order with the revision the page showed, so one changed
 * since refuses the whole settlement instead of being settled unseen (ADR 0040 point 11).
 */
export const settlementRequest = (workOrders: readonly UnsettledWorkOrder[]) =>
  workOrders.map(({ id, revision }) => ({ id, revision }));

/**
 * The refusals that mean the page no longer shows the work orders as they are: one changed or settled
 * meanwhile (409, possibly by this very settlement, its answer lost on the line), or one that has pieces
 * out again, was cancelled, holds nothing or is not his. The page reads the account again for each.
 */
const staleCodes: ReadonlySet<string> = new Set([
  'ledger.account_changed',
  'production.work_order_settled',
  'production.work_order_outstanding',
  'production.work_order_cancelled',
  'production.nothing_came_back',
  'production.work_order_not_found',
]);

export const meansStale = (code: string) => staleCodes.has(code);

/** The settlements as the card shows them: the last one first, as the ledger shows its entries. */
export const newestFirst = (settlements: readonly Settlement[]) => [...settlements].reverse();
