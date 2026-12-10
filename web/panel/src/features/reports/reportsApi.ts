import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';

type Schemas = components['schemas'];

export type ContractorBalances = Schemas['ContractorBalances'];
export type ContractorBalance = Schemas['ContractorBalance'];
export type WorkOrderOut = Schemas['WorkOrderOut'];
export type ContractorQuality = Schemas['ContractorQuality'];

/**
 * The contractors' three reports (ADR 0043), read only and added up by the API on every read. Each is
 * read again whenever its page opens, since what is late changes with the day and the balances with
 * every payment; the home page's card and the report share the work out.
 */
export const reportsApi = {
  balances: () => unwrap(api.GET('/panel/reports/contractors/balances')),
  workOut: () => unwrap(api.GET('/panel/reports/contractors/work-out')),
  quality: () => unwrap(api.GET('/panel/reports/contractors/quality')),
};

export const reportKey = {
  balances: ['reports', 'balances'] as const,
  workOut: ['reports', 'work-out'] as const,
  quality: ['reports', 'quality'] as const,
};
