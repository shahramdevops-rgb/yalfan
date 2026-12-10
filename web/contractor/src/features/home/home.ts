import { sideOf } from '@yalfan/shared/format/balance';
import { formatDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import type { RialAmount } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import type { OwnWorkOrder } from './homeApi';

/**
 * The work still with him: every work order of which pieces are still out with him, the soonest
 * due first, so what he must bring back first is read first; a late one is then on top by itself.
 * Two due the same day go in the order they were given.
 */
export function workWithHim(workOrders: readonly OwnWorkOrder[]): OwnWorkOrder[] {
  return workOrders
    .filter((workOrder) => workOrder.outstanding > 0)
    .sort((a, b) => a.dueOn.localeCompare(b.dueOn) || a.number - b.number);
}

/** Whose his balance is, said to him: what he is owed, what he owes, or nothing either way. */
export function balanceTitle(balance: RialAmount): string {
  switch (sideOf(balance)) {
    case 'owed':
      return t('home.owed');
    case 'owes':
      return t('home.owes');
    case 'even':
      return t('home.even');
  }
}

const digits = (value: number) => toPersianDigits(String(value));

/** What a work order sews: «دسته، ۱۴ · کولهٔ مدرسه», as the panel names a job. */
export function jobOf(workOrder: OwnWorkOrder): string {
  const model = t('home.model', { number: digits(workOrder.modelNumber), name: workOrder.modelName });
  return t('home.job', { part: workOrder.part, model });
}

/** How much of it is still with him, and of that how much is back with him for rework. */
export function outLine(workOrder: OwnWorkOrder): string {
  const counts = { out: digits(workOrder.outstanding), quantity: digits(workOrder.quantity) };
  return workOrder.reworkOutstanding > 0
    ? t('home.outRework', { ...counts, rework: digits(workOrder.reworkOutstanding) })
    : t('home.out', counts);
}

/** The day it is to come back: «برگشت تا ۲۵ آذر ۱۴۰۵». */
export const returnLine = (workOrder: OwnWorkOrder) => t('home.returnOn', { date: formatDay(workOrder.dueOn) });
