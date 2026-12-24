import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';
import type { Measures } from './measures';
import type { Language } from './translations';

export type ProductDetails = components['schemas']['ProductDetails'];
export type ProductListItem = components['schemas']['ProductListItem'];
export type ProductPage = components['schemas']['PagedListOfProductListItem'];

/** What the model's page saves together: it edits one and sends the other two as they are. */
export interface ProductProfile {
  name: string;
  description: string | null;
  categoryId: string | null;
}

export interface NewProduct extends ProductProfile {
  sizes: string[];
}

const at = (id: string) => ({ params: { path: { id } } });

/**
 * The models (ADR 0016, ADR 0023, ADR 0082). Every change on a model's page answers the whole model, so
 * the page shows exactly what was saved.
 */
export const productsApi = {
  search: (search: string, page: number) =>
    unwrap(api.GET('/panel/catalog/products', { params: { query: { search: search || undefined, page } } })),
  /** The models in use only, filtered before the paging: what a new order may be for (ADR 0034). */
  searchInUse: (search: string) =>
    unwrap(api.GET('/panel/catalog/products', { params: { query: { search: search || undefined, isActive: true } } })),
  get: (id: string) => unwrap(api.GET('/panel/catalog/products/{id}', at(id))),
  create: (product: NewProduct) => unwrap(api.POST('/panel/catalog/products', { body: product })),
  update: (id: string, profile: ProductProfile) =>
    unwrap(api.PUT('/panel/catalog/products/{id}', { ...at(id), body: profile })),
  setActive: (id: string, isActive: boolean) =>
    unwrap(
      isActive
        ? api.POST('/panel/catalog/products/{id}/activate', at(id))
        : api.POST('/panel/catalog/products/{id}/deactivate', at(id)),
    ),
  /** Whether the store shows it (ADR 0060). */
  setInStore: (id: string, isInStore: boolean) =>
    unwrap(
      isInStore
        ? api.POST('/panel/catalog/products/{id}/show-in-store', at(id))
        : api.POST('/panel/catalog/products/{id}/hide-from-store', at(id)),
    ),
  /**
   * What the store sells it for, in Rial, or null for no price; with the price the page was showing, so a
   * price someone else has just changed is never written over unseen (ADR 0079).
   */
  setPrice: (id: string, amount: number | null, shown: number | null) =>
    unwrap(api.PUT('/panel/catalog/products/{id}/price', { ...at(id), body: { amount, shown } })),
  /** How large a bag is, of one of the model's sizes or, when it has none, of the model itself (ADR 0081). */
  setMeasures: (id: string, sizeId: string | null, measures: Measures) =>
    unwrap(
      sizeId === null
        ? api.PUT('/panel/catalog/products/{id}/measures', { ...at(id), body: measures })
        : api.PUT('/panel/catalog/products/{id}/sizes/{sizeId}/measures', {
            params: { path: { id, sizeId } },
            body: measures,
          }),
    ),
  /** Its texts on the store's pages in the language, each empty for none (ADR 0084). */
  translate: (id: string, locale: Language, texts: components['schemas']['TranslateProductRequest']) =>
    unwrap(
      api.PUT('/panel/catalog/products/{id}/translations/{locale}', { params: { path: { id, locale } }, body: texts }),
    ),
  /** What sizes are already called in the language, on any model. */
  sizeOffers: (locale: Language) =>
    unwrap(api.GET('/panel/catalog/size-translations/{locale}', { params: { path: { locale } } })),
  addSize: (id: string, name: string) =>
    unwrap(api.POST('/panel/catalog/products/{id}/sizes', { ...at(id), body: { name } })),
  renameSize: (id: string, sizeId: string, name: string) =>
    unwrap(
      api.PUT('/panel/catalog/products/{id}/sizes/{sizeId}', { params: { path: { id, sizeId } }, body: { name } }),
    ),
  /** The whole list in its new order; the API refuses one made from an old copy. */
  reorderSizes: (id: string, sizeIds: string[]) =>
    unwrap(api.PUT('/panel/catalog/products/{id}/sizes/order', { ...at(id), body: { sizeIds } })),
};

/** Every search page lives under this key, so one change refreshes them all. */
export const productSearchesKey = ['catalog', 'products'] as const;
export const productSearchKey = (search: string, page: number) => [...productSearchesKey, search, page] as const;
export const productInUseSearchKey = (search: string) => [...productSearchesKey, 'in-use', search] as const;
export const productKey = (id: string) => ['catalog', 'product', id] as const;
export const sizeOffersKey = (locale: Language) => ['catalog', 'size-translations', locale] as const;

/**
 * Saving one part of the profile, built from the model as the last change left it: the page sends
 * it through its queue of writes, which hands it that model (ADR 0025).
 */
export const profileChange =
  (change: Partial<ProductProfile>) =>
  (current: ProductDetails): Promise<ProductDetails> =>
    productsApi.update(current.id, profileOf(current, change));

/** The profile as it is now, with one part changed: the page saves one field at a time. */
export const profileOf = (product: ProductDetails, change: Partial<ProductProfile>): ProductProfile => ({
  name: product.name,
  description: product.description ?? null,
  categoryId: product.category?.id ?? null,
  ...change,
});
