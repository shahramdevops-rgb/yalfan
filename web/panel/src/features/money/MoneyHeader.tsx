import type { ReactNode } from 'react';
import { t } from '../../shared/i18n/fa';
import { PageHeader } from '../../shared/ui/PageHeader';
import { TabLinks } from '../../shared/ui/TabLinks';
import { expenseCategoriesAddress } from './categories';
import { moneyAddress } from './money';
import { spendingAddress } from './spending';

/**
 * The top of «بانک و صندوق» and its tabs: the accounts, what each month cost (task 7.3b), and the list of what their
 * money goes on (task 7.3, ADR 0096), which is opened least.
 */
export function MoneyHeader({ actions }: { actions?: ReactNode }) {
  return (
    <>
      <PageHeader title={t('moneyAccounts.title')} hint={t('moneyAccounts.hint')} actions={actions} />
      <TabLinks
        label={t('moneyAccounts.title')}
        tabs={[
          { to: moneyAddress, label: t('moneyAccounts.tab') },
          { to: spendingAddress, label: t('spending.tab') },
          { to: expenseCategoriesAddress, label: t('expenses.tab') },
        ]}
      />
    </>
  );
}
