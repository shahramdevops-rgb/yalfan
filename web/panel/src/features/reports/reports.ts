// What the reports' screens work out (task 2.11b, ADR 0043), kept apart from the components so it is
// tested without a browser. The API adds up every figure, the days late included; the page only takes
// the quality's shares and says whose a balance is.
import { toPersianDigits } from '@yalfan/shared/format/digits';
import type { RialAmount } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import { magnitude, sideOf } from '@yalfan/shared/format/balance';
import type { WorkOrderOut } from './reportsApi';

/** The three tabs, each in the address (ADR 0043 point 8): the work out first, read every day. */
export const reportTabs = ['work-out', 'balances', 'quality'] as const;
export type ReportTab = (typeof reportTabs)[number];

export const isReportTab = (value: string | undefined): value is ReportTab => reportTabs.includes(value as ReportTab);

export const reportAddress = (tab: ReportTab) => `/reports/${tab}`;

/**
 * The work orders past their due day with pieces still out. The API lists them first, the most days late
 * at the top, and works the days out on its own clock, so the page and an order's progress never differ
 * on what is late (ADR 0043 point 5).
 */
export const lateOnly = (rows: readonly WorkOrderOut[]) => rows.filter((row) => row.daysLate > 0);

/** The sentence over the work out: how many of the work orders out are late. */
export function workOutSummary(rows: readonly WorkOrderOut[]): string {
  const count = toPersianDigits(String(rows.length));
  const late = lateOnly(rows).length;
  return late === 0
    ? t('reports.workOut.noneLate', { count })
    : t('reports.workOut.summary', { late: toPersianDigits(String(late)), count });
}

/**
 * A count's share of the pieces finished, the base the API gives (ADR 0043 point 2), in whole percent
 * rounded down, so a share never reads more than it is and 100% means every piece; a count above none
 * that rounds to nothing is «کمتر از ۱٪», because «۰٪» beside a rejected piece reads as none. Rework may
 * pass 100%: a piece sent back twice is counted twice. Null when nothing is finished yet, which has no
 * share. Worked out in whole numbers, never floating-point ones.
 */
export function shareText(count: number, finished: number): string | null {
  if (finished <= 0) {
    return null;
  }

  const percent = (BigInt(count) * 100n) / BigInt(finished);
  if (percent === 0n && count > 0) {
    return t('reports.underOnePercent');
  }

  return t('reports.percent', { value: toPersianDigits(percent.toString()) });
}

/**
 * A balance in the column of whose it is, as a positive amount: what the workshop owes him, or what he
 * owes it. Never with a minus (ADR 0039 point 20), and the two columns add up apart, never netted
 * (ADR 0043 point 4).
 */
export function balanceSides(balance: RialAmount): { owed: RialAmount | null; owes: RialAmount | null } {
  switch (sideOf(balance)) {
    case 'owed':
      return { owed: balance, owes: null };
    case 'owes':
      return { owed: null, owes: magnitude(balance) };
    case 'even':
      return { owed: null, owes: null };
  }
}
