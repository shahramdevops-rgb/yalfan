import { magnitude, sideOf } from '@yalfan/shared/format/balance';
import type { RialAmount } from '@yalfan/shared/format/money';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { t } from '../../shared/i18n/fa';
import { balanceTitle } from '../home/home';

/**
 * His balance as his statement ends it, with no minus: the words over it say whose it is (ADR 0039),
 * and a debt says how it is paid back. The same on his home and at the top of his account.
 */
export function Balance({ balance, titleId }: { balance: RialAmount; titleId: string }) {
  return (
    <>
      <h2 id={titleId} className="font-medium text-body">
        {balanceTitle(balance)}
      </h2>
      <Money amount={magnitude(balance)} hero />
      {sideOf(balance) === 'owes' && <Notice tone="warning">{t('home.debtNote')}</Notice>}
    </>
  );
}
