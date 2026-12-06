import { useSession } from '../auth/useSession';
import { t } from '../../shared/i18n/fa';
import { PageHeader } from '../../shared/ui/PageHeader';
import { LateWorkCard } from './LateWorkCard';

/**
 * The page the panel opens at. It grows a card per thing the manager must be told without looking for
 * it: first the late work orders (task 2.11b, ADR 0043 point 8); the owner's figures come with 9.3.
 */
export function DashboardPage() {
  const session = useSession();
  const name = session.status === 'signedIn' ? session.user.fullName : null;

  return (
    <div className="flex flex-col gap-6">
      <PageHeader title={t('nav.dashboard')} hint={name === null ? undefined : t('dashboard.greeting', { name })} />
      <LateWorkCard />
    </div>
  );
}
