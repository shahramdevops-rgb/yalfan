import { unwrap } from '@yalfan/shared/api/request';
import { api } from './client';
import type { components } from './schema';

type Schemas = components['schemas'];

export type OwnWorkOrder = Schemas['OwnWorkOrder'];
export type OwnWorkOrderDetails = Schemas['OwnWorkOrderDetails'];
export type OwnWorkOrderRow = Schemas['OwnWorkOrderRow'];
export type OwnAccount = Schemas['OwnAccount'];
export type OwnLedgerEntry = Schemas['OwnLedgerEntry'];
export type OwnSettlement = Schemas['OwnSettlement'];
export type OwnSettledWorkOrder = Schemas['OwnSettledWorkOrder'];

/**
 * His own work and account (ADR 0047): no route names him, the API finds him from the token. Every
 * screen reads these same three routes, so going from one to another is served from memory first;
 * no summary route of its own (ADR 0049 point 12).
 */
export const ownApi = {
  work: () => unwrap(api.GET('/app/work-orders')),
  workOrder: (id: string) => unwrap(api.GET('/app/work-orders/{id}', { params: { path: { id } } })),
  account: () => unwrap(api.GET('/app/account')),
};

export const ownKeys = {
  work: ['work-orders'] as const,
  workOrder: (id: string) => ['work-orders', id] as const,
  account: ['account'] as const,
};
