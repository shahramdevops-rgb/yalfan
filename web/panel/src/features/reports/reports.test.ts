import { describe, expect, it } from 'vitest';
import { balanceSides, isReportTab, lateOnly, shareText, workOutSummary } from './reports';
import type { WorkOrderOut } from './reportsApi';

const workOrder = (number: number, daysLate: number): WorkOrderOut => ({
  id: `w${String(number)}`,
  number,
  contractor: { id: 'c', fullName: 'علی رضایی', isActive: true },
  product: { id: 'p', number: 101, name: 'کوله' },
  part: { id: 'a', name: 'دسته' },
  given: 100,
  outstanding: 20,
  reworkOutstanding: 0,
  dueOn: '2026-11-20',
  daysLate,
});

describe('the tabs', () => {
  it('knows its three tabs and nothing else', () => {
    expect(isReportTab('work-out')).toBe(true);
    expect(isReportTab('balances')).toBe(true);
    expect(isReportTab('quality')).toBe(true);
    expect(isReportTab('payroll')).toBe(false);
    expect(isReportTab(undefined)).toBe(false);
  });
});

describe('the work out', () => {
  it('keeps only the late ones, in the order the API gave', () => {
    const rows = [workOrder(28, 5), workOrder(30, 2), workOrder(31, 0)];
    expect(lateOnly(rows).map((row) => row.number)).toEqual([28, 30]);
  });

  it('says how many of the work orders out are late', () => {
    expect(workOutSummary([workOrder(28, 5), workOrder(30, 2), workOrder(31, 0)])).toBe(
      '۲ تا از ۳ برگهٔ کار بیرون دیرکرد دارد.',
    );
  });

  it('says so when none is late', () => {
    expect(workOutSummary([workOrder(31, 0)])).toBe('۱ برگهٔ کار بیرون است و هیچ‌کدام دیرکرد ندارد.');
  });
});

describe('a share of the pieces finished', () => {
  it('is a whole percent, rounded down, so it never reads more than it is', () => {
    expect(shareText(25, 185)).toBe('۱۳٪');
    expect(shareText(1, 3)).toBe('۳۳٪');
    expect(shareText(2, 3)).toBe('۶۶٪');
  });

  it('reads 100% only when every piece is', () => {
    expect(shareText(999, 1000)).toBe('۹۹٪');
    expect(shareText(10, 10)).toBe('۱۰۰٪');
  });

  it('says less than one percent for a piece that rounds to nothing, and 0% for none', () => {
    expect(shareText(1, 601)).toBe('کمتر از ۱٪');
    expect(shareText(0, 601)).toBe('۰٪');
  });

  it('passes 100% when pieces went back to be fixed more than once', () => {
    expect(shareText(12, 8)).toBe('۱۵۰٪');
  });

  it('has none while nothing is finished', () => {
    expect(shareText(6, 0)).toBeNull();
  });

  it('stays exact past what a floating-point share would hold', () => {
    expect(shareText(4_503_599_627_370_495, 9_007_199_254_740_991)).toBe('۴۹٪');
  });
});

describe('a balance', () => {
  it('goes in the column of whose it is, never with a minus', () => {
    expect(balanceSides(48_500_000)).toEqual({ owed: 48_500_000, owes: null });
    expect(balanceSides(-5_000_000)).toEqual({ owed: null, owes: '5000000' });
    expect(balanceSides(0)).toEqual({ owed: null, owes: null });
  });

  it('keeps an amount larger than a number holds exactly', () => {
    expect(balanceSides('-123456789012345678')).toEqual({ owed: null, owes: '123456789012345678' });
  });
});
