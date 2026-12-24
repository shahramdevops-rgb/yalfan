import { describe, expect, it } from 'vitest';
import { addDays, dueFromDays, noSize, orderLines, piecesOf, sizeBoxes, tooMany, typedDigits } from './orderForm';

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
