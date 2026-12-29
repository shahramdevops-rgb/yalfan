import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useLayoutEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { Navigate, useNavigate, useSearchParams } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { refusalMessage } from '../../shared/api/refusal';
import { formatDate, formatTime, formatWeekdayDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { payOf } from '@yalfan/shared/format/money';
import { t, type MessageKey } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader, FormCard } from '@yalfan/shared/ui/Card';
import { focusVisible } from '../../shared/ui/focusVisible';
import { FormActions } from '../../shared/ui/Form';
import { ButtonLink, TextLink } from '../../shared/ui/Links';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { SearchPicker } from '../../shared/ui/SearchPicker';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { CheckCounts } from './CheckCounts';
import { jobTitle } from './issueSteps';
import { OpenWorkTable } from './OpenWorkTable';
import {
  countsOf,
  countsText,
  missingCounts,
  noCounts,
  readReceive,
  receiveAddress,
  receiveStep,
  receiveSteps,
  staysText,
  staysWith,
  totalOf,
  workItems,
  workOrderAddress,
  type CheckCount,
  type ReceiveStep,
} from './receiveSteps';
import { StepBar } from './StepBar';
import { useOthersChanges } from '../../shared/ui/useOthersChanges';
import {
  keepWorkOrder,
  openWorkKey,
  openWorkOrdersKey,
  workOrderChanged,
  workOrderKey,
  workOrdersApi,
  type OpenWorkOrder,
  type WorkOrderDetails,
} from './workOrdersApi';

const digits = (value: number) => toPersianDigits(String(value));

const stepNames: Record<ReceiveStep, MessageKey> = {
  who: 'receive.step.who',
  which: 'receive.step.which',
  count: 'receive.step.count',
};

/**
 * Receiving work (task 2.9b, ADR 0035), as drawn in 2.0 and chosen by the owner: «چه کسی کار آورده؟»,
 * «کدام برگهٔ کار را آورده؟», «چند تا آورده؟», then a page that says what was recorded. The choices so far
 * are in the address, as issuing keeps them; the counts typed never are, so nothing is recorded
 * from an address alone.
 */
export function ReceivePage() {
  const [params] = useSearchParams();
  const address = readReceive(params);

  if (address.workOrder && address.recorded !== null) {
    return <RecordedPage key={address.workOrder} id={address.workOrder} delivery={address.recorded} />;
  }

  switch (receiveStep(address)) {
    case 'who':
      return <WhoStep />;
    case 'which':
      return <WhichStep key={address.contractor} contractor={address.contractor ?? ''} />;
    case 'count':
      return <CountStep key={address.workOrder} id={address.workOrder ?? ''} />;
  }
}

/** The top of a step: what the page is, the step it is on, and the way back to the step before. */
function StepFrame({
  step,
  back,
  children,
}: {
  step: ReceiveStep;
  back?: { to: string; label: string };
  children: ReactNode;
}) {
  const index = receiveSteps.indexOf(step);
  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader
        title={t('receive.title')}
        hint={t('issue.step', {
          step: digits(index + 1),
          count: digits(receiveSteps.length),
          name: t(stepNames[step]),
        })}
        back={back}
      />
      <StepBar index={index} count={receiveSteps.length} />
      {children}
    </div>
  );
}

/**
 * Step 1, «چه کسی کار آورده؟»: the contractors with work, switched-off ones too (their pieces are sewn,
 * ADR 0035 question 4), found by name, or a work order found by the number on his slip, which goes
 * straight to its counts (decided on the plan of 2.9b). About forty, so they are found in the page.
 */
function WhoStep() {
  const navigate = useNavigate();
  const [query, setQuery] = useState('');
  const work = useQuery({ queryKey: openWorkKey, queryFn: workOrdersApi.openWork });
  const items = work.data ? workItems(work.data, query) : [];

  return (
    <StepFrame step="who">
      {isReading(work) ? (
        <ListSkeleton rows={4} />
      ) : work.isError ? (
        <LoadError error={work.error} onRetry={() => void work.refetch()} />
      ) : (
        <Card gap={4}>
          <SearchPicker
            label={t('receive.who')}
            query={query}
            onQueryChange={setQuery}
            items={items}
            chosen={null}
            onPick={(item) => {
              const picked = items.find((each) => each.id === item?.id);
              if (picked) {
                void navigate(picked.to);
              }
            }}
            emptyText={query.trim() ? t('receive.notFound', { search: query.trim() }) : t('receive.nobody')}
            hint={t('receive.whoHint')}
            autoFocus
          />
        </Card>
      )}
    </StepFrame>
  );
}

/**
 * Step 2, «کدام برگهٔ کار را آورده؟»: his work orders with pieces with him, the one due first at the top,
 * then those all back and not settled, greyed, which open their page (decided on the plan of 2.9b:
 * a wrong check of theirs is found there). The focus goes to the first, so the keyboard picks it
 * with Enter.
 */
function WhichStep({ contractor }: { contractor: string }) {
  const open = useQuery({ queryKey: openWorkOrdersKey(contractor), queryFn: () => workOrdersApi.open(contractor) });
  const box = useRef<HTMLDivElement>(null);
  const reading = isReading(open);

  useLayoutEffect(() => {
    if (!reading) {
      focusVisible(box.current, 'a');
    }
  }, [reading]);

  const back = { to: receiveAddress.who, label: t('issue.back') };
  if (open.isPending || reading) {
    return (
      <StepFrame step="which" back={back}>
        <ListSkeleton rows={4} />
      </StepFrame>
    );
  }

  if (open.isError) {
    return (
      <StepFrame step="which" back={back}>
        {toProblem(open.error).code === 'production.contractor_not_found' ? (
          <p className="text-body">{t('issue.missing')}</p>
        ) : (
          <LoadError error={open.error} onRetry={() => void open.refetch()} />
        )}
      </StepFrame>
    );
  }

  const { contractor: him, workOrders, finished } = open.data;
  const title = t('receive.whichTitle', { name: him.fullName });
  const link = (row: OpenWorkOrder) => (row.outstanding > 0 ? receiveAddress.count(row.id) : workOrderAddress(row.id));

  return (
    <StepFrame step="which" back={back}>
      <div ref={box}>
        <Card gap={4}>
          <CardHeader
            title={title}
            hint={finished.length > 0 ? t('receive.whichHintFinished') : t('receive.whichHint')}
          />
          <OpenWorkTable
            rows={[...workOrders, ...finished]}
            label={title}
            rowLink={link}
            emptyText={t('receive.none', { name: him.fullName })}
          />
        </Card>
      </div>
    </StepFrame>
  );
}

/**
 * Step 3, «چند تا آورده؟»: the work order read afresh, so its pieces are today's, and its three counts.
 * One with nothing with him (all back, cancelled or settled meanwhile) says so instead.
 */
function CountStep({ id }: { id: string }) {
  const workOrder = useQuery({ queryKey: workOrderKey(id), queryFn: () => workOrdersApi.get(id) });
  const onlyKept = useOnlyKept(workOrder, id);

  if (workOrder.isPending || isReading(workOrder)) {
    return (
      <StepFrame step="count">
        <ListSkeleton rows={4} />
      </StepFrame>
    );
  }

  if (!workOrder.data || onlyKept) {
    return (
      <StepFrame step="count" back={{ to: receiveAddress.who, label: t('issue.back') }}>
        {toProblem(workOrder.error).code === 'production.work_order_not_found' ? (
          <p className="text-body">{t('workOrder.notFound')}</p>
        ) : (
          <LoadError error={workOrder.error} onRetry={() => void workOrder.refetch()} />
        )}
      </StepFrame>
    );
  }

  return <CountView workOrder={workOrder.data} reload={() => workOrder.refetch()} />;
}

function CountView({ workOrder, reload }: { workOrder: WorkOrderDetails; reload: () => Promise<unknown> }) {
  const others = useOthersChanges(workOrder.revision);
  const name = workOrder.contractor.fullName;

  return (
    <StepFrame
      step="count"
      back={{ to: receiveAddress.which(workOrder.contractor.id), label: t('receive.toList', { name }) }}
    >
      {others.changed && (
        <div role="alert">
          <ChangedNotice workOrder={workOrder} />
        </div>
      )}
      {workOrder.outstanding > 0 ? (
        // Drawn anew, empty, from each revision: the counts were counted against the old pieces.
        <CountForm
          key={workOrder.revision}
          workOrder={workOrder}
          onSaved={others.saved}
          onStale={async () => {
            others.refused();
            await reload();
          }}
        />
      ) : (
        <div className="flex flex-col items-start gap-2">
          <Notice tone="warning">{t('receive.nothingOut', { name })}</Notice>
          <TextLink to={workOrderAddress(workOrder.id)}>
            {t('receive.toWorkOrder', { number: digits(workOrder.number) })}
          </TextLink>
        </div>
      )}
    </StepFrame>
  );
}

/**
 * The work order changed while its counts were being typed: by someone else, or by this very page,
 * when a save was recorded and its answer was lost on the line. So it never says that nothing was
 * recorded; it shows the last delivery that is, or the same pieces could be counted twice.
 */
function ChangedNotice({ workOrder }: { workOrder: WorkOrderDetails }) {
  const last = workOrder.deliveries.findLast((row) => row.kind === 'check' && row.reversedBy === null);
  return (
    <Notice tone="warning">
      {t('receive.changed')}
      {last && (
        <span className="mt-1 block">
          {t('receive.lastCheck', {
            date: formatDate(last.recordedAt),
            time: formatTime(last.recordedAt),
            counts: countsText(last),
          })}
        </span>
      )}
    </Notice>
  );
}

/**
 * The three counts of what he brought, for the whole work order (ADR 0035). What goes to his account
 * and what stays with him are said before the save, and the button says what it records (ADR 0023);
 * no question is asked, because one asked every time is pressed through unread (decided on the plan
 * of 2.9b).
 */
function CountForm({
  workOrder,
  onSaved,
  onStale,
}: {
  workOrder: WorkOrderDetails;
  /** The revision the save answered, before the page goes on. */
  onSaved: (revision: number) => void;
  onStale: () => Promise<void>;
}) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [typed, setTyped] = useState(noCounts);
  const [missing, setMissing] = useState<readonly CheckCount[]>([]);
  const [error, setError] = useState<{ counts?: string; form?: string }>({});
  const [busy, setBusy] = useState(false);

  const name = workOrder.contractor.fullName;
  const out = workOrder.outstanding;
  const counts = countsOf(typed);
  const total = totalOf(counts);
  const over = total > out;
  const ready = missingCounts(typed).length === 0 && total > 0 && !over;

  async function submit(event: FormEvent) {
    event.preventDefault();
    const notTyped = missingCounts(typed);
    setMissing(notTyped);
    setError({ counts: notTyped.length === 0 && total === 0 ? t('receive.empty') : undefined });
    if (!ready) {
      return;
    }

    setBusy(true);
    try {
      const next = await workOrdersApi.deliver(workOrder.id, workOrder.revision, counts);
      onSaved(next.revision);
      keepWorkOrder(queryClient, next);
      // The row just written is the last: they come in the order they were written.
      const recorded = next.deliveries[next.deliveries.length - 1]!.number;
      void navigate(receiveAddress.recorded(next.id, recorded), { replace: true, flushSync: true });
    } catch (refused) {
      setBusy(false);
      const { code } = toProblem(refused);
      if (code === workOrderChanged) {
        await onStale();
      } else if (code.startsWith('production.delivery_')) {
        setError({ counts: refusalMessage(refused) });
      } else {
        setError({ form: refusalMessage(refused) });
      }
    }
  }

  return (
    <FormCard onSubmit={submit} gap={6}>
      <div className="flex flex-col gap-1">
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="text-lg font-bold">{t('receive.workOrderOf', { number: digits(workOrder.number), name })}</h2>
          {workOrder.isLate && <StatusBadge tone="warning">{t('orders.late')}</StatusBadge>}
        </div>
        <p className="text-sm text-muted">
          {jobTitle(workOrder.part, workOrder.product)}
          {t('list.separator')}
          {t('issue.orderOf', { number: digits(workOrder.productionOrder.number) })}
          {t('list.separator')}
          {t('issue.returnOn', { date: formatWeekdayDay(workOrder.dueOn) })}
        </p>
        <p className="mt-2 text-body">
          {workOrder.reworkOutstanding > 0
            ? t('receive.outRework', { out: digits(out), rework: digits(workOrder.reworkOutstanding) })
            : t('receive.out', { out: digits(out) })}{' '}
          {t('receive.countHint')}
        </p>
      </div>
      <CheckCounts
        label={t('receive.step.count')}
        typed={typed}
        onChange={(next) => {
          setTyped(next);
          setMissing([]);
          setError({});
        }}
        missing={missing}
        error={error.counts ?? (over ? t('receive.over', { out: digits(out) }) : undefined)}
        withHints
        disabled={busy}
      />
      <FormActions>
        {/* Always present, so a screen reader hears what is said in it as the counts are typed. */}
        <div aria-live="polite" className="flex flex-col gap-3">
          {total > 0 && !over && <p className="text-sm text-body">{staysText(staysWith(workOrder, counts))}</p>}
          {counts.accepted > 0 && !over && (
            <div className="flex flex-col gap-1">
              <span className="text-xs text-muted">{t('receive.toAccount', { name })}</span>
              <Money amount={payOf(counts.accepted, workOrder.rate)} large />
            </div>
          )}
        </div>
        {error.form && <Notice tone="danger">{error.form}</Notice>}
        <Button type="submit" busy={busy} className="self-start">
          {ready ? t('receive.saveCounts', { counts: countsText(counts) }) : t('receive.save')}
        </Button>
      </FormActions>
    </FormCard>
  );
}

/**
 * The page that says a delivery was recorded, read from the work order itself: the counts, what went
 * to his account and what is still with him, then the next work order of his, where the focus goes,
 * someone else, and the work order's page, where a mistake seen at once is put right.
 */
function RecordedPage({ id, delivery }: { id: string; delivery: number }) {
  const workOrder = useQuery({ queryKey: workOrderKey(id), queryFn: () => workOrdersApi.get(id) });

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('receive.title')} />
      {workOrder.data ? (
        <RecordedCard workOrder={workOrder.data} delivery={delivery} />
      ) : workOrder.isPending ? (
        <ListSkeleton rows={3} />
      ) : (
        <LoadError error={workOrder.error} onRetry={() => void workOrder.refetch()} />
      )}
    </div>
  );
}

function RecordedCard({ workOrder, delivery }: { workOrder: WorkOrderDetails; delivery: number }) {
  const him = workOrder.contractor;
  const open = useQuery({ queryKey: openWorkOrdersKey(him.id), queryFn: () => workOrdersApi.open(him.id) });
  const actions = useRef<HTMLDivElement>(null);
  const settled = !isReading(open);
  const row = workOrder.deliveries.find((each) => each.number === delivery && each.kind === 'check');

  useLayoutEffect(() => {
    if (settled) {
      focusVisible(actions.current, 'a');
    }
  }, [settled]);

  if (!row) {
    return <Navigate to={workOrderAddress(workOrder.id)} replace />;
  }

  const name = him.fullName;
  const number = digits(workOrder.number);
  const hasAnother = open.data?.workOrders.some((each) => each.id !== workOrder.id) ?? false;

  return (
    <Card gap={5}>
      <div>
        <h2 className="text-lg font-bold">{t('receive.doneTitle', { delivery: digits(delivery), number })}</h2>
        <p className="mt-1 text-sm text-muted">
          {name}
          {t('list.separator')}
          {jobTitle(workOrder.part, workOrder.product)}
        </p>
      </div>
      <div className="flex flex-col gap-1 text-ink">
        <p>{countsText(row)}</p>
        <p className="text-sm text-body">
          {staysText({ pieces: workOrder.outstanding, rework: workOrder.reworkOutstanding })}
        </p>
      </div>
      {row.reversedBy !== null ? (
        <Notice tone="warning">{t('receive.reversedSince')}</Notice>
      ) : (
        row.accepted > 0 && (
          <div className="flex flex-col gap-1">
            <span className="text-xs text-muted">{t('receive.wentToAccount', { name })}</span>
            <Money amount={payOf(row.accepted, workOrder.rate)} large />
          </div>
        )
      )}
      {settled && (
        <div ref={actions} className="flex flex-wrap items-center gap-4">
          {hasAnother && <ButtonLink to={receiveAddress.which(him.id)}>{t('receive.another', { name })}</ButtonLink>}
          {hasAnother ? (
            <TextLink to={receiveAddress.who}>{t('issue.someoneElse')}</TextLink>
          ) : (
            <ButtonLink to={receiveAddress.who}>{t('issue.someoneElse')}</ButtonLink>
          )}
          <TextLink to={workOrderAddress(workOrder.id)}>{t('receive.toWorkOrder', { number })}</TextLink>
        </div>
      )}
    </Card>
  );
}
