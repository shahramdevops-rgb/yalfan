import { formatDate, formatTime } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import type { SentSms, SentSmsState, SmsGroup } from './smsApi';

// The words of the owner's SMS page (10.1d, ADR 0055): the API sends stable keys and codes, and
// the panel says each in the workshop's words, as it does the API's error codes.

const groupKeys = ['contractor_work', 'contractor_money', 'late'] as const;
const kindKeys = [
  'work_order_issued',
  'delivery_checked',
  'check_corrected',
  'work_order_cancelled',
  'payment',
  'advance',
  'deduction',
  'credit',
  'entry_reversed',
  'work_order_late',
  'late_summary',
] as const;

const known = <T extends string>(keys: readonly T[], key: string): key is T =>
  (keys as readonly string[]).includes(key);

/**
 * A group's name. A group the API added before the panel knew it reads «گروه دیگر», never its raw
 * key, as an unknown error code reads as the unknown error.
 */
export const groupName = (group: string) => t(known(groupKeys, group) ? `sms.group.${group}` : 'sms.group.other');

/** A kind of message in the workshop's words: «تحویل و بررسی», «واریز». */
export const kindName = (kind: string) => t(known(kindKeys, kind) ? `sms.kind.${kind}` : 'sms.kind.other');

/** The quiet line under a group's name: the messages it holds, so turning it off guesses nothing. */
export const kindsOf = (group: SmsGroup) => group.kinds.map(kindName).join(`${t('list.comma')} `);

/** A moment as the page says it: «۲۰ آذر ۱۴۰۵، ساعت ۱۰:۱۵». */
export const whenText = (at: string) => t('sms.when', { date: formatDate(at), time: formatTime(at) });

/**
 * Since when a group is as it is, and who turned it (from the audit): «خاموش از …، به دست …». Null
 * for a group nobody has turned yet, which has been on since it was added.
 */
export function lastTurnText(group: SmsGroup): string | null {
  const change = group.lastChange;
  if (!change) {
    return null;
  }

  return t(group.isOn ? 'sms.turnedOn' : 'sms.turnedOff', {
    when: whenText(change.at),
    by: change.by ?? t('sms.system'),
  });
}

/**
 * What the list says above the messages of a group that is off: nothing of it was queued since it
 * was turned off, so the list cannot show a row for what was not sent (ADR 0055 point 5), and the
 * owner must still see why a contractor got nothing. Null for a group that is on, or for all.
 */
export function groupOffNotice(group: SmsGroup | undefined): string | null {
  if (!group || group.isOn) {
    return null;
  }

  const name = groupName(group.group);
  return group.lastChange
    ? t('sms.groupOff', { name, when: whenText(group.lastChange.at) })
    : t('sms.groupOffEver', { name });
}

/**
 * The colours of `StatusBadge` a state uses, written here rather than read from the component, so
 * the screenshots' tests, which read no JSX, can import these words too.
 */
type Tone = 'brand' | 'warning' | 'danger' | 'neutral' | 'muted';

/** Each state's word and colour; the word is always there, the colour only helps (ADR 0029). */
export const states: Record<SentSmsState, Tone> = {
  queued: 'neutral',
  retrying: 'warning',
  onItsWay: 'neutral',
  delivered: 'brand',
  notDelivered: 'danger',
  unknown: 'muted',
  failed: 'danger',
};

export const stateName = (state: SentSmsState) => t(`sms.state.${state}`);

/**
 * The refusals that are the message's own fault, given up at once: a number or a text the provider
 * refuses (Kavenegar's 411, 413, 422) and words that could not be made (`error`; ADR 0054). Any
 * other failure of a message given up means a day of tries went by.
 */
const finalFailures = new Set(['411', '413', '422', 'error']);

/**
 * Why the provider did not take a message, from its reason (ADR 0055 point 8): Kavenegar's status
 * code, or `network`, `timeout`, `http_…`, `closed` (the stand-in's days are over, ADR 0044 point
 * 16), `error`. Said as what to do about it where the owner can do something.
 */
export function failureText(failure: string | null): string {
  if (failure === null) {
    return t('sms.reason.unknownFailure');
  }

  switch (failure) {
    case '411':
      return t('sms.reason.wrongNumber');
    case '418':
      return t('sms.reason.noCredit');
    case 'network':
    case 'timeout':
    case '409':
      return t('sms.reason.noAnswer');
    case '401':
    case '403':
    case '412':
    case '501':
    case 'closed':
      return t('sms.reason.settings');
    case '413':
    case '422':
    case 'error':
      return t('sms.reason.text');
    default:
      return failure.startsWith('http_')
        ? t('sms.reason.noAnswer')
        : t('sms.reason.refused', { code: toPersianDigits(failure) });
  }
}

/**
 * Why a message the provider took did not reach the phone, from Kavenegar's delivery status: 14 the
 * phone's owner blocked the line («لغو11»), 6 and 11 the operator could not deliver it, 13 cancelled.
 */
export function deliveryText(code: string | null): string {
  switch (code) {
    case '14':
      return t('sms.reason.blocked');
    case '6':
    case '11':
      return t('sms.reason.unreachable');
    case '13':
      return t('sms.reason.cancelled');
    default:
      return t('sms.reason.notDelivered');
  }
}

/** The line under a message saying why it is where it is, and how loudly; null for one delivered. */
export interface Reason {
  text: string;
  tone: 'danger' | 'warning' | 'muted';
}

export function reasonOf(sms: SentSms): Reason | null {
  switch (sms.state) {
    case 'queued':
      return { text: t('sms.reason.queued'), tone: 'muted' };
    case 'retrying': {
      const why = failureText(sms.failure);
      const next = sms.nextAttemptAt && t('sms.reason.nextTry', { time: formatTime(sms.nextAttemptAt) });
      return { text: next ? `${why} ${next}` : why, tone: 'warning' };
    }
    case 'onItsWay':
      return { text: t('sms.reason.onItsWay'), tone: 'muted' };
    case 'delivered':
      return null;
    case 'notDelivered':
      return { text: deliveryText(sms.deliveryCode), tone: 'danger' };
    case 'unknown':
      // «تا دو روز»: the 48 hours the provider keeps a status (SentSms.DeliveryKnownFor, ADR 0055
      // point 17); a change to that window changes these words too.
      return { text: t('sms.reason.unknown'), tone: 'muted' };
    case 'failed':
      return { text: failedText(sms.failure), tone: 'danger' };
  }
}

function failedText(failure: string | null): string {
  if (failure === 'expired') {
    return t('sms.reason.expired');
  }

  return failure !== null && finalFailures.has(failure)
    ? failureText(failure)
    : t('sms.reason.gaveUp', { reason: failureText(failure) });
}

/** The sentence in place of the messages when there are none, by what was asked. */
export function emptyText(search: string, group: string): string {
  if (search) {
    return t('sms.notFound', { search });
  }

  return group ? t('sms.emptyGroup') : t('sms.empty');
}
