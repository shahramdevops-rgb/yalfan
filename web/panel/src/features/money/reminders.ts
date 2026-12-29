// The expenses that come every month and were not recorded (task 7.3c, ADR 0096): from which day of a month each is asked
// for, and which month it is asked of, kept apart from the components so it is tested without a browser. The program only
// says so and records nothing, since the money may not have gone.
import { digitsOnly, toLatinDigits } from '@yalfan/shared/format/digits';
import { daysInJalaliMonth, fromJalali } from '@yalfan/shared/format/jalali';
import { compareMonths, monthBefore, monthOf, type JalaliMonth } from '../../shared/format/jalaliMonth';
import { byPersianName } from '../../shared/format/persianOrder';
import type { ExpenseCategory } from './categories';
import type { Spending } from './spending';

/** An expense that was to be recorded from the day `due` on, and is not. */
export interface Unrecorded {
  id: string;
  name: string;
  due: string;
}

/** What a month cost, the one before it, and the list of what money goes on. */
export interface MonthRead {
  spending: Spending;
  before: Spending;
  categories: readonly ExpenseCategory[];
}

export const isReminded = ({ isActive, reminderDay }: ExpenseCategory) => isActive && reminderDay !== null;

/** The day of the month it is asked from: the last one, in a month that has no such day. */
const dayIn = ({ year, month }: JalaliMonth, day: number) =>
  fromJalali({ year, month, day: Math.min(day, daysInJalaliMonth(year, month)) })!;

/**
 * Since when it is to be recorded in this month, or null where nothing is asked: its day has not come, or the month is
 * before the one the reminder was written in, or its day was before the workshop had an account to write it in.
 */
function dueIn(month: JalaliMonth, category: ExpenseCategory, accountsSince: string | null, today: string) {
  const { reminderDay, remindedSince } = category;
  if (!isReminded(category) || remindedSince === null || accountsSince === null) {
    return null;
  }

  const due = dayIn(month, reminderDay!);
  return due <= today && due >= accountsSince && compareMonths(month, monthOf(remindedSince)) >= 0 ? due : null;
}

const isRecorded = ({ categories }: Spending, { id }: ExpenseCategory) => categories.some((each) => each.id === id);

/** The longest waiting first, those of one day in the order of the alphabet. */
const inOrder = (all: readonly Unrecorded[]) => byPersianName(all).sort((a, b) => a.due.localeCompare(b.due));

/** What came due in a month and is not in it: the month's sum has none of it. */
export const unrecordedIn = (
  month: JalaliMonth,
  spending: Spending,
  categories: readonly ExpenseCategory[],
  today: string,
): Unrecorded[] =>
  inOrder(
    categories.flatMap((category) => {
      const due = dueIn(month, category, spending.recordedSince, today);
      return due !== null && !isRecorded(spending, category) ? [{ id: category.id, name: category.name, due }] : [];
    }),
  );

/**
 * What is still to be recorded today: of each expense the last month whose day came. One of the end of a month is so asked
 * for after the month has ended too, until its day comes again; and one recorded late, in the month after, is recorded.
 */
export function unrecordedNow({ spending, before, categories }: MonthRead, today: string): Unrecorded[] {
  const month = monthOf(today);
  const dayToCome = categories.filter((each) => isReminded(each) && dayIn(month, each.reminderDay!) > today);
  return inOrder([
    ...unrecordedIn(month, spending, categories, today),
    ...unrecordedIn(monthBefore(month), before, dayToCome, today).filter(
      ({ id }) => !spending.categories.some((each) => each.id === id),
    ),
  ]);
}

/** A typed day as the API takes it: null for an emptied box, and undefined for what is no number. */
export function readReminderDay(typed: string): number | null | undefined {
  const text = toLatinDigits(typed).trim();
  if (text === '') {
    return null;
  }

  return digitsOnly(text) === text ? Number(text) : undefined;
}
