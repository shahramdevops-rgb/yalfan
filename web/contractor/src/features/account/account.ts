// What his account's screens say (10.4e, ADR 0051), kept apart from the components so it is tested
// without a browser: his entries as his statement says them, each settlement at its place among them,
// and a settlement as its receipt does. The figures are web/shared's, the panel's own (the balance after
// each entry, the statement since his last settlement), so he and the office never read two; the words
// are said to him. Whole numbers of Rial throughout (ADR 0002).
import { sideOf } from '@yalfan/shared/format/balance';
import { formatDate } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { instantKey, ledgerRows, type LedgerRow } from '@yalfan/shared/format/ledger';
import type { RialAmount } from '@yalfan/shared/format/money';
import type { OwnAccount, OwnLedgerEntry, OwnSettlement } from '../../shared/api/own';
import { t } from '../../shared/i18n/fa';

const digits = (value: number) => toPersianDigits(String(value));

/** His account, and one settlement's receipt. No page of the app is under /app/, the API's (ADR 0049 point 2). */
export const accountAddress = '/account';
export const settlementAddress = (number: number) => `/settlements/${String(number)}`;

const numberPattern = /^[1-9][0-9]{0,8}$/;

/** A settlement's number as an address writes it; anything else is a settlement that does not exist. */
export const settlementNumberOf = (value: string | undefined): number | null =>
  value !== undefined && numberPattern.test(value) ? Number(value) : null;

/**
 * One of his settlements by its number, from his own account: another contractor's number is not in it,
 * so it reads as one that does not exist, and nothing more is asked of the API (ADR 0047 point 3).
 */
export const settlementOf = (settlements: readonly OwnSettlement[], number: number): OwnSettlement | null =>
  settlements.find((settlement) => settlement.number === number) ?? null;

/** A line of his account: an entry with the balance after it, or a settlement at its moment. */
export type AccountLine =
  { kind: 'entry'; row: LedgerRow<OwnLedgerEntry> } | { kind: 'settlement'; settlement: OwnSettlement };

const compare = (a: bigint, b: bigint) => (a < b ? -1 : a > b ? 1 : 0);

/**
 * His account as one list, the newest first, as every phone and the panel's own ledger show it: each
 * entry with the balance after it, and each settlement where the notebook closed its page, after every
 * entry recorded at or before its moment. That is the rule the API adds up a settlement's balance by
 * (ADR 0040 point 4), compared to the tenth of a microsecond, so the balance a settlement shows is the
 * balance of the entry under it. Two settlements of one moment go in the order of their numbers. The
 * entries come as the API reads them, in the order they were saved (`recorded_at`, then the id; ADR 0037
 * point 10), which the balance after each entry needs too; they are not sorted here.
 */
export function accountLines(account: Pick<OwnAccount, 'entries' | 'settlements'>): AccountLine[] {
  const oldestFirst = ledgerRows(account.entries).reverse();
  const settlements = [...account.settlements].sort(
    (a, b) => compare(instantKey(a.recordedAt), instantKey(b.recordedAt)) || a.number - b.number,
  );

  const lines: AccountLine[] = [];
  let next = 0;
  for (const row of oldestFirst) {
    const at = instantKey(row.entry.recordedAt);
    while (next < settlements.length && instantKey(settlements[next]!.recordedAt) < at) {
      lines.push({ kind: 'settlement', settlement: settlements[next++]! });
    }

    lines.push({ kind: 'entry', row });
  }

  for (; next < settlements.length; next++) {
    lines.push({ kind: 'settlement', settlement: settlements[next]! });
  }

  return lines.reverse();
}

/** What an entry is, in one line: «کارکرد برگهٔ کار ۳۱», «کم‌پرداخت برگهٔ کار ۳۱», «پرداخت», «کسر», as his statement names it. */
export function entryTitle(entry: Pick<OwnLedgerEntry, 'kind' | 'payLine' | 'workOrder'>): string {
  if (entry.payLine) {
    return t('account.workOf', { number: digits(entry.payLine.workOrderNumber) });
  }

  if (entry.workOrder) {
    return t('account.creditOf', { number: digits(entry.workOrder.number) });
  }

  return t(`account.kind.${entry.kind}`);
}

/** A line's name: the entry's, or for a reversal what it takes back and of when: «برگشت کم‌پرداخت برگهٔ کار ۳۱، ۳۰ آبان ۱۴۰۵». */
export function lineTitle({ entry, takesBack }: Pick<LedgerRow<OwnLedgerEntry>, 'entry' | 'takesBack'>): string {
  return takesBack
    ? t('account.reversalOf', { title: entryTitle(takesBack), date: formatDate(takesBack.recordedAt) })
    : entryTitle(entry);
}

/**
 * The quieter lines under an entry's name that need no amount or IBAN of their own: the delivery and the
 * good pieces a work entry pays, the bank's number of a transfer, and why it was given or taken back. A
 * reversal of work has no pieces line: its name says what it takes back, and the entry it takes back,
 * struck out, still says its pieces; the reversal's own row on the work order reads «برگشت تحویل ۱».
 */
export function entryLines(entry: OwnLedgerEntry): string[] {
  const lines: string[] = [];
  if (entry.payLine && entry.reverses === null) {
    lines.push(
      t('account.pieces', { delivery: digits(entry.payLine.deliveryNumber), count: digits(entry.payLine.pieces) }),
    );
  }

  if (entry.transfer?.bankReference) {
    lines.push(t('account.reference', { reference: toPersianDigits(entry.transfer.bankReference) }));
  }

  if (entry.reason) {
    lines.push(t(entry.reverses === null ? 'workOrder.creditFor' : 'workOrder.reason', { reason: entry.reason }));
  }

  return lines;
}

/** The work order an entry names, whose page its row opens; none for a transfer, a deduction or a credit's reversal. */
export const workOrderOfEntry = (entry: Pick<OwnLedgerEntry, 'payLine' | 'workOrder'>): string | null =>
  entry.payLine?.workOrderId ?? entry.workOrder?.id ?? null;

/** Whose the balance was at a settlement's moment, said to him, as the receipt says it. */
export function balanceThen(balance: RialAmount): string {
  switch (sideOf(balance)) {
    case 'owed':
      return t('settlement.owed');
    case 'owes':
      return t('settlement.owes');
    case 'even':
      return t('settlement.even');
  }
}
