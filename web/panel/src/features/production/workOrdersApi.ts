import type { QueryClient } from '@tanstack/react-query';
import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';
import { accountKey } from '../ledger/accountApi';
import { orderKey } from './ordersApi';

type Schemas = components['schemas'];

export type WorkOrderDetails = Schemas['WorkOrderDetails'];
export type ContractorJobs = Schemas['ContractorJobs'];
export type ContractorJob = Schemas['ContractorJob'];
export type OpenWorkOrders = Schemas['OpenWorkOrders'];
export type OpenWorkOrder = Schemas['OpenWorkOrder'];
export type ContractorOpenWork = Schemas['ContractorOpenWork'];
export type IssuingDetails = Schemas['IssuingDetails'];
export type PastRate = Schemas['PastRate'];

/** The rate a work order is issued at (ADR 0003 point 7): the model's, with the amount the page showed, or another one. */
export type RateKind = 'model' | 'other';

/** What issuing sends: one outside part of an order, to one contractor, at the rate agreed. */
export interface NewWorkOrder {
  productionOrderId: string;
  partId: string;
  contractorId: string;
  quantity: number;
  dueOn: string;
  rateKind: RateKind;
  rate: number;
}

/** What moving pieces to someone else sends (ADR 0036): how many, to whom, by when, and the rate agreed with them. */
export interface NewMove {
  quantity: number;
  contractorId: string;
  dueOn: string;
  rateKind: RateKind;
  rate: number;
}

/** The three counts of a check, every one sent, zero included (ADR 0035). */
export interface DeliveryCounts {
  accepted: number;
  rework: number;
  rejected: number;
}

/**
 * Issuing work (ADR 0003, task 2.9): a contractor's jobs and the work still with him, what the
 * rate step shows, and the issue itself, which answers the new work order. Receiving it (ADR 0035,
 * task 2.9b): who has work, a delivery recorded, and a wrong one corrected. Taking pieces back (ADR
 * 0036, task 2.9c): moved to someone else, or all of them when it is cancelled. Each sends the
 * revision its page was showing and answers the whole work order with its new one.
 */
export const workOrdersApi = {
  jobs: (contractorId: string) =>
    unwrap(api.GET('/panel/production/contractors/{id}/jobs', { params: { path: { id: contractorId } } })),
  open: (contractorId: string) =>
    unwrap(api.GET('/panel/production/contractors/{id}/open-work-orders', { params: { path: { id: contractorId } } })),
  openWork: () => unwrap(api.GET('/panel/production/open-work')),
  issuing: (orderId: string, partId: string, contractorId: string) =>
    unwrap(
      api.GET('/panel/production/orders/{id}/issuing', {
        params: { path: { id: orderId }, query: { partId, contractorId } },
      }),
    ),
  get: (id: string) => unwrap(api.GET('/panel/production/work-orders/{id}', { params: { path: { id } } })),
  issue: (workOrder: NewWorkOrder) => unwrap(api.POST('/panel/production/work-orders', { body: workOrder })),
  deliver: (id: string, revision: number, counts: DeliveryCounts) =>
    unwrap(
      api.POST('/panel/production/work-orders/{id}/deliveries', {
        params: { path: { id } },
        body: { revision, ...counts },
      }),
    ),
  correct: (id: string, deliveryId: string, revision: number, reason: string, counts: DeliveryCounts) =>
    unwrap(
      api.POST('/panel/production/work-orders/{id}/deliveries/{deliveryId}/correction', {
        params: { path: { id, deliveryId } },
        body: { revision, reason, ...counts },
      }),
    ),
  move: (id: string, revision: number, move: NewMove) =>
    unwrap(
      api.POST('/panel/production/work-orders/{id}/moves', {
        params: { path: { id } },
        body: { revision, ...move },
      }),
    ),
  cancel: (id: string, revision: number, reason: string) =>
    unwrap(
      api.POST('/panel/production/work-orders/{id}/cancellation', {
        params: { path: { id } },
        body: { revision, reason },
      }),
    ),
};

/** What a contractor's work looks like from Production; issuing refreshes all of it at once. */
export const contractorWorkKey = (contractorId: string) => ['production', 'contractor-work', contractorId] as const;
export const jobsKey = (contractorId: string) => [...contractorWorkKey(contractorId), 'jobs'] as const;
export const openWorkOrdersKey = (contractorId: string) => [...contractorWorkKey(contractorId), 'open'] as const;
/** Every issuing read lives under this key: an issue changes the pieces left of the part for everyone. */
export const issuingsKey = ['production', 'issuing'] as const;
export const issuingKey = (orderId: string, partId: string, contractorId: string) =>
  [...issuingsKey, orderId, partId, contractorId] as const;
/** Who has work (2.9b): every issue, delivery and correction changes it. */
export const openWorkKey = ['production', 'open-work'] as const;
export const workOrderKey = (id: string) => ['production', 'work-order', id] as const;

/** The code of a save refused because the work order was changed since its page loaded it (ADR 0035 point 12). */
export const workOrderChanged = 'production.work_order_changed';

/**
 * Keeps a work order as a change of it answered it, and has everything that counts its pieces read
 * again: his jobs and open work, who has work, its order's progress, the pieces left to give out, and
 * his account. A move names whom it gave the pieces to, whose work it changed too.
 */
export function keepWorkOrder(queryClient: QueryClient, next: WorkOrderDetails, movedTo?: string) {
  queryClient.setQueryData(workOrderKey(next.id), next);
  void queryClient.invalidateQueries({ queryKey: contractorWorkKey(next.contractor.id) });
  void queryClient.invalidateQueries({ queryKey: openWorkKey });
  void queryClient.invalidateQueries({ queryKey: orderKey(next.productionOrder.id) });
  void queryClient.invalidateQueries({ queryKey: issuingsKey });
  void queryClient.invalidateQueries({ queryKey: accountKey(next.contractor.id) });
  if (movedTo) {
    void queryClient.invalidateQueries({ queryKey: contractorWorkKey(movedTo) });
  }
}
