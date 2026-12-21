import { unwrap } from '@yalfan/shared/api/request';
import { api } from '../../shared/api/client';
import type { components } from '../../shared/api/schema';
import type { Pattern } from './photos';

export type Photo = components['schemas']['PhotoDetails'];

const at = (id: string) => ({ params: { path: { id } } });

/**
 * A model's photos (ADR 0067), of each fabric and colour in its own order. Every change answers all
 * of them, so the page shows exactly what was saved.
 */
export const photosApi = {
  list: (id: string) => unwrap(api.GET('/panel/catalog/products/{id}/photos', at(id))),
  /** The file is the request's whole body, as it is on the disk; the API makes the sizes. */
  add: (id: string, { fabricId, colourId }: Pattern, file: File) =>
    unwrap(
      api.POST('/panel/catalog/products/{id}/photos', {
        params: { path: { id }, query: { fabricId, colourId } },
        headers: { 'Content-Type': 'application/octet-stream' },
        // The contract calls a file a string; it is sent as it is, never read into one.
        body: file as unknown as string,
        bodySerializer: (body) => body,
      }),
    ),
  /** The photos of one fabric and colour, all of them, in their new order. */
  reorder: (id: string, { fabricId, colourId }: Pattern, photoIds: string[]) =>
    unwrap(api.PUT('/panel/catalog/products/{id}/photos/order', { ...at(id), body: { fabricId, colourId, photoIds } })),
  remove: (id: string, photoId: string) =>
    unwrap(api.DELETE('/panel/catalog/products/{id}/photos/{photoId}', { params: { path: { id, photoId } } })),
};

export const photosKey = (id: string) => ['catalog', 'photos', id] as const;
