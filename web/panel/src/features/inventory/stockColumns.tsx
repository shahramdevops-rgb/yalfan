import { formatDay } from '@yalfan/shared/format/dates';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { t } from '../../shared/i18n/fa';
import type { Column } from '../../shared/ui/DataTable';
import { amountText } from './amounts';
import { isLow } from './stock';
import type { MaterialInStock } from './stockApi';

/**
 * A material in a list (tasks 6.1 and 6.2b): what there is of it, the day it was counted, since the number is only as
 * true as that count, and when to say it is running out. The storeroom's list and the home page's card show the same.
 */
export const stockColumns: Column<MaterialInStock>[] = [
  { header: t('list.columnName'), place: 'title', cell: (item) => item.name },
  {
    header: t('stock.onHand'),
    place: 'detail',
    cell: (item) =>
      item.onHand === null ? (
        <span className="text-muted">{t('stock.notCounted')}</span>
      ) : (
        <span className="font-medium text-ink">{amountText(item.onHand, item.unit)}</span>
      ),
  },
  {
    header: t('materials.columnCounted'),
    place: 'detail',
    cell: (item) => item.countedOn && formatDay(item.countedOn),
    cardCell: (item) => item.countedOn && t('stock.countedOn', { date: formatDay(item.countedOn) }),
  },
  {
    header: t('materials.lowLevel'),
    place: 'detail',
    cell: (item) => item.lowLevel !== null && t('materials.below', { amount: amountText(item.lowLevel, item.unit) }),
    cardCell: (item) =>
      item.lowLevel !== null && t('materials.warnsBelow', { amount: amountText(item.lowLevel, item.unit) }),
  },
];

/** The mark of one that is running out: for the whole list, not for the card where every one is. */
export const lowColumn: Column<MaterialInStock> = {
  header: t('materials.columnMark'),
  place: 'end',
  cell: (item) => item.isActive && isLow(item) && <StatusBadge tone="warning">{t('stock.low')}</StatusBadge>,
};
