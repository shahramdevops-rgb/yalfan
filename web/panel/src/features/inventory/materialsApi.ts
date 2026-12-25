import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';

export type Material = components['schemas']['MaterialDetails'];

/** What a material's page saves together: it changes one and sends the rest as it is. */
export type MaterialFields = Pick<Material, 'name' | 'unit' | 'lowLevel'>;

const at = (id: string) => ({ params: { path: { id } } });

/** What the workshop buys and uses up (task 6.1, ADR 0004). */
export const materialsApi = {
  search: (search: string, withInactive: boolean, page: number) =>
    unwrap(
      api.GET('/panel/inventory/materials', {
        params: { query: { search: search || undefined, isActive: withInactive ? undefined : true, page } },
      }),
    ),
  get: (id: string) => unwrap(api.GET('/panel/inventory/materials/{id}', at(id))),
  create: (fields: MaterialFields) => unwrap(api.POST('/panel/inventory/materials', { body: fields })),
  update: (id: string, { name, unit, lowLevel }: MaterialFields) =>
    unwrap(api.PUT('/panel/inventory/materials/{id}', { ...at(id), body: { name, unit, lowLevel } })),
  setActive: (id: string, isActive: boolean) =>
    unwrap(
      isActive
        ? api.POST('/panel/inventory/materials/{id}/activate', at(id))
        : api.POST('/panel/inventory/materials/{id}/deactivate', at(id)),
    ),
};

/** Every page of the list lives under this key, so one change refreshes them all. */
export const materialSearchesKey = ['materials', 'search'] as const;
export const materialSearchKey = (search: string, withInactive: boolean, page: number) =>
  [...materialSearchesKey, search, withInactive, page] as const;
export const materialKey = (id: string) => ['materials', 'one', id] as const;
