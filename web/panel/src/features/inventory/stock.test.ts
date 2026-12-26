import { describe, expect, it } from 'vitest';
import {
  asksIfOnShelf,
  earliestReceivedOn,
  isInCount,
  isLow,
  receivedOnProblem,
  refusedAt,
  stands,
  stockRows,
  usedUntilNow,
  withPurchase,
  type Movement,
} from './stock';

const counted = { countedOn: '2026-12-26' };
const never = { countedOn: null };

describe('a purchase', () => {
  it('is asked whether it was on the shelf only of the last count’s own day', () => {
    expect(asksIfOnShelf(counted, '2026-12-26')).toBe(true);
    expect(asksIfOnShelf(counted, '2026-12-25')).toBe(false);
    expect(asksIfOnShelf(counted, '2026-12-27')).toBe(false);
    expect(asksIfOnShelf(never, '2026-12-26')).toBe(false);
  });

  it('is in the count when it came before it, or that day and was on the shelf', () => {
    expect(isInCount(counted, '2026-12-25', null)).toBe(true);
    expect(isInCount(counted, '2026-12-27', null)).toBe(false);
    expect(isInCount(counted, '2026-12-26', true)).toBe(true);
    expect(isInCount(counted, '2026-12-26', false)).toBe(false);
    expect(isInCount(counted, '2026-12-26', null)).toBeNull();
    expect(isInCount(never, '2026-12-25', null)).toBe(false);
  });

  it('came today or within half a year', () => {
    expect(receivedOnProblem('2026-12-27', '2026-12-26')).toBe('inventory.received_on_future');
    expect(receivedOnProblem('2026-12-26', '2026-12-26')).toBeNull();
    expect(earliestReceivedOn('2026-12-26')).toBe('2026-06-29');
    expect(receivedOnProblem('2026-06-29', '2026-12-26')).toBeNull();
    expect(receivedOnProblem('2026-06-28', '2026-12-26')).toBe('inventory.received_on_too_old');
  });
});

it('adds and takes off with no trace of the machine’s fractions', () => {
  expect(withPurchase(0.1, 0.2)).toBe(0.3);
  expect(usedUntilNow(130.3, 95.1)).toBe(35.2);
  expect(usedUntilNow(0.3, withPurchase(0.1, 0.2))).toBe(0);
  expect(usedUntilNow(80, 110)).toBe(-30);
});

it('is running out when it was counted and there is less than its level', () => {
  expect(isLow({ onHand: 19.99, lowLevel: 20 })).toBe(true);
  expect(isLow({ onHand: 0, lowLevel: 20 })).toBe(true);
  expect(isLow({ onHand: 20, lowLevel: 20 })).toBe(false);
  expect(isLow({ onHand: null, lowLevel: 20 })).toBe(false);
  expect(isLow({ onHand: 0, lowLevel: null })).toBe(false);
});

it('reads the rows the last first, a reversal with the row it takes back', () => {
  const row = (id: string, reverses: string | null, reversedBy: string | null) =>
    ({ id, reverses, reversedBy }) as Movement;
  const rows = stockRows([row('a', null, null), row('b', null, 'c'), row('c', 'b', null)]);

  expect(rows.map(({ movement, takesBack }) => [movement.id, takesBack?.id ?? null])).toEqual([
    ['c', 'b'],
    ['b', null],
    ['a', null],
  ]);
  expect(rows.map(({ movement }) => stands(movement))).toEqual([false, false, true]);
});

it('says a refusal beside its field, and any other of the whole form', () => {
  const invalid = (field: string, code: string) => ({ code: 'validation.failed', errors: [{ field, code }] });
  expect(refusedAt(invalid('amount', 'quantity.too_precise'))).toEqual({
    field: 'amount',
    code: 'quantity.too_precise',
  });
  expect(refusedAt(invalid('revision', 'validation.required'))).toEqual({ field: 'form', code: 'validation.failed' });
  expect(refusedAt({ code: 'inventory.received_on_too_old' }).field).toBe('receivedOn');
  expect(refusedAt({ code: 'inventory.on_shelf_unanswered' }).field).toBe('onShelf');
  expect(refusedAt({ code: 'inventory.stock_changed' }).field).toBe('form');
});
