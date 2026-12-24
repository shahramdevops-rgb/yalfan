import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';
import type { Language } from './translations';

export type CatalogListItem = components['schemas']['CatalogListItem'];

/** The three lists: the fabrics and the prints of the store's bags (ADR 0070, ADR 0085), and the models' categories. */
export const catalogKinds = ['fabrics', 'prints', 'categories'] as const;
export type CatalogKind = (typeof catalogKinds)[number];

export const isCatalogKind = (value: string | undefined): value is CatalogKind =>
  catalogKinds.includes(value as CatalogKind);

interface ListEndpoints {
  list: () => Promise<CatalogListItem[]>;
  create: (name: string) => Promise<CatalogListItem>;
  rename: (id: string, name: string) => Promise<CatalogListItem>;
  setActive: (id: string, isActive: boolean) => Promise<CatalogListItem>;
  /** Its name on the store's pages in the language, empty for none (ADR 0084). */
  translate: (id: string, locale: Language, name: string) => Promise<CatalogListItem>;
}

const at = (id: string) => ({ params: { path: { id } } });

// Written out per list rather than built from the kind, so every call keeps its own type from
// the contract; the three have the same shape today, but nothing forces them to stay alike.
export const catalogLists: Record<CatalogKind, ListEndpoints> = {
  fabrics: {
    list: () => unwrap(api.GET('/panel/catalog/fabrics')),
    create: (name) => unwrap(api.POST('/panel/catalog/fabrics', { body: { name } })),
    rename: (id, name) => unwrap(api.PUT('/panel/catalog/fabrics/{id}', { ...at(id), body: { name } })),
    setActive: (id, isActive) =>
      unwrap(
        isActive
          ? api.POST('/panel/catalog/fabrics/{id}/activate', at(id))
          : api.POST('/panel/catalog/fabrics/{id}/deactivate', at(id)),
      ),
    translate: (id, locale, name) =>
      unwrap(
        api.PUT('/panel/catalog/fabrics/{id}/translations/{locale}', {
          params: { path: { id, locale } },
          body: { name },
        }),
      ),
  },
  prints: {
    list: () => unwrap(api.GET('/panel/catalog/prints')),
    create: (name) => unwrap(api.POST('/panel/catalog/prints', { body: { name } })),
    rename: (id, name) => unwrap(api.PUT('/panel/catalog/prints/{id}', { ...at(id), body: { name } })),
    setActive: (id, isActive) =>
      unwrap(
        isActive
          ? api.POST('/panel/catalog/prints/{id}/activate', at(id))
          : api.POST('/panel/catalog/prints/{id}/deactivate', at(id)),
      ),
    translate: (id, locale, name) =>
      unwrap(
        api.PUT('/panel/catalog/prints/{id}/translations/{locale}', {
          params: { path: { id, locale } },
          body: { name },
        }),
      ),
  },
  categories: {
    list: () => unwrap(api.GET('/panel/catalog/categories')),
    create: (name) => unwrap(api.POST('/panel/catalog/categories', { body: { name } })),
    rename: (id, name) => unwrap(api.PUT('/panel/catalog/categories/{id}', { ...at(id), body: { name } })),
    setActive: (id, isActive) =>
      unwrap(
        isActive
          ? api.POST('/panel/catalog/categories/{id}/activate', at(id))
          : api.POST('/panel/catalog/categories/{id}/deactivate', at(id)),
      ),
    translate: (id, locale, name) =>
      unwrap(
        api.PUT('/panel/catalog/categories/{id}/translations/{locale}', {
          params: { path: { id, locale } },
          body: { name },
        }),
      ),
  },
};

export const catalogListKey = (kind: CatalogKind) => ['catalog', kind] as const;
