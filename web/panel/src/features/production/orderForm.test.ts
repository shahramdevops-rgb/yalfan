import { describe, expect, it } from 'vitest';
import {
  addDays,
  dueFromDays,
  noSize,
  orderLines,
  piecesChanged,
  piecesOf,
  sizeBoxes,
  tooMany,
  typedDigits,
} from './orderForm';

const small = { id: 'small', name: 'کوچک' };
const large = { id: 'large', name: 'بزرگ' };

describe('a return day typed as days', () => {
  it('counts days on the calendar, across a month and a year', () => {
    expect(addDays('2026-11-25', 12)).toBe('2026-12-07');
    expect(addDays('2026-12-25', 10)).toBe('2027-01-04');
  });

  it('is none when empty, a day from 1 to 365, and out of range otherwise', () => {
    expect(dueFromDays('', '2026-11-25')).toEqual({ kind: 'none' });
    expect(dueFromDays('1', '2026-11-25')).toEqual({ kind: 'day', day: '2026-11-26' });
    expect(dueFromDays('365', '2026-11-25')).toEqual({ kind: 'day', day: '2027-11-25' });
    expect(dueFromDays('0', '2026-11-25')).toEqual({ kind: 'outOfRange' });
    expect(dueFromDays('366', '2026-11-25')).toEqual({ kind: 'outOfRange' });
  });
});

describe('the pieces typed per size', () => {
  it('keeps the digits of what is typed, Persian or Latin', () => {
    expect(typedDigits('۱۵۰')).toBe('150');
    expect(typedDigits('1,5a0')).toBe('150');
    expect(typedDigits('12345678')).toBe('123456');
  });

  it('sends the sizes with pieces in the order they are shown, leaving out empty and zero', () => {
    const boxes = [small, large, { id: 'empty', name: 'متوسط' }, { id: 'zero', name: 'خیلی بزرگ' }];

    expect(orderLines({ large: '100', small: '150', empty: '', zero: '0' }, boxes)).toEqual([
      { sizeId: 'small', quantity: 150 },
      { sizeId: 'large', quantity: 100 },
    ]);
  });

  it('sends one number with no size for a model without sizes', () => {
    const boxes = sizeBoxes({ isActive: true, sizes: [] });

    expect(boxes).toEqual([{ id: noSize, name: null }]);
    expect(orderLines({ [noSize]: '300' }, boxes)).toEqual([{ sizeId: null, quantity: 300 }]);
  });

  it('names the sizes asked for more than an order may hold', () => {
    expect(tooMany({ small: '100000', large: '100001' })).toEqual(['large']);
  });

  it('fills the form from an order', () => {
    expect(piecesOf([{ size: small, quantity: 150 }])).toEqual({ small: '150' });
    expect(piecesOf([{ size: null, quantity: 300 }])).toEqual({ [noSize]: '300' });
  });
});

describe('the boxes shown', () => {
  it('is one for each size of the model, in its order', () => {
    expect(sizeBoxes({ isActive: true, sizes: [small, large] }, [{ size: large, quantity: 5 }])).toEqual([
      small,
      large,
    ]);
  });

  it('keeps a box, first, for pieces ordered before the model had sizes', () => {
    const boxes = sizeBoxes({ isActive: true, sizes: [small, large] }, [{ size: null, quantity: 50 }]);

    expect(boxes.map((box) => box.id)).toEqual([noSize, 'small', 'large']);
  });

  it('offers no new size of a model switched off', () => {
    expect(sizeBoxes({ isActive: false, sizes: [small, large] }, [{ size: large, quantity: 5 }])).toEqual([large]);
  });
});

describe('pieces typed and not saved', () => {
  const boxes = [small, large];
  const saved = [
    { size: small, quantity: 150 },
    { size: large, quantity: 100 },
  ];
  const typed = (change: Record<string, string>) => piecesChanged({ ...piecesOf(saved), ...change }, boxes, saved);

  it('are none while the form says what the order has, also when a number is typed back', () => {
    expect(typed({})).toBe(false);
    expect(typed({ small: '0150' })).toBe(false);
  });

  it('are a number changed, taken off, or added', () => {
    expect(typed({ small: '120' })).toBe(true);
    expect(typed({ large: '' })).toBe(true);
    expect(piecesChanged({ small: '150', large: '5' }, boxes, [{ size: small, quantity: 150 }])).toBe(true);
  });

  it('are seen on a model without sizes, and when pieces of no size move to one', () => {
    const plain = [{ size: null, quantity: 300 }];
    expect(piecesChanged({ [noSize]: '300' }, [{ id: noSize, name: null }], plain)).toBe(false);
    expect(piecesChanged({ [noSize]: '301' }, [{ id: noSize, name: null }], plain)).toBe(true);
    expect(piecesChanged({ [noSize]: '', small: '300' }, [{ id: noSize, name: null }, small], plain)).toBe(true);
  });
});
