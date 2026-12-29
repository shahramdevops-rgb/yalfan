// A Jalali month as a page goes through them (task 7.3b): which one a day is in, the one before and after, and its first
// and last day, which is what the API is asked, since it knows no calendar but its own (ADR 0005).
import { daysInJalaliMonth, fromJalali, jalaliMonthNames, toJalali } from '@yalfan/shared/format/jalali';
import { toPersianDigits } from '@yalfan/shared/format/digits';

export interface JalaliMonth {
  year: number;
  /** 1 is Farvardin, 12 Esfand. */
  month: number;
}

export function monthOf(day: string): JalaliMonth {
  const { year, month } = toJalali(day);
  return { year, month };
}

export const monthBefore = ({ year, month }: JalaliMonth): JalaliMonth =>
  month === 1 ? { year: year - 1, month: 12 } : { year, month: month - 1 };

export const monthAfter = ({ year, month }: JalaliMonth): JalaliMonth =>
  month === 12 ? { year: year + 1, month: 1 } : { year, month: month + 1 };

/** Below zero when the first comes before the second, 0 for one month. */
export const compareMonths = (a: JalaliMonth, b: JalaliMonth) => a.year - b.year || a.month - b.month;

/** Its first and its last day, both of it, as the API writes a day. */
export function daysOfMonth({ year, month }: JalaliMonth): { from: string; to: string } {
  return {
    from: fromJalali({ year, month, day: 1 })!,
    to: fromJalali({ year, month, day: daysInJalaliMonth(year, month) })!,
  };
}

/** «آذر». */
export const monthName = ({ month }: JalaliMonth) => jalaliMonthNames[month - 1]!;

/** «آذر ۱۴۰۵». */
export const monthTitle = (month: JalaliMonth) => `${monthName(month)} ${toPersianDigits(String(month.year))}`;

/** As it stands in a page's address: «1405-09». */
export const writeMonth = ({ year, month }: JalaliMonth) => `${year}-${String(month).padStart(2, '0')}`;

/** The month of an address, or null for anything else. */
export function readMonth(text: string | null): JalaliMonth | null {
  const match = /^(1[34]\d{2})-(0[1-9]|1[0-2])$/.exec(text ?? '');
  return match ? { year: Number(match[1]), month: Number(match[2]) } : null;
}
