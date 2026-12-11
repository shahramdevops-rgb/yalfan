import { api } from '../../shared/api/client';
import { unwrap } from '@yalfan/shared/api/request';
import type { components } from '../../shared/api/schema';

type Schemas = components['schemas'];

export type SmsGroup = Schemas['SmsGroupDetails'];
export type SentSms = Schemas['SentSmsListItem'];
export type SentSmsState = Schemas['SentSmsState'];

const at = (group: string) => ({ params: { path: { group } } });

/**
 * The owner's SMS page (ADR 0055), owner only on the API too: the groups with their switches, a
 * turn answering the whole group, and the messages sent, a page at a time.
 */
export const smsApi = {
  groups: () => unwrap(api.GET('/panel/sms/groups')),
  turn: (group: string, on: boolean) =>
    unwrap(
      on ? api.POST('/panel/sms/groups/{group}/on', at(group)) : api.POST('/panel/sms/groups/{group}/off', at(group)),
    ),
  messages: (group: string, search: string, page: number) =>
    unwrap(
      api.GET('/panel/sms/messages', {
        params: { query: { group: group || undefined, search: search || undefined, page } },
      }),
    ),
};

export const smsGroupsKey = ['sms', 'groups'] as const;

/** One page of the messages sent, of one group or all, found by a search or not. */
export const sentSmsKey = (group: string, search: string, page: number) =>
  ['sms', 'messages', group, search, page] as const;
