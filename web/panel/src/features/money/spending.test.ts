import { describe, expect, it } from 'vitest';
import { t } from '../../shared/i18n/fa';
import { monthAsked, monthCaption, spendingRows, takenByOwner, type Spending } from './spending';

const today = '2026-11-25';
const aban = { year: 1405, month: 8 };
const azar = { year: 1405, month: 9 };

describe('the month asked for', () => {
  it('is this one for none, for anything odd and for one still to come', () => {
    expect(monthAsked(null, today)).toEqual(azar);
    expect(monthAsked('1405-08', today)).toEqual(aban);
    for (const odd of ['آبان', '1405-09', '1405-10', '1406-01']) {
      expect(monthAsked(odd, today)).toEqual(azar);
    }
  });
});

describe('the name over a month', () => {
  it('says when it is not a whole one', () => {
    expect(monthCaption(aban, today, '2026-08-01')).toBe('آبان');
    expect(monthCaption(azar, today, '2026-08-01')).toBe('آذر، تا امروز');
    expect(monthCaption(aban, today, '2026-11-14')).toBe('آبان، از روز ۲۳');
    expect(monthCaption(azar, today, '2026-11-14')).toBe('آذر، تا امروز');
    expect(monthCaption(azar, today, '2026-11-23')).toBe('آذر، از روز ۲ تا امروز');
  });

  it('says nothing of accounts added on its first day, or in that month of another year', () => {
    expect(monthCaption(aban, today, '2026-10-23')).toBe('آبان');
    expect(monthCaption(aban, today, '2025-11-14')).toBe('آبان');
  });
});

describe('the rows of a month', () => {
  const category = (name: string, amount: number, kind: Spending['categories'][number]['kind'] = 'expense') => ({
    id: name,
    name,
    kind,
    amount,
  });
  const spending = (more: Partial<Spending>): Spending => ({
    recordedSince: '2026-08-01',
    contractors: 0,
    categories: [],
    uncategorised: 0,
    total: 0,
    ...more,
  });
  const month = spending({
    contractors: 300,
    categories: [category('پارچه', 500), category('برداشت شخصی', 900, 'personal'), category('متفرقه', 20, 'other')],
  });
  const before = spending({
    contractors: 400,
    categories: [category('قبض‌ها', 9), category('اجاره', 80), category('بیمه', 9), category('متفرقه', 30, 'other')],
    uncategorised: 5,
  });
  const read = (rows: ReturnType<typeof spendingRows>) =>
    rows.map(({ name, amount, before: was }) => [name, amount, was]);

  it('are the most spent first, then what only the month before spent on, and not what the owner took', () => {
    expect(read(spendingRows(month, before))).toEqual([
      ['پارچه', 500, 0],
      [t('spending.contractors'), 300, 400],
      ['متفرقه', 20, 30],
      ['اجاره', 0, 80],
      ['بیمه', 0, 9],
      ['قبض‌ها', 0, 9],
      [t('moneyRows.out'), 0, 5],
    ]);
  });

  it('are its own alone where there is no month before', () => {
    expect(read(spendingRows(month, null))).toEqual([
      ['پارچه', 500, 0],
      [t('spending.contractors'), 300, 0],
      ['متفرقه', 20, 0],
    ]);
    expect(spendingRows(spending({}), null)).toEqual([]);
  });

  it('leave what the owner took to a line of its own, there when it was taken in either month', () => {
    expect(takenByOwner(month, before)).toMatchObject({ name: 'برداشت شخصی', amount: 900, before: 0 });
    expect(takenByOwner(before, month)).toMatchObject({ amount: 0, before: 900 });
    expect(takenByOwner(before, null)).toBeNull();
  });
});
