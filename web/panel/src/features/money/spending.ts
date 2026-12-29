// What each month cost, as the panel shows it (task 7.3b, ADR 0096): which month the address asks for, how a month that
// is not whole is named, and its rows beside the month before, kept apart from the components so it is tested without a
// browser. The API adds up every figure; nothing is summed here.
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { toJalali } from '@yalfan/shared/format/jalali';
import type { components } from '../../shared/api/schema';
import { compareMonths, monthName, monthOf, readMonth, type JalaliMonth } from '../../shared/format/jalaliMonth';
import { byPersianName } from '../../shared/format/persianOrder';
import { t } from '../../shared/i18n/fa';
import { moneyAddress } from './money';

export type Spending = components['schemas']['Spending'];

export const spendingAddress = `${moneyAddress}/spending`;

/** The month the address asks for; this one for none, for anything odd and for one still to come. */
export function monthAsked(asked: string | null, today: string): JalaliMonth {
  const current = monthOf(today);
  const month = readMonth(asked);
  return month && compareMonths(month, current) < 0 ? month : current;
}

/** Whether the workshop's accounts were added in the middle of this month, so what went out before that is not in it. */
export const beganIn = (month: JalaliMonth, since: string) =>
  compareMonths(month, monthOf(since)) === 0 && toJalali(since).day > 1;

/**
 * A month over its figures: «آذر»; «دی، تا امروز» while it goes on, and «آبان، از روز ۲۳» when the accounts were added in
 * the middle of it, or a month not whole would be read as one that cost less.
 */
export function monthCaption(month: JalaliMonth, today: string, since: string): string {
  const name = monthName(month);
  const goesOn = compareMonths(month, monthOf(today)) === 0;
  if (beganIn(month, since)) {
    const day = toPersianDigits(String(toJalali(since).day));
    return t(goesOn ? 'spending.monthFromToNow' : 'spending.monthFrom', { month: name, day });
  }

  return goesOn ? t('spending.monthToNow', { month: name }) : name;
}

/** What the money went on, in the month and in the one before it. */
export interface SpendingRow {
  key: string;
  name: string;
  amount: number;
  before: number;
}

type Amounts = { key: string; name: string; amount: number }[];

/** The contractors' payments are a line of their own; what was typed before the categories is named as its rows are. */
const spentIn = ({ contractors, categories, uncategorised }: Spending): Amounts =>
  [
    { key: 'contractors', name: t('spending.contractors'), amount: contractors },
    ...categories.filter(({ kind }) => kind !== 'personal').map(({ id, name, amount }) => ({ key: id, name, amount })),
    { key: 'uncategorised', name: t('moneyRows.out'), amount: uncategorised },
  ].filter(({ amount }) => amount !== 0);

const takenIn = ({ categories }: Spending): Amounts =>
  categories.filter(({ kind }) => kind === 'personal').map(({ id, name, amount }) => ({ key: id, name, amount }));

function beside(month: Amounts, before: Amounts): SpendingRow[] {
  const rows = new Map<string, SpendingRow>();
  for (const { key, name, amount } of month) {
    rows.set(key, { key, name, amount, before: 0 });
  }
  for (const { key, name, amount } of before) {
    rows.set(key, { key, name, amount: 0, ...rows.get(key), before: amount });
  }

  return byPersianName([...rows.values()]).sort((a, b) => b.amount - a.amount || b.before - a.before);
}

/** What the workshop spent, the most first, with what only the month before spent on after it. */
export const spendingRows = (month: Spending, before: Spending | null) =>
  beside(spentIn(month), before ? spentIn(before) : []);

/** What the owner took for himself, which is none of the sum; null when nothing was taken in either month. */
export const takenByOwner = (month: Spending, before: Spending | null): SpendingRow | null =>
  beside(takenIn(month), before ? takenIn(before) : [])[0] ?? null;
