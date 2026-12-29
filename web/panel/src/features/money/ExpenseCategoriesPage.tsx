import { useQuery, useQueryClient } from '@tanstack/react-query';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Card } from '@yalfan/shared/ui/Card';
import { NotFoundPage } from '../../app/NotFoundPage';
import { upsert } from '../../shared/api/listCache';
import { attempt } from '../../shared/api/refusal';
import { errorMessage, t } from '../../shared/i18n/fa';
import { AddNameForm } from '../../shared/ui/AddNameForm';
import { InlineName } from '../../shared/ui/InlineName';
import { NameList } from '../../shared/ui/NameList';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { useSession } from '../auth/useSession';
import { categoryNameMaxLength, inOrder, type ExpenseCategory } from './categories';
import { expenseCategoriesApi, expenseCategoriesKey } from './categoriesApi';
import { maySeeMoney } from './money';
import { MoneyHeader } from './MoneyHeader';
import { readReminderDay } from './reminders';

/**
 * «دسته‌های خرج» (task 7.3, ADR 0096): what the workshop's money goes on, picked with one press when it goes out. The
 * list is the workshop's own: a new one is typed, a name is changed where it stands, and one no longer used is switched
 * off. One that comes every month, the rent, has its day under its name (task 7.3c). Only the owner and the manager see
 * it, as they alone see the accounts; the API refuses everyone else as well.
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
        <>
          <p className="text-sm text-muted">{t('expenses.reminderAbout')}</p>
          <NameList
            items={inOrder(list.data)}
            maxLength={categoryNameMaxLength}
            onRename={(id, name) => attempt(() => expenseCategoriesApi.rename(id, name), put, 'name')}
            onSetActive={(id, isActive) => attempt(() => expenseCategoriesApi.setActive(id, isActive), put)}
            emptyText={t('expenses.empty')}
            renderDetail={(category) =>
              category.kind !== 'expense' ? (
                <p className="text-sm text-muted">{t(`expenses.about.${category.kind}`)}</p>
              ) : (
                category.isActive && (
                  <Reminder
                    category={category}
                    onSave={(day) => attempt(() => expenseCategoriesApi.remindFrom(category.id, day), put, 'day')}
                  />
                )
              )
            }
          />
        </>
      )}
    </div>
  );
}

interface ReminderProps {
  category: ExpenseCategory;
  /** Answers the message to show when the API refuses, or nothing. */
  onSave: (day: number | null) => Promise<string | undefined>;
}

/**
 * From which day of the month an expense of every month is reminded of (task 7.3c), typed where it stands and emptied to
 * take it off, as a material's low level is. One switched off has none to show: nothing is recorded on it.
 */
function Reminder({ category: { name, reminderDay }, onSave }: ReminderProps) {
  const label = t('expenses.reminder', { name });
  const day = reminderDay === null ? '' : toPersianDigits(String(reminderDay));
  return (
    <div role="group" aria-label={label} className="flex min-h-8 min-w-0 items-center">
      <InlineName
        small
        allowEmpty
        inputMode="numeric"
        maxLength={2}
        value={day}
        display={t('expenses.reminderFrom', { day })}
        label={label}
        placeholder={t('expenses.reminderEmpty')}
        hint={t('expenses.reminderHint')}
        onSave={(typed) => {
          const read = readReminderDay(typed);
          return read === undefined
            ? Promise.resolve(errorMessage('expense_category.reminder_day_out_of_range'))
            : onSave(read);
        }}
      />
    </div>
  );
}
