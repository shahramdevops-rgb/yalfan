import { instantKey, statementOf } from '@yalfan/shared/format/ledger';
import { describe, expect, it } from 'vitest';
import type { OwnLedgerEntry, OwnSettlement } from '../../shared/api/own';
import {
  accountLines,
  balanceThen,
  entryLines,
  entryTitle,
  lineTitle,
  settlementNumberOf,
  settlementOf,
  workOrderOfEntry,
  type AccountLine,
} from './account';

const entry = (
  id: string,
  kind: OwnLedgerEntry['kind'],
  amount: number,
  recordedAt: string,
  more: Partial<OwnLedgerEntry> = {},
): OwnLedgerEntry => ({
  id,
  kind,
  amount,
  recordedAt,
  reverses: null,
  reversedBy: null,
  reason: null,
  payLine: null,
  transfer: null,
  workOrder: null,
  ...more,
});

/** A settlement whose balance is added up as the API adds it: every entry recorded at or before its moment. */
const settlement = (number: number, recordedAt: string, entries: readonly OwnLedgerEntry[]): OwnSettlement => ({
  id: `s${String(number)}`,
  number,
  recordedAt,
  work: 0,
  balance: entries
    .filter((each) => instantKey(each.recordedAt) <= instantKey(recordedAt))
    .reduce((sum, each) => sum + each.amount, 0),
  workOrders: [],
});

const payLine = (workOrderNumber: number, deliveryNumber: number, pieces: number) => ({
  workOrderId: `w${String(workOrderNumber)}`,
  workOrderNumber,
  deliveryNumber,
  pieces,
  rate: 120_000,
});

const transfer = (paidOn: string, bankReference: string | null = null) => ({
  paidOn,
  maskedIban: 'IR** **** **** **** **** **10 01',
  bankReference,
});

/** Work, an advance, settlement 2, a payment, work, settlement 3, a credit taken back and a deduction. */
const entries = [
  entry('work22', 'work', 6_960_000, '2026-11-17T08:00:00Z', { payLine: payLine(22, 1, 58) }),
  entry('advance', 'advance', -3_000_000, '2026-11-17T12:00:00Z', { transfer: transfer('2026-11-17', '884120') }),
  entry('payment', 'payment', -3_960_000, '2026-11-18T11:00:00Z', { transfer: transfer('2026-11-18') }),
  entry('work31', 'work', 7_200_000, '2026-11-20T08:00:00Z', { payLine: payLine(31, 1, 60) }),
  entry('credit', 'credit', 240_000, '2026-11-21T09:00:00Z', {
    workOrder: { id: 'w31', number: 31 },
    reason: '۲ تکهٔ سالم را خراب زده بودیم',
    reversedBy: 'back',
  }),
  entry('back', 'credit', -240_000, '2026-11-22T07:00:00Z', { reverses: 'credit', reason: 'دو بار ثبت شده بود' }),
  entry('deduction', 'deduction', -320_000, '2026-11-23T09:00:00Z', { reason: 'دو قرقره نخ اضافه از انبار' }),
];
const settlements = [settlement(2, '2026-11-18T10:00:00Z', entries), settlement(3, '2026-11-20T12:00:00Z', entries)];

const names = (lines: AccountLine[]) =>
  lines.map((line) => (line.kind === 'entry' ? line.row.entry.id : `settlement ${String(line.settlement.number)}`));

describe('his account as one list', () => {
  it('shows the newest first, each settlement after the entries recorded before it', () => {
    expect(names(accountLines({ entries, settlements }))).toEqual([
      'deduction',
      'back',
      'credit',
      'settlement 3',
      'work31',
      'payment',
      'settlement 2',
      'advance',
      'work22',
    ]);
  });

  it('gives each entry the balance after it, the last one the account’s', () => {
    const lines = accountLines({ entries, settlements });
    const balances = lines.flatMap((line) => (line.kind === 'entry' ? [line.row.balance] : []));
    expect(balances).toEqual(['6880000', '7200000', '7440000', '7200000', '0', '3960000', '6960000']);
  });

  it('shows on each settlement the balance of the entry under it', () => {
    const lines = accountLines({ entries, settlements });
    lines.forEach((line, index) => {
      if (line.kind === 'settlement') {
        const under = lines.slice(index + 1).find((each) => each.kind === 'entry');
        expect(under?.kind === 'entry' && under.row.balance).toBe(String(line.settlement.balance));
      }
    });
  });

  it('places a settlement as the API cuts its balance, to the tenth of a microsecond', () => {
    // Two saves in the same millisecond, one either side of the settlement, and one at its very moment.
    const close = [
      entry('before', 'work', 1_000, '2026-11-19T12:00:00.1234550Z'),
      entry('at', 'work', 2_000, '2026-11-19T12:00:00.123456Z'),
      entry('after', 'work', 4_000, '2026-11-19T12:00:00.1234561Z'),
    ];
    const lines = accountLines({
      entries: close,
      settlements: [settlement(1, '2026-11-19T12:00:00.123456+00:00', close)],
    });
    expect(names(lines)).toEqual(['after', 'settlement 1', 'at', 'before']);
    const [, settled] = lines;
    expect(settled?.kind === 'settlement' && settled.settlement.balance).toBe(3_000);
  });

  it('puts two settlements of one moment in the order of their numbers, whatever the order given', () => {
    const at = '2026-11-20T12:00:00Z';
    const lines = accountLines({ entries, settlements: [settlement(5, at, entries), settlement(4, at, entries)] });
    expect(names(lines).slice(3, 5)).toEqual(['settlement 5', 'settlement 4']);
  });

  it('keeps a settlement with no entry before it, and one after every entry', () => {
    const early = settlement(1, '2026-11-01T08:00:00Z', entries);
    const late = settlement(9, '2026-11-30T08:00:00Z', entries);
    const lines = names(accountLines({ entries, settlements: [late, early] }));
    expect(lines[0]).toBe('settlement 9');
    expect(lines.at(-1)).toBe('settlement 1');
    expect(accountLines({ entries: [], settlements: [] })).toEqual([]);
  });

  it('adds up, from his last settlement, to his balance', () => {
    const statement = statementOf({ entries, settlements });
    expect(statement.from?.number).toBe(3);
    expect(statement.broughtForward).toBe(String(settlements[1]!.balance));
    expect(BigInt(statement.broughtForward) + BigInt(statement.earned) - BigInt(statement.taken)).toBe(6_880_000n);
  });
});

describe('an entry', () => {
  const byId = (id: string) => entries.find((each) => each.id === id)!;
  const rowOf = (id: string) =>
    accountLines({ entries, settlements }).find((line) => line.kind === 'entry' && line.row.entry.id === id)!;

  it('is named as his statement names it', () => {
    expect(entries.map(entryTitle)).toEqual([
      'کارکرد برگهٔ کار ۲۲',
      'پیش‌پرداخت',
      'پرداخت',
      'کارکرد برگهٔ کار ۳۱',
      'کم‌پرداخت برگهٔ کار ۳۱',
      'کم‌پرداخت',
      'کسر',
    ]);
  });

  it('names a reversal by what it takes back and of when', () => {
    const back = rowOf('back');
    expect(back.kind === 'entry' && lineTitle(back.row)).toBe('برگشت کم‌پرداخت برگهٔ کار ۳۱، ۳۰ آبان ۱۴۰۵');
  });

  it('says what work pays, the bank’s number of a transfer, and why', () => {
    expect(entryLines(byId('work22'))).toEqual(['تحویل ۱، ۵۸ تکهٔ سالم']);
    expect(entryLines(byId('advance'))).toEqual(['پیگیری ۸۸۴۱۲۰']);
    expect(entryLines(byId('payment'))).toEqual([]);
    expect(entryLines(byId('credit'))).toEqual(['بابت: ۲ تکهٔ سالم را خراب زده بودیم']);
    expect(entryLines(byId('back'))).toEqual(['دلیل: دو بار ثبت شده بود']);
    expect(entryLines(byId('deduction'))).toEqual(['بابت: دو قرقره نخ اضافه از انبار']);
  });

  it('says no pieces for work taken back by a correction, only why', () => {
    const corrected = entry('fix', 'work', -3_600_000, '2026-11-21T09:15:00Z', {
      payLine: payLine(33, 2, 30),
      reverses: 'work33',
      reason: '۵ تکه برای تعمیر بود',
    });
    expect(entryLines(corrected)).toEqual(['دلیل: ۵ تکه برای تعمیر بود']);
  });

  it('opens the work order it names, and nothing for the rest', () => {
    expect(entries.map(workOrderOfEntry)).toEqual(['w22', null, null, 'w31', 'w31', null, null]);
  });
});

describe('a settlement', () => {
  it('is found by its number in his own account only', () => {
    expect(settlementOf(settlements, 3)?.id).toBe('s3');
    expect(settlementOf(settlements, 4)).toBeNull();
  });

  it('is a number in the address, or nothing', () => {
    expect(settlementNumberOf('7')).toBe(7);
    expect(settlementNumberOf('120')).toBe(120);
    for (const value of [undefined, '', '0', '07', '-1', '1.5', '۷', 'abc', '1234567890']) {
      expect(settlementNumberOf(value)).toBeNull();
    }
  });

  it('says whose the balance was at its moment', () => {
    expect([1, -1, 0].map(balanceThen)).toEqual([
      'طلب شما از کارگاه در آن روز',
      'بدهی شما به کارگاه در آن روز',
      'حساب شما در آن روز صاف بود',
    ]);
  });
});
