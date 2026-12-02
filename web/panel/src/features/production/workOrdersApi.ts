import { api } from '../../shared/api/client';
import { unwrap } from '../../shared/api/request';
import type { components } from '../../shared/api/schema';

type Schemas = components['schemas'];

export type WorkOrderDetails = Schemas['WorkOrderDetails'];
export type ContractorJobs = Schemas['ContractorJobs'];
export type ContractorJob = Schemas['ContractorJob'];
export type OpenWorkOrders = Schemas['OpenWorkOrders'];
export type OpenWorkOrder = Schemas['OpenWorkOrder'];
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

/**
 * Issuing work (ADR 0003, task 2.9): a contractor's jobs and the work still with him, what the
 * rate step shows, and the issue itself, which answers the new work order.
 */
export const workOrdersApi = {
  jobs: (contractorId: string) =>
    unwrap(api.GET('/panel/production/contractors/{id}/jobs', { params: { path: { id: contractorId } } })),
  open: (contractorId: string) =>
    unwrap(api.GET('/panel/production/contractors/{id}/open-work-orders', { params: { path: { id: contractorId } } })),
  issuing: (orderId: string, partId: string, contractorId: string) =>
    unwrap(
      api.GET('/panel/production/orders/{id}/issuing', {
        params: { path: { id: orderId }, query: { partId, contractorId } },
      }),
    ),
  get: (id: string) => unwrap(api.GET('/panel/production/work-orders/{id}', { params: { path: { id } } })),
  issue: (workOrder: NewWorkOrder) => unwrap(api.POST('/panel/production/work-orders', { body: workOrder })),
};

/** What a contractor's work looks like from Production; issuing refreshes all of it at once. */
export const contractorWorkKey = (contractorId: string) => ['production', 'contractor-work', contractorId] as const;
export const jobsKey = (contractorId: string) => [...contractorWorkKey(contractorId), 'jobs'] as const;
export const openWorkOrdersKey = (contractorId: string) => [...contractorWorkKey(contractorId), 'open'] as const;
/** Every issuing read lives under this key: an issue changes the pieces left of the part for everyone. */
export const issuingsKey = ['production', 'issuing'] as const;
export const issuingKey = (orderId: string, partId: string, contractorId: string) =>
  [...issuingsKey, orderId, partId, contractorId] as const;
export const workOrderKey = (id: string) => ['production', 'work-order', id] as const;
