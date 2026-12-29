import { unwrap } from '@yalfan/shared/api/request';
import { api } from '../../shared/api/client';
import { daysOfMonth, monthBefore, writeMonth, type JalaliMonth } from '../../shared/format/jalaliMonth';

const of = (month: JalaliMonth) =>
  unwrap(api.GET('/panel/reports/spending', { params: { query: daysOfMonth(month) } }));

/**
 * What a month cost and what the one before it did (task 7.3b, ADR 0096), for the owner and the manager alone, as the
 * accounts are. The API is asked by the days, a month being the panel's own calendar.
 */
export const spendingApi = {
  read: async (month: JalaliMonth) => {
    const [spending, before] = await Promise.all([of(month), of(monthBefore(month))]);
    return { spending, before };
  },
};

export const spendingKey = (month: JalaliMonth) => ['money', 'spending', writeMonth(month)] as const;
