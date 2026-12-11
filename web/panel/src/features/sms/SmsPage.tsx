import { keepPreviousData, useQuery, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
import { useEffect, useId, useState } from 'react';
import { formatMobile } from '@yalfan/shared/format/mobile';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Notice } from '@yalfan/shared/ui/Notice';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { NotFoundPage } from '../../app/NotFoundPage';
import { attempt } from '../../shared/api/refusal';
import { t } from '../../shared/i18n/fa';
import { Chip } from '../../shared/ui/Chip';
import { Field } from '../../shared/ui/Form';
import { pageCount, useListAddress, usePageWithin } from '../../shared/ui/listAddress';
import { Pager, SearchField } from '../../shared/ui/ListSearch';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { Switch } from '../../shared/ui/Switch';
import { useSession } from '../auth/useSession';
import {
  emptyText,
  groupName,
  groupOffNotice,
  kindName,
  kindsOf,
  lastTurnText,
  reasonOf,
  stateName,
  states,
  whenText,
  type Reason,
} from './sms';
import { sentSmsKey, smsApi, smsGroupsKey, type SentSms, type SmsGroup } from './smsApi';

/**
 * The owner's SMS page (10.1d, ADR 0055): one switch per group of messages, and the messages sent
 * with where each is and why, so when a contractor says he got nothing the owner sees whether its
 * group was off, or why the message did not go or arrive. Only an owner sees it; the API refuses
 * everyone else as well.
 */
export function SmsPage() {
  const session = useSession();
  const me = session.status === 'signedIn' ? session.user : null;
  if (me?.role !== 'owner') {
    return <NotFoundPage />;
  }

  return <Sms />;
}

function Sms() {
  // Both cards read the groups: the list says when the group it shows is off.
  const groups = useQuery({ queryKey: smsGroupsKey, queryFn: smsApi.groups });

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('sms.title')} hint={t('sms.hint')} />
      <GroupsCard groups={groups} />
      <SentCard groups={groups.data} />
    </div>
  );
}

function GroupsCard({ groups }: { groups: UseQueryResult<SmsGroup[]> }) {
  const titleId = useId();
  const queryClient = useQueryClient();

  // A turn answers the whole group, put in place of the one the page drew.
  const store = (group: SmsGroup) =>
    queryClient.setQueryData<SmsGroup[]>(smsGroupsKey, (list) =>
      list?.map((each) => (each.group === group.group ? group : each)),
    );

  return (
    <Card gap={4} labelledBy={titleId}>
      <CardHeader id={titleId} title={t('sms.groups')} hint={t('sms.groupsHint')} />
      {groups.isPending && <ListSkeleton rows={3} />}
      {groups.isError && <LoadError error={groups.error} onRetry={() => void groups.refetch()} />}
      {groups.data && (
        <ul className="divide-y divide-line-soft">
          {groups.data.map((group) => (
            <GroupRow key={group.group} group={group} onTurned={store} />
          ))}
        </ul>
      )}
    </Card>
  );
}

/**
 * A group, saved as it is turned: no save button and no question first, since turning it back is
 * one tap too, and the line under it says at once since when and by whom (decided on 10.1d's plan).
 */
function GroupRow({ group, onTurned }: { group: SmsGroup; onTurned: (group: SmsGroup) => void }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const name = groupName(group.group);
  const lastTurn = lastTurnText(group);

  async function turn(on: boolean) {
    setBusy(true);
    setError(await attempt(() => smsApi.turn(group.group, on), onTurned));
    setBusy(false);
  }

  return (
    <li className="flex items-start gap-4 py-4 first:pt-0 last:pb-0">
      <div className="flex min-w-0 flex-1 flex-col gap-1">
        <p className="font-medium text-ink">{name}</p>
        <p className="text-sm text-muted">{kindsOf(group)}</p>
        {lastTurn && <p className="text-sm text-body">{lastTurn}</p>}
        {error && <FieldError>{error}</FieldError>}
      </div>
      <Switch
        checked={group.isOn}
        onChange={(on) => void turn(on)}
        label={t('sms.groupOn', { name })}
        disabled={busy}
      />
    </li>
  );
}

/**
 * The messages sent, the newest first, twenty a page: narrowed to a group and found by a name or
 * part of a number, all three in the address, so a reload or the back button keeps them. Each is
 * a block of its own rather than a table's row, because its words are several lines, as the phone
 * shows them, which neither a column nor a phone's card line holds (ADR 0055 point 14).
 */
function SentCard({ groups }: { groups: SmsGroup[] | undefined }) {
  const titleId = useId();
  const list = useListAddress();
  const { search, page, group, showGroup } = list;

  // A group the API no longer has (an old link) is sent to all of them, as an unknown tab is sent
  // to the first one; until then it is not asked for, so its refusal never shows.
  const unknownGroup = group !== '' && groups !== undefined && !groups.some((each) => each.group === group);
  useEffect(() => {
    if (unknownGroup) {
      showGroup('');
    }
  }, [unknownGroup, showGroup]);

  const results = useQuery({
    queryKey: sentSmsKey(group, search, page),
    queryFn: () => smsApi.messages(group, search, page),
    placeholderData: keepPreviousData,
    enabled: !unknownGroup,
  });

  const data = results.data;
  // Data kept from the last search while this one loads belongs to another address: no page is
  // judged out of range by it.
  const pages = data && !results.isPlaceholderData ? pageCount(data.totalCount, data.pageSize) : undefined;
  const outOfRange = usePageWithin(page, pages, list.replacePage);
  const notice = groupOffNotice(groups?.find((each) => each.group === group));

  return (
    <Card gap={4} labelledBy={titleId}>
      <CardHeader id={titleId} title={t('sms.sent')} hint={t('sms.sentHint')} />

      {groups && (
        <Field label={t('sms.filter')}>
          <div className="flex flex-wrap gap-2">
            <Chip label={t('sms.allGroups')} on={group === ''} onToggle={() => showGroup('')} />
            {groups.map((each) => (
              <Chip
                key={each.group}
                label={groupName(each.group)}
                on={group === each.group}
                onToggle={() => showGroup(each.group)}
              />
            ))}
          </div>
        </Field>
      )}

      <SearchField label={t('sms.search')} value={list.typed} onChange={list.setTyped} />

      {notice && <Notice tone="warning">{notice}</Notice>}

      {(results.isPending || outOfRange) && <ListSkeleton />}
      {results.isError && <LoadError error={results.error} onRetry={() => void results.refetch()} />}
      {data &&
        !outOfRange &&
        (data.items.length === 0 ? (
          <p className="py-2 text-muted">{emptyText(search, group)}</p>
        ) : (
          <>
            <ul
              aria-labelledby={titleId}
              className={`divide-y divide-line-soft transition-opacity ${results.isPlaceholderData ? 'opacity-60' : ''}`}
            >
              {data.items.map((sms) => (
                <Message key={sms.id} sms={sms} />
              ))}
            </ul>
            <Pager
              page={page}
              totalCount={data.totalCount}
              pageSize={data.pageSize}
              label={t('sms.pages')}
              onGo={list.goToPage}
            />
          </>
        ))}
    </Card>
  );
}

const reasonTones: Record<Reason['tone'], string> = {
  danger: 'text-danger',
  warning: 'text-warning',
  muted: 'text-muted',
};

/** One message: to whom, what and when, where it is and why, and its words as the phone shows them. */
function Message({ sms }: { sms: SentSms }) {
  const reason = reasonOf(sms);
  const mobile = (
    // A mobile number reads left to right, as it is dialled.
    <span dir="ltr" className={sms.recipient ? 'text-sm text-muted' : 'font-medium text-ink'}>
      {formatMobile(sms.mobileNumber)}
    </span>
  );

  return (
    <li className="flex flex-col gap-2 py-4 first:pt-0 last:pb-0">
      <div className="flex items-start gap-3">
        <div className="flex min-w-0 flex-1 flex-col gap-0.5">
          <p className="flex flex-wrap items-baseline gap-x-2">
            {/* Isolated, so a name in Latin letters does not pull the number around it. */}
            {sms.recipient && <bdi className="font-medium text-ink">{sms.recipient}</bdi>}
            {mobile}
          </p>
          {!sms.recipient && <p className="text-sm text-muted">{t('sms.noOwner')}</p>}
          <p className="text-sm text-muted">
            {kindName(sms.kind)}
            {t('list.separator')}
            {whenText(sms.queuedAt)}
          </p>
        </div>
        <StatusBadge tone={states[sms.state]}>{stateName(sms.state)}</StatusBadge>
      </div>
      {reason && <p className={`text-sm ${reasonTones[reason.tone]}`}>{reason.text}</p>}
      {sms.text ? (
        <p className="rounded-lg bg-subtle px-3 py-2 text-sm whitespace-pre-line text-body ring-1 ring-line-soft">
          {sms.text}
        </p>
      ) : (
        <p className="text-sm text-faint">{t('sms.noText')}</p>
      )}
    </li>
  );
}
