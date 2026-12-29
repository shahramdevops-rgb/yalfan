import type { ReactNode } from 'react';
import { t } from '../../shared/i18n/fa';
import { PageHeader } from '../../shared/ui/PageHeader';
import { TabLinks } from '../../shared/ui/TabLinks';
import { expenseCategoriesAddress } from './categories';
import { moneyAddress } from './money';

/** The top of «بانک و صندوق» and its two tabs: the accounts, and what their money goes on (task 7.3, ADR 0096). */
export function MoneyHeader({ actions }: { actions?: ReactNode }) {
  return (
    <>
      <PageHeader title={t('moneyAccounts.title')} hint={t('moneyAccounts.hint')} actions={actions} />
      <TabLinks
        label={t('moneyAccounts.title')}
        tabs={[
          { to: moneyAddress, label: t('moneyAccounts.tab') },
          { to: expenseCategoriesAddress, label: t('expenses.tab') },
        ]}
      />
    </>
  );
}
