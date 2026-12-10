import { describe, expect, it } from 'vitest';
import { magnitude, sideOf } from './balance';

describe('the balance', () => {
  it('says whose it is', () => {
    expect([1, -1, 0, '-0', '120000', '-120000'].map((balance) => sideOf(balance as never))).toEqual([
      'owed',
      'owes',
      'even',
      'even',
      'owed',
      'owes',
    ]);
  });

  it('shows the figure with no minus, exactly', () => {
    expect(magnitude(-5)).toBe('5');
    expect(magnitude('-0')).toBe('0');
    expect(magnitude('-9007199254740993')).toBe('9007199254740993');
  });
});
