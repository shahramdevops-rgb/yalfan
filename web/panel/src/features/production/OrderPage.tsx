import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState, type FormEvent } from 'react';
import { useParams } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { inTurn } from '../../shared/api/serialWrites';
import { dayInTehran, formatDate, formatDay, formatWeekdayDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader, FormCard } from '@yalfan/shared/ui/Card';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { FormActions, FormFields } from '../../shared/ui/Form';
import { TextLink } from '../../shared/ui/Links';
import { Notice } from '@yalfan/shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { Switch } from '../../shared/ui/Switch';
import { toast } from '../../shared/ui/toasts';
import { productKey, productsApi, type ProductDetails } from '../catalog/productsApi';
import { DueDaysField, OrderBags } from './OrderFields';
import {
  bagGroups,
  daysLeft,
  dueFromDays,
  isLate,
  modelTitle,
  orderLines,
  piecesOf,
  tooMany,
  type Pieces,
} from './orderForm';
import { orderChanged, orderKey, orderSearchesKey, ordersApi, type OrderDetails } from './ordersApi';
import { OrderProgress } from './OrderProgress';
import {
  formRevision,
  keepForm,
  recordRaised,
  revisionToSend,
  type FormRevisions,
  type OrderWrite,
  type RaisedRevisions,
} from './progress';

type Line = OrderDetails['lines'][number];

const digits = (value: number) => toPersianDigits(String(value));

const back = { to: '/orders', label: t('orders.back') };

/** «جمع: ۲۵۰ عدد در ۲ کیف». */
const totalText = (lines: readonly { quantity: number }[]) =>
  t('order.total', { pieces: digits(lines.reduce((sum, line) => sum + line.quantity, 0)), bags: digits(lines.length) });

/**
 * One production order (ADR 0034): its number, model and state, with a switch that closes it and
 * opens it again (decided 1405/09/08 with 2.1b's plan: undone by switching back, so no question
 * first); while open, its bags and due date in one form; once closed, the same read only. Every
 * save sends the revision the page was showing; one refused because someone else saved first says
 * so and shows the order as it is now (Q.13).
 */
export function OrderPage() {
  const { id = '' } = useParams();
  const order = useQuery({ queryKey: orderKey(id), queryFn: () => ordersApi.get(id) });

  if (order.isPending) {
    return <ListSkeleton rows={6} />;
  }

  if (order.isError) {
    const missing = toProblem(order.error).code === 'production.order_not_found';
    return (
      <div className="flex max-w-3xl flex-col gap-4">
        <PageHeader back={back} />
        {missing ? (
          <p className="text-body">{t('order.notFound')}</p>
        ) : (
          <LoadError error={order.error} onRetry={() => void order.refetch()} />
        )}
      </div>
    );
  }

  // Keyed by the order, so nothing typed for one order carries over to another.
  return <OrderView key={order.data.id} order={order.data} reload={() => order.refetch()} />;
}

function OrderView({ order, reload }: { order: OrderDetails; reload: () => Promise<unknown> }) {
  const queryClient = useQueryClient();
  const today = dayInTehran();
  const isOpen = order.status === 'open';
  const product = useQuery({
    queryKey: productKey(order.product.id),
    queryFn: () => productsApi.get(order.product.id),
    // A started order's bags are shown read only, so its model's bags are not needed.
    enabled: isOpen && !order.isStarted,
  });

  const [busy, setBusy] = useState(false);
  const [switchError, setSwitchError] = useState<string | null>(null);
  // Kept here, above the form, which is drawn anew from the order as it is now.
  const [staleNote, setStaleNote] = useState(false);
  // The revisions the page's own counts raised, across which the bags' form stays as typed.
  const [countsRaised, setCountsRaised] = useState<FormRevisions>(() => new Map());

  function saved(next: OrderDetails) {
    queryClient.setQueryData(orderKey(next.id), next);
    void queryClient.invalidateQueries({ queryKey: orderSearchesKey });
    setStaleNote(false);
  }

  const write = useOrderWrites(order.id, saved);

  async function stale() {
    setStaleNote(true);
    await reload();
  }

  async function setOpen(open: boolean) {
    setBusy(true);
    setSwitchError(null);
    try {
      await write(order.revision, (revision) => ordersApi.setOpen(order.id, revision, open));
    } catch (error) {
      if (toProblem(error).code === orderChanged) {
        await stale();
      } else {
        setSwitchError(refusalMessage(error));
      }
    } finally {
      setBusy(false);
    }
  }

  const number = digits(order.number);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader back={back} />

      <Card gap={4}>
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-2xl font-bold">{t('order.title', { number })}</h1>
          {!isOpen && <StatusBadge>{t('orders.closed')}</StatusBadge>}
          {isLate(order, today) && <StatusBadge tone="warning">{t('orders.late')}</StatusBadge>}
        </div>
        <div className="flex flex-col gap-1">
          <p className="flex flex-wrap items-center gap-2 text-body">
            {t('order.modelOf')}
            <TextLink to={`/models/${order.product.id}`}>{modelTitle(order.product)}</TextLink>
            {!order.product.isActive && <StatusBadge>{t('list.inactive')}</StatusBadge>}
          </p>
          <p className="text-sm text-muted">
            {t('order.openedOn', { date: formatDate(order.openedAt) })}
            {order.closedAt && `${t('list.separator')}${t('order.closedOn', { date: formatDate(order.closedAt) })}`}
          </p>
        </div>
        <div className="flex items-center gap-3">
          <Switch
            checked={isOpen}
            onChange={(open) => void setOpen(open)}
            label={t('order.openLabel', { number })}
            disabled={busy}
          />
          <span className="text-base text-ink-soft" aria-hidden>
            {t('order.isOpen')}
          </span>
        </div>
        {switchError && <Notice tone="danger">{switchError}</Notice>}
        {staleNote && <Notice tone="warning">{t('order.changedNote')}</Notice>}
        {!isOpen && <Notice tone="warning">{t('order.closedNote')}</Notice>}
      </Card>

      <OrderProgress
        order={order}
        write={write}
        onStale={stale}
        onCountsSaved={(from, to) => setCountsRaised((kept) => keepForm(kept, from, to))}
      />

      {!isOpen ? (
        <ClosedContents order={order} />
      ) : order.isStarted ? (
        // Keyed as the bags' form is, so a due date typed stays across the page's own counts.
        <StartedContents key={formRevision(countsRaised, order.revision)} order={order} write={write} onStale={stale} />
      ) : product.isPending ? (
        <ListSkeleton rows={4} />
      ) : product.isError ? (
        <LoadError error={product.error} onRetry={() => void product.refetch()} />
      ) : (
        // Drawn anew from each revision, so what is typed always starts from the order as saved,
        // except the revisions the page's own counts raised, which change nothing of the bags.
        <OrderForm
          key={formRevision(countsRaised, order.revision)}
          order={order}
          product={product.data}
          write={write}
          onStale={stale}
        />
      )}
    </div>
  );
}

/**
 * The saves of one order's page, one after another, each sent from the revision its change was
 * made from, moved on by the page's own saves since and by nothing else (`revisionToSend`): the
 * counts, the bags and the switch each raise the order's revision, and none of them must look to
 * the next as someone else's change. Each answer is stored by `saved` before the next save starts.
 */
function useOrderWrites(id: string, saved: (next: OrderDetails) => void): OrderWrite {
  const queryClient = useQueryClient();
  const queue = useRef<Promise<unknown>>(Promise.resolve());
  const raised = useRef<RaisedRevisions>(new Map());

  // The queue and the revisions are reached only when a change is sent, never while the page draws.
  return (from, send) =>
    inTurn(queue, async () => {
      const revision = revisionToSend(raised.current, from);
      // The page draws only once the order is loaded, so a save never comes before it.
      const current = queryClient.getQueryData<OrderDetails>(orderKey(id)) as OrderDetails;
      const next = await send(revision, current);
      recordRaised(raised.current, revision, next.revision);
      saved(next);
      return next;
    });
}

interface Errors {
  bags?: string;
  days?: string;
  form?: string;
}

/**
 * The days box of an order's form: the days left to its due date, a hint saying the day they fall
 * on, and the due date to send. A due date not touched is sent as it was saved, not counted again
 * from today: a page left open overnight would otherwise move it by a day.
 */
function useDueDays(order: OrderDetails) {
  const today = dayInTehran();
  const [days, setDays] = useState(() => daysLeft(order.dueOn, today));
  const [touched, setTouched] = useState(false);
  const due = dueFromDays(days, today);
  const savedDue = order.dueOn ?? null;

  function hint(): string {
    if (touched) {
      return due.kind === 'day'
        ? t('order.dueOn', { date: formatWeekdayDay(due.day) })
        : due.kind === 'none'
          ? t('order.dueOptional')
          : t('order.dueRange');
    }

    if (!savedDue) {
      return t('order.dueOptional');
    }

    return savedDue < today
      ? t('order.duePassed', { date: formatDay(savedDue) })
      : t('order.dueOn', { date: formatWeekdayDay(savedDue) });
  }

  return {
    days,
    change: (next: string) => {
      setDays(next);
      setTouched(true);
    },
    hint,
    outOfRange: touched && due.kind === 'outOfRange',
    dueOn: touched ? (due.kind === 'day' ? due.day : null) : savedDue,
  };
}

function OrderForm({
  order,
  product,
  write,
  onStale,
}: {
  order: OrderDetails;
  product: ProductDetails;
  write: OrderWrite;
  onStale: () => Promise<void>;
}) {
  // The revision the bags were drawn from: what is typed is a change from it, also once the page's
  // own counts have raised the order's revision since (`useOrderWrites`).
  const [drawnFrom] = useState(order.revision);
  const onOrder = new Set(order.lines.map((line) => line.variantId));
  const groups = bagGroups(product.variants, product.isActive, onOrder);
  const bagIds = groups.flatMap((group) => group.bags.map((bag) => bag.id));

  const [pieces, setPieces] = useState<Pieces>(() => piecesOf(order.lines));
  const due = useDueDays(order);
  const [errors, setErrors] = useState<Errors>({});
  const [saving, setSaving] = useState(false);

  const lines = orderLines(pieces, bagIds);
  const over = new Set(tooMany(pieces));

  async function submit(event: FormEvent) {
    event.preventDefault();
    const found: Errors = {};
    if (lines.length === 0) {
      found.bags = t('order.bagsMissing');
    }

    if (due.outOfRange) {
      found.days = t('order.dueRange');
    }

    setErrors(found);
    if (Object.keys(found).length > 0 || over.size > 0) {
      return;
    }

    const dueOn = due.dueOn;
    setSaving(true);
    try {
      await write(drawnFrom, (revision) => ordersApi.change(order.id, revision, { lines, dueOn }));
      toast(t('order.saved', { number: digits(order.number) }));
      // A save that changed nothing keeps the revision, so this form stays and must be free again.
      setSaving(false);
    } catch (error) {
      setSaving(false);
      const { code, errors: fields } = toProblem(error);
      if (code === orderChanged) {
        await onStale();
      } else if (code === 'production.due_date_past') {
        setErrors({ days: refusalMessage(error) });
      } else if (code.startsWith('production.order_') || fields?.some((each) => each.field.startsWith('lines'))) {
        setErrors({ bags: refusalMessage(error, fields?.find((each) => each.field.startsWith('lines'))?.field) });
      } else {
        setErrors({ form: refusalMessage(error) });
      }
    }
  }

  return (
    <FormCard onSubmit={submit} gap={8}>
      <OrderBags
        groups={groups}
        modelIsActive={product.isActive}
        pieces={pieces}
        onChange={(next) => {
          setPieces(next);
          setErrors((before) => ({ ...before, bags: undefined }));
        }}
        tooMany={over}
        error={errors.bags}
      />
      <FormFields>
        <DueDaysField days={due.days} onChange={due.change} hint={due.hint()} error={errors.days} />
      </FormFields>
      <FormActions>
        <p className="text-sm text-body" aria-live="polite">
          {lines.length === 0 ? t('order.noneYet') : totalText(lines)}
        </p>
        {errors.form && <Notice tone="danger">{errors.form}</Notice>}
        <Button type="submit" busy={saving} className="self-start">
          {t('order.save')}
        </Button>
      </FormActions>
    </FormCard>
  );
}

const bagName = (line: Line) =>
  [line.colour.name, line.size?.name].filter((part): part is string => !!part).join(t('list.separator'));

const lineColumns: Column<Line>[] = [
  { header: t('order.columnBag'), place: 'title', cell: bagName },
  { header: t('order.columnFabric'), place: 'detail', cell: (line) => line.fabric.name },
  { header: t('order.columnPieces'), place: 'end', cell: (line) => digits(line.quantity) },
];

/**
 * A started order (ADR 0003 point 11): work was issued from it, so its bags are shown read only,
 * as a closed order's, and only its due date is typed, in a form saved through the page's one line
 * of saves (ADR 0042 points 12 and 13). The bags are sent back as they are, which the API takes.
 */
function StartedContents({
  order,
  write,
  onStale,
}: {
  order: OrderDetails;
  write: OrderWrite;
  onStale: () => Promise<void>;
}) {
  const [drawnFrom] = useState(order.revision);
  const due = useDueDays(order);
  const [errors, setErrors] = useState<Errors>({});
  const [saving, setSaving] = useState(false);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (due.outOfRange) {
      setErrors({ days: t('order.dueRange') });
      return;
    }

    setErrors({});
    const lines = order.lines.map((line) => ({ variantId: line.variantId, quantity: line.quantity }));
    setSaving(true);
    try {
      await write(drawnFrom, (revision) => ordersApi.change(order.id, revision, { lines, dueOn: due.dueOn }));
      toast(t('order.saved', { number: digits(order.number) }));
      setSaving(false);
    } catch (error) {
      setSaving(false);
      const { code } = toProblem(error);
      if (code === orderChanged) {
        await onStale();
      } else if (code === 'production.due_date_past') {
        setErrors({ days: refusalMessage(error) });
      } else {
        setErrors({ form: refusalMessage(error) });
      }
    }
  }

  return (
    <FormCard onSubmit={submit} gap={6}>
      <CardHeader title={t('order.contents')} hint={t('order.startedNote')} />
      <DataTable
        rows={order.lines}
        columns={lineColumns}
        rowKey={(line) => line.variantId}
        label={t('order.lines')}
        emptyText={t('order.noneYet')}
      />
      <p className="text-sm text-body">{totalText(order.lines)}</p>
      <FormFields>
        <DueDaysField days={due.days} onChange={due.change} hint={due.hint()} error={errors.days} />
      </FormFields>
      <FormActions>
        {errors.form && <Notice tone="danger">{errors.form}</Notice>}
        <Button type="submit" busy={saving} className="self-start">
          {t('order.saveDue')}
        </Button>
      </FormActions>
    </FormCard>
  );
}

/** A closed order's bags and due date, read only: it is opened again to be changed. */
function ClosedContents({ order }: { order: OrderDetails }) {
  return (
    <Card gap={4}>
      <CardHeader title={t('order.contents')} />
      <DataTable
        rows={order.lines}
        columns={lineColumns}
        rowKey={(line) => line.variantId}
        label={t('order.lines')}
        emptyText={t('order.noneYet')}
      />
      <p className="text-sm text-body">
        {totalText(order.lines)}
        {t('list.separator')}
        {order.dueOn ? t('orders.due', { date: formatDay(order.dueOn) }) : t('orders.noDue')}
      </p>
    </Card>
  );
}
