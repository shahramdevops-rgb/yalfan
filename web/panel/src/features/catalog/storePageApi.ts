import { unwrap } from '@yalfan/shared/api/request';
import { api } from '../../shared/api/client';
import type { components } from '../../shared/api/schema';
import { asFile } from './patternsApi';

export type StorePageDetails = components['schemas']['StorePageDetails'];
export type StorePageGroup = components['schemas']['StorePageGroup'];

/** A place of the store's first page that takes a photo: one of its own, or a group's by its id. */
export type StorePlace = { place: 'top' | 'cutting' | 'sewing' | 'checking' } | { place: 'group'; categoryId: string };

/**
 * The workshop's own photos on the store's first page (task 11.4h, ADR 0087), one to a place. Every change
 * answers all the places, so the page shows exactly what was saved.
 */
export const storePageApi = {
  read: () => unwrap(api.GET('/panel/store-page')),
  /** Instead of `replaces`, the photo the page shows there, or in an empty place: refused if another is there by now. */
  put: (at: StorePlace, replaces: string | undefined, file: File) =>
    unwrap(
      api.PUT('/panel/store-page/photos/{place}', {
        params: {
          path: { place: at.place },
          query: { categoryId: at.place === 'group' ? at.categoryId : undefined, replaces },
        },
        ...asFile(file),
      }),
    ),
  remove: (photoId: string) =>
    unwrap(api.DELETE('/panel/store-page/photos/{photoId}', { params: { path: { photoId } } })),
};

export const storePageKey = ['catalog', 'store-page'] as const;
