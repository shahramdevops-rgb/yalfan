import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';
import type { Stock } from './stock';

/** A material in a list, with what there is of it. */
export type MaterialInStock = components['schemas']['MaterialInStock'];

/** What the page was showing when a row was typed: the API refuses one typed from an older stock or unit (Q.13). */
type Seen = Pick<Stock, 'materialId' | 'unit' | 'revision'>;

/** «خریدیم»: so much, the day it came, and the answer to `asksIfOnShelf`, null where it is not asked. */
export interface NewPurchase {
  amount: number;
  receivedOn: string;
  onShelfAtCount: boolean | null;
}

const at = (id: string) => ({ params: { path: { id } } });

/** A material's stock (task 6.2, ADR 0004): each write answers the whole of it, with its new revision. */
export const stockApi = {
  get: (id: string) => unwrap(api.GET('/panel/inventory/materials/{id}/stock', at(id))),
  purchase: ({ materialId, unit, revision }: Seen, purchase: NewPurchase) =>
    unwrap(
      api.POST('/panel/inventory/materials/{id}/purchases', {
        ...at(materialId),
        body: { revision, unit, ...purchase },
      }),
    ),
  count: ({ materialId, unit, revision }: Seen, amount: number) =>
    unwrap(api.POST('/panel/inventory/materials/{id}/counts', { ...at(materialId), body: { revision, unit, amount } })),
  /** Takes a purchase or a count back, with why: every staff role (ADR 0004 point 22). */
  takeBack: ({ materialId, revision }: Seen, movementId: string, reason: string) =>
    unwrap(
      api.POST('/panel/inventory/materials/{id}/movements/{movementId}/reversal', {
        params: { path: { id: materialId, movementId } },
        body: { revision, reason },
      }),
    ),
  /** Every material in use that is running out. */
  low: () => unwrap(api.GET('/panel/inventory/low')),
};

export const stockKey = (id: string) => ['materials', 'stock', id] as const;
export const lowKey = ['materials', 'low'] as const;

/** The code of a row refused because the stock, or its unit, has changed since the page read it. */
export const stockChanged = 'inventory.stock_changed';
