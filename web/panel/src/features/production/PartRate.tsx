import { useQueryClient } from '@tanstack/react-query';
import { useId, useRef, useState, type FormEvent, type KeyboardEvent, type ReactNode, type RefObject } from 'react';
import { attempt } from '../../shared/api/refusal';
import { formatDate, formatDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { toJalali } from '@yalfan/shared/format/jalali';
import { t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { Button } from '@yalfan/shared/ui/Button';
import { InsetForm } from '../../shared/ui/Form';
import { JalaliDateField } from '../../shared/ui/JalaliDateField';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import type { Part } from './partsApi';
import {
  correctedBy,
  entriesOf,
  entryState,
  inForceBefore,
  inForceOn,
  mistypedAmount,
  upcomingRate,
  type EntryState,
} from './rates';
import { rateHistoryKey, ratesApi, ratesKey, type RateEntry } from './ratesApi';
import type { Rates } from './useRates';

/** How many Jalali years back and ahead the start date offers (ADR 0024). */
const yearsBack = 10;
const yearsAhead = 1;

const stateTone = {
  current: 'brand',
  future: 'warning',
  past: 'neutral',
  replaced: 'muted',
} as const satisfies Record<EntryState, string>;

interface PartRateProps {
  productId: string;
  part: Part;
  rates: Rates;
  /** Whether a new rate may be entered: the model and the part are both active. */
  canAdd: boolean;
  /** What stands before the rate on the part's line: its kind of work. */
  lead: ReactNode;
}

/**
 * An outside part's piece rate, on its row of the parts card (ADR 0033): the rate in force today,
 * a raise already entered for later, and the part's history. A tap on the rate opens the form for
 * a new one; a tap on an entry of the history opens it on that entry's start date, which corrects
 * it. Nothing is edited or deleted: every rate is a new entry (ADR 0021, ADR 0024). A switched-off
 * part shows its rate greyed and takes no new one, as nothing new is given to it (ADR 0022).
 */
export function PartRate({ productId, part, rates, canAdd, lead }: PartRateProps) {
  const historyId = useId();
  // The part's rate, which opens its form and gets the focus back when the form closes.
  const line = useRef<HTMLButtonElement>(null);
  const { on } = rates;
  const entries = entriesOf(rates.history, part.id);
  const rate = rates.current.get(part.id);
  const upcoming = upcomingRate(entries, on);
  const editing = rates.editing?.partId === part.id ? rates.editing : null;
  const historyOpen = rates.historyOpen(part.id);
  const greyed = !part.isActive;

  const current = rate ? (
    <span className="flex flex-col gap-0.5">
      <Money amount={rate.amount} muted={greyed} />
      <span className={`text-xs ${greyed ? 'text-faint' : 'text-muted'}`}>
        {t('rates.since', { date: formatDay(rate.startsOn) })}
      </span>
    </span>
  ) : (
    <span className="flex flex-col">
      <span className={`font-medium ${greyed ? 'text-faint' : 'text-warning'}`}>{t('rates.none')}</span>
      {canAdd && <span className="text-xs text-muted">{t('rates.noneTap')}</span>}
    </span>
  );

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-start gap-x-8 gap-y-2">
        {lead}
        <div className="flex items-start gap-2">
          <span className="shrink-0 pt-1 text-sm text-muted">{t('rates.label')}</span>
          <div className="flex min-w-0 flex-col items-start gap-1.5">
            {canAdd ? (
              <button
                ref={line}
                type="button"
                onClick={() => rates.setEditing({ partId: part.id })}
                title={t('rates.change', { part: part.name })}
                className="-mx-2 rounded-md px-2 py-1 text-start hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand"
              >
                {current}
                <span className="sr-only">{t('rates.change', { part: part.name })}</span>
              </button>
            ) : (
              <div className="py-1">{current}</div>
            )}

            {upcoming && (
              <Notice tone="warning">
                <span className="flex items-start gap-2">
                  <span className="shrink-0 pt-0.5">{t('rates.upcoming', { date: formatDay(upcoming.startsOn) })}</span>
                  <Money amount={upcoming.amount} />
                </span>
              </Notice>
            )}

            {entries.length > 0 && (
              <button
                type="button"
                aria-expanded={historyOpen}
                aria-controls={historyId}
                onClick={() => rates.toggleHistory(part.id)}
                className="text-sm text-brand hover:underline"
              >
                {t('rates.history', { count: toPersianDigits(String(entries.length)) })}
              </button>
            )}
          </div>
        </div>
      </div>

      {historyOpen && entries.length > 0 && (
        <ol id={historyId} className="flex flex-col divide-y divide-line rounded-lg bg-subtle px-3">
          {entries.map((entry) => (
            <HistoryRow
              key={entry.id}
              entry={entry}
              state={entryState(entry, entries, on)}
              onCorrect={
                canAdd && !entry.isReplaced
                  ? () => rates.setEditing({ partId: part.id, startsOn: entry.startsOn })
                  : undefined
              }
            />
          ))}
        </ol>
      )}

      {/* Closed as soon as the part or the model is switched off, which would refuse the rate. */}
      {editing && canAdd && (
        <RateForm
          // A new form for each start date it opens with, so a correction starts clean.
          key={editing.startsOn ?? 'new'}
          productId={productId}
          part={part}
          entries={entries}
          on={on}
          startsOn={editing.startsOn}
          opensOn={editing.startsOn ?? rates.lastStartsOn ?? on}
          line={line}
          onSaved={(startsOn, corrected) => {
            // A correction opens on its entry's date; only a date chosen for a new rate is kept.
            if (!corrected) {
              rates.setLastStartsOn(startsOn);
            }
          }}
          onClose={() => rates.setEditing(null)}
          onHidden={() => rates.toggleHistory(part.id, true)}
        />
      )}
    </div>
  );
}

function HistoryRow({ entry, state, onCorrect }: { entry: RateEntry; state: EntryState; onCorrect?: () => void }) {
  const amount = <Money amount={entry.amount} muted={state === 'replaced' || state === 'past'} />;

  return (
    <li className="flex flex-wrap items-center gap-x-4 gap-y-1 py-2">
      {onCorrect ? (
        <button
          type="button"
          onClick={onCorrect}
          title={t('rates.correct')}
          className="-mx-2 rounded-md px-2 py-1 text-start hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand"
        >
          {amount}
          <span className="sr-only">{t('rates.correct')}</span>
        </button>
      ) : (
        <div className="py-1">{amount}</div>
      )}
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-body">
        <span>{t('rates.since', { date: formatDay(entry.startsOn) })}</span>
        <StatusBadge tone={stateTone[state]}>{t(`rates.state.${state}`)}</StatusBadge>
        <span className="text-xs text-muted">{t('rates.enteredOn', { date: formatDate(entry.enteredAt) })}</span>
      </div>
    </li>
  );
}

interface RateFormProps {
  productId: string;
  part: Part;
  entries: RateEntry[];
  on: string;
  /** Set when the form corrects an entry: its start date. */
  startsOn?: string;
  /** The day the form opens on: a corrected entry's, else the last new rate's, else today. */
  opensOn: string;
  /** The part's rate, which gets the focus back when the form closes. */
  line: RefObject<HTMLButtonElement | null>;
  onSaved: (startsOn: string, corrected: boolean) => void;
  onClose: () => void;
  /** Called when the saved rate is neither today's nor the next one, so only the history shows it. */
  onHidden: () => void;
}

function RateForm({
  productId,
  part,
  entries,
  on,
  startsOn: correcting,
  opensOn,
  line,
  onSaved,
  onClose,
  onHidden,
}: RateFormProps) {
  const queryClient = useQueryClient();
  const headingId = useId();
  const [digits, setDigits] = useState('');
  const [startsOn, setStartsOn] = useState(opensOn);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  const corrected = correctedBy(entries, startsOn);
  const current = inForceOn(entries, on);
  const year = toJalali(on).year;

  let hint: string | undefined;
  if (corrected) {
    hint = t('rates.form.corrects');
  } else if (startsOn > on) {
    hint = current ? t('rates.form.future') : t('rates.form.futureNoRate');
  } else if (startsOn < on && current && current.startsOn > startsOn) {
    hint = t('rates.form.superseded', { date: formatDay(current.startsOn) });
  } else if (startsOn < on) {
    hint = t('rates.form.past');
  }

  // The amount the new one is measured against: the one it corrects, else today's.
  const reference = corrected
    ? { label: t('rates.form.onThatDay'), amount: corrected.amount }
    : current && { label: t('rates.form.current'), amount: current.amount };

  // A zero too many, or Toman typed into the Rial field, is caught while it is typed (ADR 0031),
  // against today's rate; a correction against the rate before the corrected one, which may be the
  // very mistake being put right.
  const before = corrected && inForceBefore(entries, startsOn);
  const measure = corrected
    ? before && { name: t('rates.form.rateBefore'), amount: before.amount }
    : current && { name: t('rates.form.todaysRate'), amount: current.amount };
  const mistyped = measure && digits !== '' ? mistypedAmount(Number(digits), measure.amount) : null;

  async function save(event: FormEvent) {
    event.preventDefault();
    // The button waits for a digit, so an empty amount never gets here; a zero does.
    if (Number(digits) === 0) {
      setError(t('rates.form.amountZero'));
      return;
    }

    setBusy(true);
    setError(undefined);
    const refused = await attempt(
      () => ratesApi.add({ productId, partId: part.id, amount: Number(digits), startsOn }),
      () => undefined,
      'amount',
    );

    if (refused) {
      setError(refused);
      setBusy(false);
      return;
    }

    // The form closes on the refreshed rates, so the new rate is in place when it does.
    await queryClient.invalidateQueries({ queryKey: ratesKey(productId) });
    const fresh = entriesOf(queryClient.getQueryData<RateEntry[]>(rateHistoryKey(productId)) ?? [], part.id);
    const saved = correctedBy(fresh, startsOn);
    if (saved && saved.id !== inForceOn(fresh, on)?.id && saved.id !== upcomingRate(fresh, on)?.id) {
      onHidden();
    }

    onSaved(startsOn, correcting !== undefined);
    onClose();
  }

  function onKeyDown(event: KeyboardEvent<HTMLFormElement>) {
    // Escape in an open list closes the list, not the form.
    if (event.key === 'Escape' && !(event.target instanceof HTMLSelectElement) && !busy) {
      event.preventDefault();
      onClose();
    }
  }

  return (
    <InsetForm labelledBy={headingId} onSubmit={save} onKeyDown={onKeyDown} returnFocus={line}>
      <h3 id={headingId} className="font-bold">
        {t(corrected ? 'rates.form.correctTitle' : 'rates.form.title', { part: part.name })}
      </h3>

      {reference && (
        <div className="flex items-start gap-2 text-sm text-body">
          <span className="shrink-0 pt-0.5">{reference.label}</span>
          <Money amount={reference.amount} />
        </div>
      )}

      <AmountField
        label={t('rates.form.amount')}
        value={digits}
        onChange={(typed) => {
          setDigits(typed);
          setError(undefined);
        }}
        error={error}
        autoFocus
        disabled={busy}
      />

      {/* Always present, so a screen reader hears the warning when it appears. */}
      <div aria-live="polite">
        {mistyped && measure && (
          <Notice tone="warning">
            {t(mistyped === 'higher' ? 'rates.form.muchHigher' : 'rates.form.muchLower', { rate: measure.name })}
          </Notice>
        )}
      </div>

      <JalaliDateField
        label={t('rates.form.startsOn')}
        value={startsOn}
        onChange={setStartsOn}
        years={{ from: year - yearsBack, to: year + yearsAhead }}
        hint={hint}
        disabled={busy}
      />

      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={busy} disabled={digits === ''}>
          {t('rates.form.save')}
        </Button>
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('rates.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
