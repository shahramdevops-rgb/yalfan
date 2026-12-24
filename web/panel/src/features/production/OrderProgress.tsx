import { useQuery } from '@tanstack/react-query';
import { useId, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { ButtonLink, TextLink } from '../../shared/ui/Links';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { giveAddress } from './issueSteps';
import { orderChanged, ordersApi, type OrderDetails } from './ordersApi';
import {
  countsWith,
  countText,
  giveProblem,
  readCount,
  typedCount,
  type CountName,
  type OrderWrite,
  type PartRow,
} from './progress';
import { rateCardKey, ratesApi } from './ratesApi';

const digits = (value: number) => toPersianDigits(String(value));

/**
 * The order's progress (ADR 0042, "The screen"): «۳۰۰ سفارش، ۳۰۰ بریده، ۲۲۰ دوخته، ۱۸۰ آماده» in
 * four numbers, and each outside part's pieces under them. The cut and ready counts are typed by
 * tapping them, as a name is (no needless buttons); a closed order shows them read only. Each save
 * sends both counts, since one left out is cleared, through the page's line of saves, and says
 * which revisions it raised, so a count saved never drops the pieces typed below it.
 *
 * A part with pieces left is given out from its own row (2.12b, ADR 0003 points 28 to 34).
 */
export function OrderProgress({
  order,
  unsaved,
  write,
  onStale,
  onCountsSaved,
}: {
  order: OrderDetails;
  /** Pieces are typed below and not saved: work given out now would freeze the order at the old ones. */
  unsaved: boolean;
  write: OrderWrite;
  onStale: () => Promise<void>;
  /** The counts took the order from one revision to the next. */
  onCountsSaved: (from: number, to: number) => void;
}) {
  const { progress } = order;
  const editable = order.status === 'open';
  const titleId = useId();

  async function save(name: CountName, value: number | null): Promise<string | undefined> {
    try {
      await write(order.revision, async (revision, current) => {
        const next = await ordersApi.recordCounts(order.id, revision, countsWith(current.progress, name, value));
        onCountsSaved(revision, next.revision);
        return next;
      });
      return undefined;
    } catch (error) {
      if (toProblem(error).code === orderChanged) {
        // Someone else changed the order: the page says so above and shows it as it is now.
        await onStale();
        return undefined;
      }

      return refusalMessage(error, name);
    }
  }

  const giving = progress.parts.some((row) => giveProblem(order, row) === null);
  const rates = useQuery({
    queryKey: rateCardKey(order.product.id),
    queryFn: () => ratesApi.card(order.product.id),
    enabled: giving,
  });
  const rated = new Set(rates.data?.parts.filter((rate) => rate.amount != null).map((rate) => rate.part.id));

  const giveColumn: Column<PartRow> = {
    header: t('progress.columnGive'),
    place: 'end',
    cell: (row) => {
      if (giveProblem(order, row) !== null || rates.isPending) {
        return null;
      }

      if (unsaved) {
        return t('progress.saveFirst');
      }

      // Named with its part for a screen reader, which reads the links of a page on their own.
      const spoken = <span className="sr-only">{t('progress.partSpoken', { part: row.part.name })}</span>;
      // Rates that did not load refuse nothing here: the rate step reads the part's again.
      return rates.isError || rated.has(row.part.id) ? (
        <ButtonLink to={giveAddress('who', { order: order.id, part: row.part.id })} variant="secondary" inRow>
          {t('progress.give')}
          {spoken}
        </ButtonLink>
      ) : (
        <TextLink to={`/models/${order.product.id}`}>
          {t('issue.writeRate')} {spoken}
        </TextLink>
      );
    },
  };

  const edit = (name: CountName, field: string): CountEdit | undefined =>
    editable ? { field, save: (value) => save(name, value) } : undefined;

  return (
    <Card labelledBy={titleId}>
      <CardHeader
        id={titleId}
        title={t('progress.title')}
        hint={editable ? `${t('progress.hint')} ${t('progress.typeHint')}` : t('progress.hint')}
      />
      <dl className="grid grid-cols-2 gap-4 sm:grid-cols-4">
        <Count label={t('progress.ordered')} count={progress.ordered} />
        <Count label={t('progress.cut')} count={progress.cut} edit={edit('cut', t('progress.cutField'))} />
        <Count label={t('progress.sewn')} count={progress.sewn} />
        <Count label={t('progress.ready')} count={progress.ready} edit={edit('ready', t('progress.readyField'))} />
      </dl>
      <div className="flex flex-col gap-2">
        <h3 className="font-bold">{t('progress.parts')}</h3>
        <DataTable
          rows={progress.parts}
          columns={giving ? [...partColumns, giveColumn] : partColumns}
          rowKey={(row) => row.part.id}
          inactive={(row) => !row.part.isActive}
          label={t('progress.parts')}
          emptyText={t('progress.noParts')}
          wrapDetails
        />
      </div>
    </Card>
  );
}

interface CountEdit {
  /** The box's name while the count is typed in it. */
  field: string;
  /** Saves the count typed, or null when the box was emptied; answers the message to show when refused. */
  save: (count: number | null) => Promise<string | undefined>;
}

/** One of the four numbers: its word over it, and the number, typed by tapping it when `edit` is given. */
function Count({ label, count, edit }: { label: string; count: number | null; edit?: CountEdit }) {
  const labelId = useId();

  return (
    <div className="flex min-w-0 flex-col gap-1">
      <dt id={labelId} className="text-sm text-muted">
        {label}
      </dt>
      <dd className="text-2xl font-bold text-ink">
        {edit ? (
          <CountBox labelId={labelId} count={count} {...edit} />
        ) : count === null ? (
          <>
            <span aria-hidden>{t('progress.none')}</span>
            <span className="sr-only">{t('progress.noneSpoken')}</span>
          </>
        ) : (
          countText(count)
        )}
      </dd>
    </div>
  );
}

/**
 * A count typed where it stands: a tap turns it into a box, Enter or leaving it saves, Escape puts
 * the number back, and emptying the box clears the count (not typed yet, which is not 0). After
 * Enter or Escape the focus is on the number again, so the keyboard carries on from it.
 */
function CountBox({ labelId, count, field, save }: { labelId: string; count: number | null } & CountEdit) {
  const buttonId = useId();
  const errorId = useId();
  const button = useRef<HTMLButtonElement>(null);
  const [draft, setDraft] = useState<string | null>(null);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  // Escape removes the box, and a browser may report that as leaving it; that must not save.
  const cancelled = useRef(false);
  const refocus = useRef(false);

  useLayoutEffect(() => {
    if (draft === null && refocus.current) {
      refocus.current = false;
      button.current?.focus();
    }
  }, [draft]);

  function close() {
    setDraft(null);
    setError(undefined);
  }

  async function commit(text: string) {
    const typed = readCount(text);
    if (typed.kind === 'tooLarge') {
      refuse(t('progress.tooLarge'));
      return;
    }

    const value = typed.kind === 'none' ? null : typed.value;
    if (value === count) {
      close();
      return;
    }

    setBusy(true);
    const refused = await save(value);
    setBusy(false);
    if (refused) {
      refuse(refused);
    } else {
      close();
    }
  }

  /** A refusal keeps the box open with its message; the box keeps the focus Enter left in it. */
  function refuse(message: string) {
    refocus.current = false;
    setError(message);
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Enter') {
      event.preventDefault();
      if (!busy && draft !== null) {
        refocus.current = true;
        void commit(draft);
      }
    } else if (event.key === 'Escape') {
      event.preventDefault();
      cancelled.current = true;
      refocus.current = true;
      close();
    }
  }

  if (draft === null) {
    return (
      <button
        ref={button}
        id={buttonId}
        type="button"
        onClick={() => {
          cancelled.current = false;
          setDraft(count === null ? '' : String(count));
        }}
        title={t('list.renameHint')}
        aria-labelledby={`${labelId} ${buttonId}`}
        className={`-mx-2 rounded-md px-2 py-1 text-start hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand ${
          count === null ? 'text-base font-normal text-brand' : ''
        }`}
      >
        {count === null ? t('progress.notTyped') : countText(count)}
      </button>
    );
  }

  return (
    <div className="flex flex-col gap-1">
      <input
        value={toPersianDigits(draft)}
        onChange={(event) => setDraft(typedCount(event.target.value))}
        onKeyDown={onKeyDown}
        onBlur={() => {
          // Leaving the box saves, unless Escape took it away or a save from Enter is under way.
          if (!cancelled.current && !busy) {
            void commit(draft);
          }
        }}
        aria-label={field}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? errorId : undefined}
        readOnly={busy}
        inputMode="numeric"
        autoComplete="off"
        autoFocus
        className={`h-12 w-full max-w-40 rounded-lg border bg-surface px-3 text-xl font-bold outline-none focus:border-brand-line focus:ring-2 focus:ring-brand-glow ${
          error ? 'border-danger-line' : 'border-line-strong'
        }`}
      />
      {error && <FieldError id={errorId}>{error}</FieldError>}
    </div>
  );
}

/** A count on a phone's card, with its word; a part's zeros are left out of its line. */
const spelled = (key: Parameters<typeof t>[0], value: number) =>
  value === 0 ? null : t(key, { count: digits(value) });

/** What is still with the contractors, with the pieces of it sent back to be fixed and the late ones. */
function Out({ row, card = false }: { row: PartRow; card?: boolean }) {
  const count = digits(row.out);
  const text =
    row.rework > 0
      ? t(card ? 'progress.outWithRework' : 'progress.withRework', { count, rework: digits(row.rework) })
      : card
        ? t('progress.out', { count })
        : count;

  return (
    <span className="inline-flex flex-wrap items-center gap-x-2 gap-y-1">
      <span>{text}</span>
      {row.late > 0 && <StatusBadge tone="warning">{t('progress.late', { count: digits(row.late) })}</StatusBadge>}
    </span>
  );
}

const partColumns: Column<PartRow>[] = [
  { header: t('progress.columnPart'), place: 'title', cell: (row) => row.part.name },
  {
    header: t('progress.columnGiven'),
    place: 'detail',
    cell: (row) => digits(row.given),
    cardCell: (row) => spelled('progress.given', row.given),
  },
  {
    header: t('progress.columnLeft'),
    place: 'detail',
    cell: (row) => digits(row.left),
    cardCell: (row) => spelled('progress.left', row.left),
  },
  {
    header: t('progress.columnOut'),
    place: 'detail',
    cell: (row) => <Out row={row} />,
    cardCell: (row) => (row.out === 0 ? null : <Out row={row} card />),
  },
  {
    header: t('progress.columnAccepted'),
    place: 'detail',
    cell: (row) => digits(row.accepted),
    cardCell: (row) => spelled('progress.accepted', row.accepted),
  },
  {
    header: t('progress.columnRejected'),
    place: 'detail',
    cell: (row) => digits(row.rejected),
    cardCell: (row) => spelled('progress.rejected', row.rejected),
  },
];
