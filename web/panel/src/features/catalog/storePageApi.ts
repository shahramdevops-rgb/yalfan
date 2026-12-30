import { unwrap } from '@yalfan/shared/api/request';
import { api } from '../../shared/api/client';
import type { components } from '../../shared/api/schema';
import { asFile } from './patternsApi';

export type StorePageDetails = components['schemas']['StorePageDetails'];
export type StorePageGroup = components['schemas']['StorePageGroup'];
export type StoreNotesDetails = components['schemas']['StoreNotesDetails'];
/** What the post costs a buyer, in Rial, and from what purchase on it is free (ADR 0100). */
export type PostChargeDetails = components['schemas']['PostChargeDetails'];
/** One of the workshop's texts on every bag's page, by the API's name for it. */
export type StoreNoteKind = keyof StoreNotesDetails;
/** What is typed over one: each language's text, '' to take it off, or null to leave it as it is. */
export type TypedNote = components['schemas']['WriteStoreNoteRequest'];

/** A place of the store's first page that takes a photo: one of its own, or a group's by its id. */
export type StorePlace = { place: 'top' | 'cutting' | 'sewing' | 'checking' } | { place: 'group'; categoryId: string };

/**
 * The workshop's own photos on the store's first page (task 11.4h, ADR 0087), one to a place, and its texts on every
 * bag's page, with what the post costs. Every change answers all of it, so the page shows exactly what was saved.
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
  /** A text of every bag's page (task 11.5e, ADR 0095); a language sent as null keeps what it has. */
  write: (note: StoreNoteKind, body: TypedNote) =>
    unwrap(api.PUT('/panel/store-page/notes/{note}', { params: { path: { note } }, body })),
  /** Refused when another has changed them since the revision this page was showing (task 12.2, ADR 0100). */
  setPost: (body: PostChargeDetails) => unwrap(api.PUT('/panel/store-page/post', { body })),
};

export const storePageKey = ['catalog', 'store-page'] as const;
