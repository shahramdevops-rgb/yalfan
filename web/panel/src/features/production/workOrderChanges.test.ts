import { describe, expect, it } from 'vitest';
import { payWithCredits } from '@yalfan/shared/format/money';
import type { LedgerEntry } from '../ledger/accountApi';
import {
  afterMove,
  allMoved,
  creditsOf,
  mayBeCredited,
  mayCancel,
  mayCredit,
  mayHoldCredits,
  mayMove,
  mayPrint,
  movePart,
  overWholePay,
} from './workOrderChanges';
import type { WorkOrderDetails } from './workOrdersApi';

type Row = WorkOrderDetails['deliveries'][number];

const row = (kind: Row['kind'], reversedBy: number | null = null): Row => ({
  id: `${kind}-${String(reversedBy)}`,
  number: 1,
  kind,
  accepted: 0,
  rework: 0,
  rejected: 0,
  takenBack: 0,
  recordedAt: '2026-11-20T08:30:00Z',
  reverses: null,
  reversedBy,
  movedTo: null,
  reason: null,
});

const open = { isCancelled: false, settlement: null, outstanding: 30, deliveries: [] as Row[] };
const settlement = { id: 's', number: 3 };

describe('what may be done with a work order', () => {
  it('moves pieces still out, and nothing of a cancelled or settled one', () => {
    expect(mayMove(open)).toBe(true);
    expect(mayMove({ ...open, outstanding: 0 })).toBe(false);
    expect(mayMove({ ...open, isCancelled: true })).toBe(false);
    expect(mayMove({ ...open, settlement })).toBe(false);
  });

  it('prints the slip of pieces still out, and no paper for a cancelled or settled one', () => {
    expect(mayPrint(open)).toBe(true);
    expect(mayPrint({ ...open, outstanding: 0 })).toBe(false);
    expect(mayPrint({ ...open, isCancelled: true })).toBe(false);
    expect(mayPrint({ ...open, settlement })).toBe(false);
  });

  it('cancels only while no check stands, even one that only sent pieces back for rework', () => {
    expect(mayCancel(open)).toBe(true);
    expect(mayCancel({ ...open, deliveries: [row('move')] })).toBe(true);
    expect(mayCancel({ ...open, deliveries: [row('check', 2), row('reversal')] })).toBe(true);
    expect(mayCancel({ ...open, deliveries: [row('check')] })).toBe(false);
    expect(mayCancel({ ...open, outstanding: 0 })).toBe(false);
  });

  it('tells one whose every piece was moved from one all back', () => {
    expect(allMoved({ isCancelled: false, quantity: 40, takenBack: 40 })).toBe(true);
    expect(allMoved({ isCancelled: false, quantity: 40, takenBack: 10 })).toBe(false);
    expect(allMoved({ isCancelled: true, quantity: 40, takenBack: 40 })).toBe(false);
  });

  it('credits one a piece came back from, settled or not, never a cancelled one', () => {
    expect(mayBeCredited({ isCancelled: false, accepted: 1, rejected: 0 })).toBe(true);
    expect(mayBeCredited({ isCancelled: false, accepted: 0, rejected: 4 })).toBe(true);
    expect(mayBeCredited({ isCancelled: false, accepted: 0, rejected: 0 })).toBe(false);
    expect(mayBeCredited({ isCancelled: true, accepted: 1, rejected: 0 })).toBe(false);
  });

  it('reads the account of one a check was ever written on', () => {
    expect(mayHoldCredits({ deliveries: [] })).toBe(false);
    expect(mayHoldCredits({ deliveries: [row('move')] })).toBe(false);
    expect(mayHoldCredits({ deliveries: [row('check', 2), row('reversal')] })).toBe(true);
  });

  it('shows the credit to the owner and the manager only', () => {
    expect(mayCredit('owner')).toBe(true);
    expect(mayCredit('manager')).toBe(true);
    expect(mayCredit('operator')).toBe(false);
    expect(mayCredit(undefined)).toBe(false);
  });
});

describe('what a move leaves and takes', () => {
  it('takes the untouched pieces first, so the rework stays (ADR 0036 question 1)', () => {
    const now = { outstanding: 30, reworkOutstanding: 10 };
    expect(afterMove(now, 15)).toEqual({ pieces: 15, rework: 10, reworkMoved: 0 });
    expect(afterMove(now, 20)).toEqual({ pieces: 10, rework: 10, reworkMoved: 0 });
    expect(afterMove(now, 24)).toEqual({ pieces: 6, rework: 6, reworkMoved: 4 });
    expect(afterMove(now, 30)).toEqual({ pieces: 0, rework: 0, reworkMoved: 10 });
  });

  it('puts a refusal on the part of the form it is about', () => {
    expect(movePart('production.take_back_over_outstanding')).toBe('count');
    expect(movePart('production.contractor_inactive')).toBe('contractor');
    expect(movePart('production.rate_changed')).toBe('rate');
    expect(movePart('production.due_date_past')).toBe('days');
    expect(movePart('production.order_changed')).toBe('form');
    expect(movePart('network.unreachable')).toBe('form');
  });
});

const entry = (id: string, kind: LedgerEntry['kind'], more: Partial<LedgerEntry>): LedgerEntry => ({
  id,
  kind,
  amount: 100,
  recordedAt: '2026-11-20T08:30:00Z',
  reverses: null,
  reversedBy: null,
  reason: null,
  payLine: null,
  transfer: null,
  workOrder: null,
  ...more,
});

describe('the credits of a work order', () => {
  const entries = [
    entry('1', 'work', {}),
    entry('2', 'credit', { amount: 500_000, reason: 'نرخ', workOrder: { id: 'w', number: 31 }, reversedBy: '4' }),
    entry('3', 'credit', { amount: 700_000, reason: 'تعداد', workOrder: { id: 'other', number: 32 } }),
    entry('4', 'credit', { amount: -500_000, reason: 'اشتباه بود', reverses: '2' }),
    entry('5', 'credit', { amount: 300_000, reason: 'نرخ', workOrder: { id: 'w', number: 31 } }),
    entry('6', 'deduction', { amount: -200_000, reason: 'کسر' }),
  ];

  it('are those that name it, one taken back marked, the reversal itself left out', () => {
    expect(creditsOf(entries, 'w').map(({ id, amount, takenBack }) => [id, amount, takenBack])).toEqual([
      ['2', 500_000, true],
      ['5', 300_000, false],
    ]);
    expect(creditsOf(entries, 'none')).toEqual([]);
  });

  it('add to its pay while they stand, as whole numbers', () => {
    const workOrder = { accepted: 45, rate: 450_000 };
    expect(payWithCredits(workOrder, creditsOf(entries, 'w'))).toBe('20550000');
    expect(payWithCredits(workOrder, creditsOf(entries, 'none'))).toBeNull();
    expect(payWithCredits(workOrder, creditsOf(entries.slice(0, 4), 'w'))).toBeNull();

    // Far past what a floating-point number holds exactly.
    const large = creditsOf([entry('7', 'credit', { amount: 1, workOrder: { id: 'w', number: 31 } })], 'w');
    expect(payWithCredits({ accepted: 9_999_999, rate: 999_999_999_999 }, large)).toBe('9999998999990000002');
  });

  it('look mistyped over what all that came back would pay at its own rate', () => {
    const workOrder = { accepted: 45, rejected: 5, rate: 450_000 };
    expect(overWholePay('', workOrder)).toBe(false);
    expect(overWholePay('22500000', workOrder)).toBe(false);
    expect(overWholePay('22500001', workOrder)).toBe(true);

    // All typed as rejected by mistake: the right credit is the whole pay, with no warning.
    expect(overWholePay('2250000', { accepted: 0, rejected: 5, rate: 450_000 })).toBe(false);
  });
});
