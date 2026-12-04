import { describe, expect, it } from 'vitest';
import {
  accountSums,
  balanceAfter,
  balanceWord,
  beyondBalance,
  earliestPaidOn,
  entryTitle,
  ledgerRows,
  magnitude,
  mayBeTakenBack,
  mayTakeBack,
  paidOnProblem,
  refusedAt,
  sideOf,
  startKind,
} from './account';
import type { LedgerEntry } from './accountApi';

const entry = (
  id: string,
  kind: LedgerEntry['kind'],
  amount: number,
  more: Partial<LedgerEntry> = {},
): LedgerEntry => ({
  id,
  kind,
  amount,
  recordedAt: '2026-11-20T08:30:00Z',
  reverses: null,
  reversedBy: null,
  reason: null,
  payLine: null,
  transfer: null,
  workOrder: null,
  ...more,
});

const payLine = { workOrderId: 'w', workOrderNumber: 31, deliveryNumber: 2, pieces: 45, rate: 450_000 };

/** Work, an advance taken back, a payment, a deduction and a credit, as the account reads them. */
const entries = [
  entry('work', 'work', 20_250_000, { payLine }),
  entry('advance', 'advance', -5_000_000, { reversedBy: 'back' }),
  entry('back', 'advance', 5_000_000, { reverses: 'advance', reason: 'اشتباه بود' }),
  entry('payment', 'payment', -12_000_000),
  entry('deduction', 'deduction', -500_000, { reason: 'دو تکهٔ خراب' }),
  entry('credit', 'credit', 1_350_000, { workOrder: { id: 'w', number: 31 }, reason: 'نرخ کم بود' }),
];

describe('the ledger', () => {
  it('shows the last entry first, with the balance after each', () => {
    const rows = ledgerRows(entries);
    expect(rows.map((row) => row.entry.id)).toEqual(['credit', 'deduction', 'payment', 'back', 'advance', 'work']);
    expect(rows.map((row) => row.balance)).toEqual([
      '9100000',
      '7750000',
      '8250000',
      '20250000',
      '15250000',
      '20250000',
    ]);
  });

  it('puts work and credits in one column and the rest in the other, a reversal negative in its own', () => {
    const columns = Object.fromEntries(ledgerRows(entries).map((row) => [row.entry.id, [row.earned, row.taken]]));
    expect(columns).toEqual({
      work: ['20250000', null],
      advance: [null, '5000000'],
      back: [null, '-5000000'],
      payment: [null, '12000000'],
      deduction: [null, '500000'],
      credit: ['1350000', null],
    });
  });

  it('says what a reversal takes back', () => {
    const back = ledgerRows(entries).find((row) => row.entry.id === 'back')!;
    expect(back.takesBack?.id).toBe('advance');
    expect(ledgerRows(entries).find((row) => row.entry.id === 'payment')!.takesBack).toBeNull();
  });

  it('adds up each column net of what was taken back, so the two make the balance', () => {
    const sums = accountSums(entries);
    expect(sums).toEqual({ earned: '21600000', taken: '12500000' });
    expect(BigInt(sums.earned) - BigInt(sums.taken)).toBe(BigInt(ledgerRows(entries)[0]!.balance));
    expect(accountSums([])).toEqual({ earned: '0', taken: '0' });
    const credit = entry('a', 'credit', 500, { reversedBy: 'b' });
    expect(accountSums([credit, entry('b', 'credit', -500, { reverses: 'a' })]).earned).toBe('0');
  });

  it('adds up exactly beyond what a floating-point number holds', () => {
    const large = Array.from({ length: 10 }, (_, index) => entry(String(index), 'work', 999_999_999_999_999));
    expect(accountSums(large).earned).toBe('9999999999999990');
    expect(ledgerRows(large)[0]!.balance).toBe('9999999999999990');
  });

  it('names each entry', () => {
    expect(entries.map(entryTitle)).toEqual([
      'کارکرد برگهٔ ۳۱',
      'پیش‌پرداخت',
      'پیش‌پرداخت',
      'پرداخت',
      'کسر',
      'جبران برگهٔ ۳۱',
    ]);
  });
});

describe('the balance', () => {
  it('says whose it is, with no minus on the figure', () => {
    expect([1, -1, 0].map((balance) => sideOf(balance))).toEqual(['owed', 'owes', 'even']);
    expect(balanceWord('علی', 5)).toBe('طلب علی');
    expect(balanceWord('علی', -5)).toBe('بدهی علی به کارگاه');
    expect(balanceWord('علی', 0)).toBe('حساب صاف است');
    expect(magnitude(-5)).toBe('5');
    expect(magnitude('-0')).toBe('0');
  });

  it('is less by what is paid, and goes back by what is taken back', () => {
    expect(balanceAfter(9_100_000, '10000000')).toBe('-900000');
    expect(balanceAfter(9_100_000, -500_000)).toBe('9600000');
  });
});

describe('taking an entry back', () => {
  it('is for a typed entry that stands, never work, a reversal or one taken back already', () => {
    expect(entries.filter(mayBeTakenBack).map((each) => each.id)).toEqual(['payment', 'deduction', 'credit']);
  });

  it('is the owner’s and the manager’s', () => {
    expect(['owner', 'manager', 'operator', undefined].map(mayTakeBack)).toEqual([true, true, false, false]);
  });
});

describe('recording a payment', () => {
  it('starts as a payment when he is owed, and as an advance when he is not', () => {
    expect([1, 0, -1].map((balance) => startKind(balance))).toEqual(['payment', 'advance', 'advance']);
  });

  it('says how much is beyond what he is owed, and nothing of an advance', () => {
    expect(beyondBalance('payment', '5000', 5000)).toBeNull();
    expect(beyondBalance('payment', '5001', 5000)).toBe('1');
    expect(beyondBalance('payment', '5000', -300)).toBe('5000');
    expect(beyondBalance('deduction', '5001', 5000)).toBe('1');
    expect(beyondBalance('advance', '5001', 5000)).toBeNull();
    expect(beyondBalance('payment', '', 5000)).toBeNull();
  });

  it('takes a day from thirty days ago to today, as the API does', () => {
    expect(earliestPaidOn('2026-12-04')).toBe('2026-11-04');
    expect(earliestPaidOn('2026-03-01')).toBe('2026-01-30');
    expect(paidOnProblem('2026-12-04', '2026-12-04')).toBeNull();
    expect(paidOnProblem('2026-11-04', '2026-12-04')).toBeNull();
    expect(paidOnProblem('2026-11-03', '2026-12-04')).toBe('ledger.paid_on_too_old');
    expect(paidOnProblem('2026-12-05', '2026-12-04')).toBe('ledger.paid_on_future');
  });

  it('says a refusal beside the field it belongs to', () => {
    expect(refusedAt({ code: 'ledger.paid_on_future' })).toEqual({ field: 'paidOn', code: 'ledger.paid_on_future' });
    expect(refusedAt({ code: 'ledger.amount_too_large' }).field).toBe('amount');
    expect(refusedAt({ code: 'ledger.reason_too_long' }).field).toBe('reason');
    expect(
      refusedAt({
        code: 'validation.failed',
        errors: [{ field: 'bankReference', code: 'validation.too_long' }],
      }),
    ).toEqual({ field: 'reference', code: 'validation.too_long' });
    // One it does not know, or of a field the form does not have, is the whole form's.
    expect(
      refusedAt({ code: 'validation.failed', errors: [{ field: 'revision', code: 'validation.required' }] }),
    ).toEqual({ field: 'form', code: 'validation.failed' });
    expect(refusedAt({ code: 'server.unexpected' }).field).toBe('form');
  });
});
