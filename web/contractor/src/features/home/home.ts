import { sideOf } from '@yalfan/shared/format/balance';
import type { RialAmount } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';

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
