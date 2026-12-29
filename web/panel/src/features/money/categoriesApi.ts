import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';

const at = (id: string) => ({ params: { path: { id } } });

/** What money that went out was for (task 7.3, ADR 0096), for the owner and the manager alone, as the accounts are. */
export const expenseCategoriesApi = {
  list: () => unwrap(api.GET('/panel/expense-categories')),
  create: (name: string) => unwrap(api.POST('/panel/expense-categories', { body: { name } })),
  rename: (id: string, name: string) =>
    unwrap(api.PUT('/panel/expense-categories/{id}', { ...at(id), body: { name } })),
  /** From which day of each month it is reminded of while nothing is recorded; null takes the reminder off (7.3c). */
  remindFrom: (id: string, day: number | null) =>
    unwrap(api.PUT('/panel/expense-categories/{id}/reminder', { ...at(id), body: { day } })),
  setActive: (id: string, isActive: boolean) =>
    unwrap(
      isActive
        ? api.POST('/panel/expense-categories/{id}/activate', at(id))
        : api.POST('/panel/expense-categories/{id}/deactivate', at(id)),
    ),
};

export const expenseCategoriesKey = ['money', 'categories'] as const;
