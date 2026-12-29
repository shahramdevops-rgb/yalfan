import { unwrap } from '@yalfan/shared/api/request';
import { api } from '../../shared/api/client';
import type { components } from '../../shared/api/schema';
import type { ColourFamily } from './photos';

export type Pattern = components['schemas']['PatternDetails'];
export type Photo = components['schemas']['PhotoDetails'];

const at = (id: string) => ({ params: { path: { id } } });
const ofPattern = (id: string, patternId: string) => ({ params: { path: { id, patternId } } });

/** A file is the request's whole body, as it is on the disk; the API makes the sizes. */
export const asFile = (file: File) => ({
  headers: { 'Content-Type': 'application/octet-stream' },
  // The contract calls a file a string; it is sent as it is, never read into one.
  body: file as unknown as string,
  bodySerializer: (body: string) => body,
});

/**
 * A model's bags in the store, each made by its photos (task 11.4i, ADR 0067). Every change answers all of
 * them, so the page shows exactly what was saved.
 */
export const patternsApi = {
  list: (id: string) => unwrap(api.GET('/panel/catalog/products/{id}/patterns', at(id))),
  /** A new bag, made by this photo, its first. */
  create: (id: string, file: File) =>
    unwrap(api.POST('/panel/catalog/products/{id}/patterns', { ...at(id), ...asFile(file) })),
  add: (id: string, patternId: string, file: File) =>
    unwrap(
      api.POST('/panel/catalog/products/{id}/patterns/{patternId}/photos', {
        ...ofPattern(id, patternId),
        ...asFile(file),
      }),
    ),
  /** The photos of one bag, all of them, in their new order. */
  reorder: (id: string, patternId: string, photoIds: string[]) =>
    unwrap(
      api.PUT('/panel/catalog/products/{id}/patterns/{patternId}/photos/order', {
        ...ofPattern(id, patternId),
        body: { photoIds },
      }),
    ),
  /** What the bag is made of: a fabric of the list, or null for nothing said. */
  setFabric: (id: string, patternId: string, fabricId: string | null) =>
    unwrap(
      api.PUT('/panel/catalog/products/{id}/patterns/{patternId}/fabric', {
        ...ofPattern(id, patternId),
        body: { fabricId },
      }),
    ),
  /** What a buyer finds it by (ADR 0085): all of its prints, as the operator left them, at most three. */
  setPrints: (id: string, patternId: string, printIds: readonly string[]) =>
    unwrap(
      api.PUT('/panel/catalog/products/{id}/patterns/{patternId}/prints', {
        ...ofPattern(id, patternId),
        body: { printIds: [...printIds] },
      }),
    ),
  /** Its colours where the guess was wrong: all of them, as the operator left them, at most three. */
  setColours: (id: string, patternId: string, colours: readonly ColourFamily[]) =>
    unwrap(
      api.PUT('/panel/catalog/products/{id}/patterns/{patternId}/colours', {
        ...ofPattern(id, patternId),
        body: { colours: [...colours] },
      }),
    ),
  /** Sold out, or to be sold again (ADR 0098): the store shows it either way. */
  setSoldOut: (id: string, patternId: string, isSoldOut: boolean) =>
    unwrap(
      isSoldOut
        ? api.POST('/panel/catalog/products/{id}/patterns/{patternId}/mark-sold-out', ofPattern(id, patternId))
        : api.POST('/panel/catalog/products/{id}/patterns/{patternId}/mark-available', ofPattern(id, patternId)),
    ),
  remove: (id: string, photoId: string) =>
    unwrap(api.DELETE('/panel/catalog/products/{id}/photos/{photoId}', { params: { path: { id, photoId } } })),
};

export const patternsKey = (id: string) => ['catalog', 'patterns', id] as const;
