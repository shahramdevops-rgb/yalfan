import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Card } from '@yalfan/shared/ui/Card';
import { NotFoundPage } from '../../app/NotFoundPage';
import { upsert } from '../../shared/api/listCache';
import { attempt } from '../../shared/api/refusal';
import { t } from '../../shared/i18n/fa';
import { AddNameForm } from '../../shared/ui/AddNameForm';
import { NameList } from '../../shared/ui/NameList';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { useSession } from '../auth/useSession';
import { categoryNameMaxLength, inOrder, type ExpenseCategory } from './categories';
import { expenseCategoriesApi, expenseCategoriesKey } from './categoriesApi';
import { maySeeMoney } from './money';
import { MoneyHeader } from './MoneyHeader';

/**
 * «دسته‌های خرج» (task 7.3, ADR 0096): what the workshop's money goes on, picked with one press when it goes out. The
 * list is the workshop's own: a new one is typed, a name is changed where it stands, and one no longer used is switched
 * off. Only the owner and the manager see it, as they alone see the accounts; the API refuses everyone else as well.
 */
export function ExpenseCategoriesPage() {
  const session = useSession();
  if (!maySeeMoney(session.status === 'signedIn' ? session.user.role : undefined)) {
    return <NotFoundPage />;
  }

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <MoneyHeader />
      <Card>
        <Categories />
      </Card>
    </div>
  );
}

function Categories() {
  const queryClient = useQueryClient();
  const list = useQuery({ queryKey: expenseCategoriesKey, queryFn: expenseCategoriesApi.list });

  const put = (category: ExpenseCategory) =>
    queryClient.setQueryData<ExpenseCategory[]>(expenseCategoriesKey, (all) => upsert(all, category));

  return (
    <div className="flex flex-col gap-6">
      <AddNameForm
        label={t('expenses.add')}
        hint={t('expenses.hint')}
        maxLength={categoryNameMaxLength}
        onAdd={(name) => attempt(() => expenseCategoriesApi.create(name), put, 'name')}
      />

      {list.isPending && <ListSkeleton />}
      {list.isError && <LoadError error={list.error} onRetry={() => void list.refetch()} />}
      {list.data && (
        <NameList
          items={inOrder(list.data)}
          maxLength={categoryNameMaxLength}
          onRename={(id, name) => attempt(() => expenseCategoriesApi.rename(id, name), put, 'name')}
          onSetActive={(id, isActive) => attempt(() => expenseCategoriesApi.setActive(id, isActive), put)}
          emptyText={t('expenses.empty')}
          renderDetail={({ kind }) =>
            kind !== 'expense' && <p className="text-sm text-muted">{t(`expenses.about.${kind}`)}</p>
          }
        />
      )}
    </div>
  );
}
