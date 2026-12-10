import { unwrap } from '@yalfan/shared/api/request';
import { api } from '../../shared/api/client';
import type { components } from '../../shared/api/schema';

type Schemas = components['schemas'];

export type OwnWorkOrder = Schemas['OwnWorkOrder'];
export type OwnAccount = Schemas['OwnAccount'];

/**
 * His own work and account (ADR 0047): no route names him, the API finds him from the token. The
 * home reads the same two routes as his work orders' and his account's screens (10.4c), so going
 * to them is served from memory first; no summary route of its own (ADR 0049).
 */
export const homeApi = {
  work: () => unwrap(api.GET('/app/work-orders')),
  account: () => unwrap(api.GET('/app/account')),
};

export const queryKeys = {
  work: ['work-orders'] as const,
  account: ['account'] as const,
};
