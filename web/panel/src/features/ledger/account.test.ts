import { describe, expect, it } from 'vitest';
import {
  accountPaidFrom,
  balanceAfter,
  balanceWord,
  beyondBalance,
  earliestPaidOn,
  entryTitle,
  mayBeTakenBack,
  mayTakeBack,
  paidOnProblem,
  refusedAt,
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

// The balance after each entry and the two columns' sums moved to web/shared with the figures (10.4e).
describe('an entry', () => {
  it('names each entry', () => {
    expect(entries.map(entryTitle)).toEqual([
      'کارکرد برگهٔ کار ۳۱',
      'پیش‌پرداخت',
      'پیش‌پرداخت',
      'پرداخت',
      'کسر',
      'کم‌پرداخت برگهٔ کار ۳۱',
    ]);
  });
});

describe('the balance', () => {
  it('says whose it is in words', () => {
    expect(balanceWord('علی', 5)).toBe('طلب علی');
    expect(balanceWord('علی', -5)).toBe('بدهی علی به کارگاه');
    expect(balanceWord('علی', 0)).toBe('حساب صاف است');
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

  it('leaves the account picked, the only one, or the last payment’s, and otherwise is asked', () => {
    const [melat, saman] = [
      { id: 'melat', name: 'ملت' },
      { id: 'saman', name: 'سامان' },
    ];
    const several = { accounts: [melat, saman], lastPaidFrom: 'saman' };
    expect(accountPaidFrom(several, undefined)).toBe(saman);
    expect(accountPaidFrom(several, 'melat')).toBe(melat);
    expect(accountPaidFrom({ ...several, lastPaidFrom: null }, undefined)).toBeUndefined();
    expect(accountPaidFrom({ accounts: [melat], lastPaidFrom: null }, undefined)).toBe(melat);
    expect(accountPaidFrom({ accounts: [], lastPaidFrom: null }, undefined)).toBeUndefined();
    // One picked that is no longer among them is not kept.
    expect(accountPaidFrom({ ...several, lastPaidFrom: null }, 'gone')).toBeUndefined();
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
    expect(refusedAt({ code: 'ledger.payment_account_not_found' }).field).toBe('fromAccount');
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
