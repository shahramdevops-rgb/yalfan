import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';

export type Part = components['schemas']['PartSummary'];
export type PartPlace = components['schemas']['PartPlace'];

export interface NewPart {
  name: string;
  place: PartPlace;
  /** The kind of work of an outside part; null for an inside part, which names none (ADR 0033). */
  stageId: string | null;
}

const of = (productId: string) => ({ params: { path: { productId } } });
const at = (productId: string, partId: string) => ({ params: { path: { productId, partId } } });

/**
 * A model's own parts (ADR 0033). Every call answers the model's whole list in its order:
 * outside parts first, then inside ones. Nothing is deleted; a part is switched off.
 */
export const partsApi = {
  list: (productId: string) => unwrap(api.GET('/panel/production/products/{productId}/parts', of(productId))),
  add: (productId: string, part: NewPart) =>
    unwrap(api.POST('/panel/production/products/{productId}/parts', { ...of(productId), body: part })),
  rename: (productId: string, partId: string, name: string) =>
    unwrap(
      api.PUT('/panel/production/products/{productId}/parts/{partId}', { ...at(productId, partId), body: { name } }),
    ),
  changeStage: (productId: string, partId: string, stageId: string) =>
    unwrap(
      api.PUT('/panel/production/products/{productId}/parts/{partId}/stage', {
        ...at(productId, partId),
        body: { stageId },
      }),
    ),
  setActive: (productId: string, partId: string, isActive: boolean) =>
    unwrap(
      isActive
        ? api.POST('/panel/production/products/{productId}/parts/{partId}/activate', at(productId, partId))
        : api.POST('/panel/production/products/{productId}/parts/{partId}/deactivate', at(productId, partId)),
    ),
  /** The whole list in its new order; the API refuses one made from an old copy. */
  reorder: (productId: string, partIds: string[]) =>
    unwrap(api.PUT('/panel/production/products/{productId}/parts/order', { ...of(productId), body: { partIds } })),
};

export const partsKey = (productId: string) => ['production', 'parts', productId] as const;
