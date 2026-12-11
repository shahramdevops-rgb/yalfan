// What receiving work works out (task 2.9b, ADR 0035), kept apart from the components so it is
// tested without a browser: the address of each step, who or which work order a typed name or
// number finds, and what the three counts typed say.
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { payOf } from '@yalfan/shared/format/money';
import { normalizePersianName } from '../../shared/format/persianName';
import { t } from '../../shared/i18n/fa';
import { typedDigits } from './orderForm';
import type { ContractorOpenWork } from './workOrdersApi';

const digits = (value: number) => toPersianDigits(String(value));

/** The three steps the owner chose in 2.0 (docs/design/flows.md): who, which work order, how many. */
export const receiveSteps = ['who', 'which', 'count'] as const;
export type ReceiveStep = (typeof receiveSteps)[number];

/**
 * The choices so far, in the address, as issuing keeps them (ADR 0003 point 14): his work orders,
 * or one work order, or the delivery just recorded on it (its number), shown on the page that says
 * so. The counts typed are never in it, so nothing is recorded from an address alone.
 */
export interface ReceiveAddress {
  contractor: string | null;
  workOrder: string | null;
  recorded: number | null;
}

export function readReceive(params: URLSearchParams): ReceiveAddress {
  const recorded = Number(params.get('recorded'));
  return {
    contractor: params.get('contractor') || null,
    workOrder: params.get('workOrder') || null,
    recorded: Number.isSafeInteger(recorded) && recorded > 0 ? recorded : null,
  };
}

export const receiveStep = (address: ReceiveAddress): ReceiveStep =>
  address.workOrder ? 'count' : address.contractor ? 'which' : 'who';

const receiving = (params: Record<string, string>) => `/work-orders/receive?${new URLSearchParams(params).toString()}`;

/** The address of each step, and of the page that says what was recorded. */
export const receiveAddress = {
  who: '/work-orders/receive',
  which: (contractor: string) => receiving({ contractor }),
  count: (workOrder: string) => receiving({ workOrder }),
  recorded: (workOrder: string, delivery: number) => receiving({ workOrder, recorded: String(delivery) }),
};

/** A work order's own page (2.9b): what it was issued with, what came back, and its rows. */
export const workOrderAddress = (id: string) => `/work-orders/${id}`;

/** What step 1's `SearchPicker` offers, with the address each opens. */
export interface WorkItem {
  id: string;
  title: string;
  detail: string;
  to: string;
}

/** «۲ برگهٔ کار باز · ۶۵ تکه پیشش · ۱۰ تعمیری · دیرکرد»: what a contractor has, as step 1 says it. */
function workOf(row: ContractorOpenWork): string {
  const open = row.workOrders.filter((workOrder) => workOrder.outstanding > 0);
  const finished = row.workOrders.length - open.length;
  return [
    open.length > 0 && t('receive.openCount', { count: digits(open.length) }),
    open.length > 0 && t('receive.withHim', { count: digits(row.outstanding) }),
    row.reworkOutstanding > 0 && t('issue.reworkBadge', { count: digits(row.reworkOutstanding) }),
    open.some((workOrder) => workOrder.isLate) && t('orders.late'),
    finished > 0 && t('receive.finishedCount', { count: digits(finished) }),
    !row.contractor.isActive && t('list.inactive'),
  ]
    .filter((part): part is string => typeof part === 'string')
    .join(t('list.separator'));
}

/** The work orders whose number starts with the digits typed: the exact one first, then the rest by number. */
function byNumber(rows: readonly ContractorOpenWork[], typed: string): WorkItem[] {
  return rows
    .flatMap((row) => row.workOrders.map((workOrder) => ({ ...workOrder, name: row.contractor.fullName })))
    .filter((workOrder) => String(workOrder.number).startsWith(typed))
    .sort((a, b) => a.number - b.number)
    .map((workOrder) => ({
      id: workOrder.id,
      title: t('receive.workOrderOf', { number: digits(workOrder.number), name: workOrder.name }),
      detail:
        workOrder.outstanding > 0
          ? [t('receive.withHim', { count: digits(workOrder.outstanding) }), workOrder.isLate && t('orders.late')]
              .filter(Boolean)
              .join(t('list.separator'))
          : t('receive.finishedWorkOrder'),
      // A finished one takes nothing more: its page is where its checks are read and corrected.
      to: workOrder.outstanding > 0 ? receiveAddress.count(workOrder.id) : workOrderAddress(workOrder.id),
    }));
}

/**
 * What step 1's box finds: the contractors whose name holds what is typed, those with pieces still
 * with them first; or, typed as a number, the work orders whose number starts with it, because the
 * number on his slip is the quickest way to it (decided on the plan of 2.9b).
 */
export function workItems(rows: readonly ContractorOpenWork[], query: string): WorkItem[] {
  const name = normalizePersianName(query);
  const typed = typedDigits(query);
  if (typed !== '' && /^[0-9۰-۹٠-٩\s]+$/.test(query)) {
    return byNumber(rows, typed);
  }

  const found = rows.filter((row) => normalizePersianName(row.contractor.fullName).includes(name));
  return [...found.filter((row) => row.outstanding > 0), ...found.filter((row) => row.outstanding === 0)].map(
    (row) => ({
      id: row.contractor.id,
      title: row.contractor.fullName,
      detail: workOf(row),
      to: receiveAddress.which(row.contractor.id),
    }),
  );
}

/** The three counts of one check, for the whole work order and not per colour (ADR 0035). */
export const countNames = ['accepted', 'rework', 'rejected'] as const;
export type CheckCount = (typeof countNames)[number];
export type Counts = Record<CheckCount, number>;

/** The counts as typed: Latin digits, '' while not typed, which is not 0. */
export type TypedCounts = Record<CheckCount, string>;

export const noCounts: TypedCounts = { accepted: '', rework: '', rejected: '' };

export const typedOf = (counts: Counts): TypedCounts => ({
  accepted: String(counts.accepted),
  rework: String(counts.rework),
  rejected: String(counts.rejected),
});

/** The counts not typed yet: each is said, zero included, and nothing is assumed good (2.0, ADR 0035 point 3). */
export const missingCounts = (typed: TypedCounts): CheckCount[] => countNames.filter((name) => typed[name] === '');

/** The counts as numbers; one not typed yet counts nothing while the others are being typed. */
export const countsOf = (typed: TypedCounts): Counts => ({
  accepted: Number(typed.accepted),
  rework: Number(typed.rework),
  rejected: Number(typed.rejected),
});

export const totalOf = (counts: Counts) => counts.accepted + counts.rework + counts.rejected;

/** «۵۵ سالم، ۳ برای تعمیر، ۲ خراب»: the counts that are not zero; nothing when all are. */
export function countsText(counts: Counts): string {
  return [
    counts.accepted > 0 && t('receive.nAccepted', { count: digits(counts.accepted) }),
    counts.rework > 0 && t('receive.nRework', { count: digits(counts.rework) }),
    counts.rejected > 0 && t('receive.nRejected', { count: digits(counts.rejected) }),
  ]
    .filter((part): part is string => typeof part === 'string')
    .join(t('receive.comma'));
}

/**
 * What stays with him once the counts are recorded, as the Domain will count it (ADR 0035 point
 * 5): the pieces brought back are counted against the rework first, and those sent back again stay.
 */
export function staysWith(
  now: { outstanding: number; reworkOutstanding: number },
  counts: Counts,
): { pieces: number; rework: number } {
  return {
    pieces: now.outstanding - counts.accepted - counts.rejected,
    rework: now.reworkOutstanding - Math.min(now.reworkOutstanding, totalOf(counts)) + counts.rework,
  };
}

/** «۸ تکه پیشش می‌ماند، ۳ تای آن برای تعمیر», or that nothing does. */
export function staysText({ pieces, rework }: { pieces: number; rework: number }): string {
  if (pieces === 0) {
    return t('receive.nothingStays');
  }

  return rework > 0
    ? t('receive.staysRework', { count: digits(pieces), rework: digits(rework) })
    : t('receive.stays', { count: digits(pieces) });
}

/**
 * What a correction starts from: the wrong check's counts as typed, but of its rework only the
 * pieces still out for it. The right counts are entered now, after every later check (ADR 0035
 * point 7), so rework that has come back since is already counted in those: written again it would
 * ask for more pieces than are with him, or mark as faulty what he has already fixed.
 */
export function correctionStart(wrong: Counts, now: { reworkOutstanding: number }): Counts {
  return {
    accepted: wrong.accepted,
    rework: Math.min(wrong.rework, now.reworkOutstanding),
    rejected: wrong.rejected,
  };
}

/** What a correction changes in his account, as a whole amount of Rial and its direction; null when nothing. */
export function payChange(
  rate: number,
  was: number,
  becomes: number,
): { direction: 'add' | 'take'; amount: `${number}` } | null {
  if (was === becomes) {
    return null;
  }

  return { direction: becomes > was ? 'add' : 'take', amount: payOf(Math.abs(becomes - was), rate) };
}

/** The longest reason, as the API takes it (`WorkOrderDelivery.ReasonMaxLength`, `LedgerEntry.ReasonMaxLength`). */
export const reasonMaxLength = 200;

/** Only the owner and the manager correct a check (decided on the plan of 2.3); the API decides, this only shows it. */
export const mayCorrect = (role: string | undefined) => role === 'owner' || role === 'manager';
