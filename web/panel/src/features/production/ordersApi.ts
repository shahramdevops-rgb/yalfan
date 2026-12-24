import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';

export type OrderDetails = components['schemas']['ProductionOrderDetails'];
export type OrderListItem = components['schemas']['ProductionOrderListItem'];
export type OrderLine = components['schemas']['OrderLineRequest'];

/** The two counts typed from the floor (ADR 0042): the pieces cut and the bags ready; null while not typed. */
export interface OrderCounts {
  cut: number | null;
  ready: number | null;
}

/** What an order's form sends: the pieces of each size, or of the model alone when it has none (ADR 0080). */
export interface OrderContent {
  lines: { sizeId: string | null; quantity: number }[];
}

const at = (id: string) => ({ params: { path: { id } } });

/**
 * The production orders (ADR 0034). Every change sends the revision its page was showing and
 * answers the whole order with its new one; a stale revision is refused with
 * `production.order_changed`, and the page loads the order again.
 */
export const ordersApi = {
  search: (search: string, page: number) =>
    unwrap(api.GET('/panel/production/orders', { params: { query: { search: search || undefined, page } } })),
  get: (id: string) => unwrap(api.GET('/panel/production/orders/{id}', at(id))),
  open: (productId: string, content: OrderContent) =>
    unwrap(api.POST('/panel/production/orders', { body: { productId, ...content } })),
  change: (id: string, revision: number, content: OrderContent) =>
    unwrap(api.PUT('/panel/production/orders/{id}', { ...at(id), body: { revision, ...content } })),
  setOpen: (id: string, revision: number, open: boolean) =>
    unwrap(
      open
        ? api.POST('/panel/production/orders/{id}/reopen', { ...at(id), body: { revision } })
        : api.POST('/panel/production/orders/{id}/close', { ...at(id), body: { revision } }),
    ),
  /** Both counts go together: one left out is cleared (ADR 0042 point 8). */
  recordCounts: (id: string, revision: number, counts: OrderCounts) =>
    unwrap(api.PUT('/panel/production/orders/{id}/counts', { ...at(id), body: { revision, ...counts } })),
};

/** Every search page lives under this key, so one change refreshes them all. */
export const orderSearchesKey = ['production', 'orders'] as const;
export const orderSearchKey = (search: string, page: number) => [...orderSearchesKey, search, page] as const;
export const orderKey = (id: string) => ['production', 'order', id] as const;

/** Whether a refusal belongs to the pieces typed: their number, or a size the model has not. */
export const isAboutPieces = (code: string, errors: readonly { field: string }[] | undefined) =>
  code.startsWith('production.order_') ||
  code.startsWith('production.size_') ||
  !!errors?.some((each) => each.field.startsWith('lines'));

/** The code of a save refused because the order was changed since its page loaded it (Q.13). */
export const orderChanged = 'production.order_changed';
