import type { RialAmount } from '@yalfan/shared/format/money';
import { Money } from '@yalfan/shared/ui/Money';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { t } from '../../shared/i18n/fa';
import { isBelowZero } from './money';

/** What is in an account; one below zero says so in words too, since a minus alone is easily missed. */
export function AccountBalance({ amount, large, hero }: { amount: RialAmount; large?: boolean; hero?: boolean }) {
  return (
    <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
      <Money amount={amount} large={large} hero={hero} />
      {isBelowZero(amount) && <StatusBadge tone="warning">{t('moneyAccounts.belowZero')}</StatusBadge>}
    </span>
  );
}
