import { useQuery } from '@tanstack/react-query';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { useId } from 'react';
import { ownApi, ownKeys, type OwnWorkOrder } from '../../shared/api/own';
import { t } from '../../shared/i18n/fa';
import { AppLink, thumbLink } from '../../shared/ui/Links';
import { LoadError, Skeleton } from '../../shared/ui/QueryStates';
import { accountAddress } from '../account/account';
import { Balance } from '../account/Balance';
import { useSession } from '../auth/useSession';
import { InstallCard } from '../install/InstallCard';
import { workAddress, workWithHim } from '../work/work';
import { WorkOrderList } from '../work/WorkOrderItem';

/**
 * His home (10.4b, ADR 0049): what the workshop owes him, or he owes it, and the work still with
 * him. Two large parts and nothing to learn: a contractor with no training finds his balance. Above
 * them, on a phone, the offer to install the app until it is installed or put off (10.4g).
 */
export function HomePage() {
  const session = useSession();
  const name = session.status === 'signedIn' ? session.user.fullName : '';

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-2xl font-bold">{t('home.greeting', { name })}</h1>
      {/* The offer to install the app, on a phone until it is installed (10.4g, ADR 0053). */}
      <InstallCard />
      <BalanceCard />
      <WorkCard />
    </div>
  );
}

/**
 * His balance as his statement ends it, with no minus: the words say whose it is (ADR 0039); under it,
 * his account with every entry and his settlements' receipts (10.4e).
 */
function BalanceCard() {
  const titleId = useId();
  const account = useQuery({ queryKey: ownKeys.account, queryFn: ownApi.account });

  if (account.isPending || account.isError) {
    return (
      <Card gap={4}>
        {account.isPending ? <Skeleton /> : <LoadError error={account.error} onRetry={() => void account.refetch()} />}
      </Card>
    );
  }

  return (
    <Card labelledBy={titleId} gap={4}>
      <Balance balance={account.data.balance} titleId={titleId} />
      <AppLink to={accountAddress} className={thumbLink}>
        {t('home.account')}
      </AppLink>
    </Card>
  );
}

/**
 * The work orders of which pieces are still with him, the soonest due first, each opening its own
 * page; under them, every work order of his, the finished ones too (10.4c).
 */
function WorkCard() {
  const titleId = useId();
  const work = useQuery({ queryKey: ownKeys.work, queryFn: ownApi.work });

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('home.work')} hint={t('home.workHint')} />
      {work.isPending ? (
        <Skeleton rows={3} />
      ) : work.isError ? (
        <LoadError error={work.error} onRetry={() => void work.refetch()} />
      ) : (
        <WithHim workOrders={workWithHim(work.data.workOrders)} />
      )}
      <AppLink to={workAddress} className={thumbLink}>
        {t('home.allWork')}
      </AppLink>
    </Card>
  );
}

function WithHim({ workOrders }: { workOrders: OwnWorkOrder[] }) {
  return workOrders.length === 0 ? (
    <p className="text-body">{t('home.noWork')}</p>
  ) : (
    <WorkOrderList workOrders={workOrders} />
  );
}
