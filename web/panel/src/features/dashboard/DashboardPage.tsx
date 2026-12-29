import { useSession } from '../auth/useSession';
import { t } from '../../shared/i18n/fa';
import { PageHeader } from '../../shared/ui/PageHeader';
import { maySeeMoney } from '../money/money';
import { LateWorkCard } from './LateWorkCard';
import { LowMaterialsCard } from './LowMaterialsCard';
import { UnrecordedCard } from './UnrecordedCard';

/**
 * The page the panel opens at. It grows a card per thing the manager must be told without looking for
 * it: first the late work orders (task 2.11b, ADR 0043 point 8), then what is running out in the storeroom
 * (6.2b, ADR 0004 point 27), and for the owner and the manager the expenses of every month not recorded yet (7.3c, ADR 0096);
 * the owner's figures come with 9.3.
 */
export function DashboardPage() {
  const session = useSession();
  const user = session.status === 'signedIn' ? session.user : null;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title={t('nav.dashboard')}
        hint={user === null ? undefined : t('dashboard.greeting', { name: user.fullName })}
      />
      <LateWorkCard />
      <LowMaterialsCard />
      {maySeeMoney(user?.role) && <UnrecordedCard />}
    </div>
  );
}
