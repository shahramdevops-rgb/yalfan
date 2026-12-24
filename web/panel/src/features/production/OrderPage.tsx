import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState, type FormEvent } from 'react';
import { useParams } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { inTurn } from '../../shared/api/serialWrites';
import { formatDate } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader, FormCard } from '@yalfan/shared/ui/Card';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { FormActions } from '../../shared/ui/Form';
import { TextLink } from '../../shared/ui/Links';
import { Notice } from '@yalfan/shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { Switch } from '../../shared/ui/Switch';
import { toast } from '../../shared/ui/toasts';
import { productKey, productsApi, type ProductDetails } from '../catalog/productsApi';
import { OrderPieces, OrderTotal } from './OrderFields';
import { modelTitle, noSize, orderLines, piecesChanged, piecesOf, sizeBoxes, tooMany, type Pieces } from './orderForm';
import { isAboutPieces, orderChanged, orderKey, orderSearchesKey, ordersApi, type OrderDetails } from './ordersApi';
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

/**
 * One production order (ADR 0034): its number, model and state, with a switch that closes it and
 * opens it again (decided 1405/09/08 with 2.1b's plan: undone by switching back, so no question
 * first); until work is given out of it, its pieces in a form; from then on, or once closed, the same
 * read only. Every save sends the revision the page was showing; one refused because someone else saved first says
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
  const isOpen = order.status === 'open';
  // Its pieces are still typed; a started order's, or a closed one's, are shown read only.
  const typing = isOpen && !order.isStarted;
  const product = useQuery({
    queryKey: productKey(order.product.id),
    queryFn: () => productsApi.get(order.product.id),
    // Read only pieces need no sizes of the model.
    enabled: typing,
  });

  const [busy, setBusy] = useState(false);
  const [switchError, setSwitchError] = useState<string | null>(null);
  // Kept here, above the form, which is drawn anew from the order as it is now.
  const [staleNote, setStaleNote] = useState(false);
  // The revisions the page's own counts raised, across which the pieces' form stays as typed.
  const [countsRaised, setCountsRaised] = useState<FormRevisions>(() => new Map());
  // The form whose pieces are typed and not saved; the one drawn after it starts from the order as saved.
  const [unsavedForm, setUnsavedForm] = useState<number | null>(null);
  const form = formRevision(countsRaised, order.revision);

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
        unsaved={typing && unsavedForm === form}
        write={write}
        onStale={stale}
        onCountsSaved={(from, to) => setCountsRaised((kept) => keepForm(kept, from, to))}
      />

      {!typing ? (
        <Contents order={order} />
      ) : product.isPending ? (
        <ListSkeleton rows={4} />
      ) : product.isError ? (
        <LoadError error={product.error} onRetry={() => void product.refetch()} />
      ) : (
        // Drawn anew from each revision, so what is typed always starts from the order as saved,
        // except the revisions the page's own counts raised, which change nothing of the pieces.
        <OrderForm
          key={form}
          order={order}
          product={product.data}
          write={write}
          onStale={stale}
          onUnsaved={(unsaved) => setUnsavedForm(unsaved ? form : null)}
        />
      )}
    </div>
  );
}

/**
 * The saves of one order's page, one after another, each sent from the revision its change was
 * made from, moved on by the page's own saves since and by nothing else (`revisionToSend`): the
 * counts, the pieces and the switch each raise the order's revision, and none of them must look to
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
  pieces?: string;
  form?: string;
}

function OrderForm({
  order,
  product,
  write,
  onStale,
  onUnsaved,
}: {
  order: OrderDetails;
  product: ProductDetails;
  write: OrderWrite;
  onStale: () => Promise<void>;
  /** Whether the pieces typed differ from the order's own, said at each key. */
  onUnsaved: (unsaved: boolean) => void;
}) {
  // The revision the pieces were drawn from: what is typed is a change from it, also once the page's
  // own counts have raised the order's revision since (`useOrderWrites`).
  const [drawnFrom] = useState(order.revision);
  const boxes = sizeBoxes(product, order.lines);

  const [pieces, setPieces] = useState<Pieces>(() => piecesOf(order.lines));
  const [errors, setErrors] = useState<Errors>({});
  const [saving, setSaving] = useState(false);

  const lines = orderLines(pieces, boxes);
  const over = new Set(tooMany(pieces));

  async function submit(event: FormEvent) {
    event.preventDefault();
    const found: Errors = {};
    if (lines.length === 0) {
      found.pieces = t('order.piecesMissing');
    }

    setErrors(found);
    if (Object.keys(found).length > 0 || over.size > 0) {
      return;
    }

    setSaving(true);
    try {
      await write(drawnFrom, (revision) => ordersApi.change(order.id, revision, { lines }));
      toast(t('order.saved', { number: digits(order.number) }));
      // A save that changed nothing keeps the revision, so this form stays and must be free again.
      setSaving(false);
    } catch (error) {
      setSaving(false);
      const { code, errors: fields } = toProblem(error);
      if (code === orderChanged) {
        await onStale();
      } else if (isAboutPieces(code, fields)) {
        setErrors({ pieces: refusalMessage(error, fields?.find((each) => each.field.startsWith('lines'))?.field) });
      } else {
        setErrors({ form: refusalMessage(error) });
      }
    }
  }

  return (
    <FormCard onSubmit={submit} gap={8}>
      <OrderPieces
        boxes={boxes}
        pieces={pieces}
        onChange={(next) => {
          setPieces(next);
          onUnsaved(piecesChanged(next, boxes, order.lines));
          setErrors((before) => ({ ...before, pieces: undefined }));
        }}
        tooMany={over}
        error={errors.pieces}
      />
      <FormActions>
        {boxes.length > 1 && <OrderTotal lines={lines} />}
        {errors.form && <Notice tone="danger">{errors.form}</Notice>}
        <Button type="submit" busy={saving} className="self-start">
          {t('order.save')}
        </Button>
      </FormActions>
    </FormCard>
  );
}

const lineColumns: Column<Line>[] = [
  { header: t('order.columnSize'), place: 'title', cell: (line) => line.size?.name ?? t('order.noSize') },
  { header: t('order.columnPieces'), place: 'end', cell: (line) => digits(line.quantity) },
];

/**
 * An order's pieces, read only: once work was given out of it they no longer change (ADR 0003 point
 * 11), and a closed one is opened again to be changed. A model without sizes has one number, which
 * needs no table.
 */
function Contents({ order }: { order: OrderDetails }) {
  const hasSizes = order.lines.some((line) => line.size);

  return (
    <Card gap={4}>
      <CardHeader
        title={t('order.contents')}
        hint={order.status === 'open' && order.isStarted ? t('order.startedNote') : undefined}
      />
      {hasSizes ? (
        <>
          <DataTable
            rows={order.lines}
            columns={lineColumns}
            rowKey={(line) => line.size?.id ?? noSize}
            label={t('order.contents')}
            emptyText={t('order.noneYet')}
          />
          <OrderTotal lines={order.lines} />
        </>
      ) : (
        <p className="text-base text-ink">{t('orders.pieces', { pieces: digits(order.totalQuantity) })}</p>
      )}
    </Card>
  );
}
