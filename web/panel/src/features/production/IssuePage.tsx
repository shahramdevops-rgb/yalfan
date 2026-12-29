import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query';
import { useLayoutEffect, useRef, useState, type ReactNode, type RefObject } from 'react';
import { useNavigate, useParams, useSearchParams } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { dayInTehran, formatWeekdayDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t, type MessageKey } from '../../shared/i18n/fa';
import { Card } from '@yalfan/shared/ui/Card';
import { ButtonLink, TextLink } from '../../shared/ui/Links';
import { Notice } from '@yalfan/shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { SearchPicker, type PickerItem } from '../../shared/ui/SearchPicker';
import { useSettled } from '../../shared/ui/useSettled';
import { contractorsOfStageKey, partiesApi, partySearchKey, searchContractorsOfStage } from '../parties/partiesApi';
import { focusVisible } from '../../shared/ui/focusVisible';
import { JobStep, OpenWorkCard, ReworkNotice } from './IssueJobs';
import {
  addressOf,
  agreedRate,
  countProblem,
  dueOnOf,
  giveAddress,
  givenAddress,
  issuedAddress,
  jobTitle,
  noTerms,
  orderAddress,
  readAddress,
  refusalStep,
  shownStep,
  stepBefore,
  stepsOf,
  type Step,
  type Terms,
  type Way,
} from './issueSteps';
import { CheckStep, CountStep, JobHeading, RateStep } from './IssueTerms';
import { StepBar } from './StepBar';
import { orderKey, ordersApi, orderSearchesKey, type OrderDetails } from './ordersApi';
import { PrintSlip } from './PrintSlip';
import { giveProblem, type GiveProblem } from './progress';
import {
  contractorWorkKey,
  issuingKey,
  issuingsKey,
  jobsKey,
  openWorkKey,
  openWorkOrdersKey,
  workOrderKey,
  workOrdersApi,
  type WorkOrderDetails,
} from './workOrdersApi';

const digits = (value: number | string) => toPersianDigits(String(value));

const stepNames: Record<Step, MessageKey> = {
  who: 'issue.step.who',
  job: 'issue.step.job',
  count: 'issue.step.count',
  rate: 'issue.step.rate',
  check: 'issue.step.check',
};

/** What is typed, for the job it was typed for; another job starts again, but keeps the days. */
interface Typed {
  job: string | null;
  terms: Terms;
}

/** A refusal of the issue, said on the step it took the operator back to. */
interface Refusal {
  step: Step;
  message: string;
}

/**
 * Issuing work (task 2.9), the five steps the owner chose in 2.0 (docs/design/flows.md): «به چه
 * کسی؟», «چه کاری؟», «چند تا و چند روز؟», «با چه نرخی؟», «بررسی و صدور». The choices so far are in the
 * address, so the browser's back button goes back one step; what is typed lives here, while the
 * page is open, and the days typed last are offered again on the next work order (decided on the
 * plan of 2.9, ADR 0031: a choice remembered where it repeats). The API decides: a refusal takes
 * the operator back to the step whose choice no longer holds, with its reads loaded again.
 *
 * Opened from an order's page beside a part (`way="order"`, 2.12b), the job is known: the second step
 * is not asked, only those who do the part's kind of work are offered, and what the second step says of
 * the one picked (his work still out, the rework he owes) is said on the count's instead.
 */
export function IssuePage({ way }: { way: Way }) {
  const [params] = useSearchParams();
  const { id: ofOrder } = useParams();
  const address = readAddress(params, way === 'order' ? ofOrder : undefined);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const today = dayInTehran();
  const { contractor, order, part } = address;

  const jobId = contractor && order && part ? `${contractor}/${order}/${part}` : null;
  const [typed, setTyped] = useState<Typed>({ job: null, terms: noTerms });
  const terms: Terms = typed.job === jobId ? typed.terms : { ...noTerms, days: typed.terms.days };
  const change = (patch: Partial<Terms>) => setTyped({ job: jobId, terms: { ...terms, ...patch } });

  const [refusal, setRefusal] = useState<Refusal | null>(null);
  const [busy, setBusy] = useState(false);

  const jobs = useQuery({
    queryKey: jobsKey(contractor ?? ''),
    queryFn: () => workOrdersApi.jobs(contractor ?? ''),
    enabled: contractor !== null,
  });
  const open = useQuery({
    queryKey: openWorkOrdersKey(contractor ?? ''),
    queryFn: () => workOrdersApi.open(contractor ?? ''),
    enabled: contractor !== null,
  });
  const issuing = useQuery({
    queryKey: issuingKey(order ?? '', part ?? '', contractor ?? ''),
    queryFn: () => workOrdersApi.issuing(order ?? '', part ?? '', contractor ?? ''),
    enabled: jobId !== null,
  });
  // Read again after a refusal, so the first step says what has changed of the order.
  const given = useQuery({
    queryKey: orderKey(order ?? ''),
    queryFn: () => ordersApi.get(order ?? ''),
    enabled: way === 'order',
  });
  // A lost line loses all that the step reads: one press asks for it all again.
  const readAgain = () => [jobs, open, issuing].filter((read) => read.isError).forEach((read) => void read.refetch());

  const job = jobs.data?.jobs.find((each) => each.order.id === order && each.part.id === part) ?? null;
  const left = issuing.data?.piecesLeft ?? 0;
  const gone = !job || left <= 0;
  // His jobs may be kept from before this order was made, and are then read again: until they are, a job
  // they lack is not said to be gone (found by the review of 2.12b).
  const readingJob = gone && (jobs.isFetching || issuing.isFetching);
  const dueOn = dueOnOf(terms.days, today);
  const rate = agreedRate(terms, issuing.data?.modelRate?.amount ?? null);
  const step = shownStep(
    address,
    {
      count: issuing.data !== undefined && countProblem(terms.count, left) === null && dueOn !== null,
      rate: rate !== null,
    },
    way,
  );

  const at = (to: Step, picked = contractor) =>
    way === 'order' && order
      ? giveAddress(to, { order, part: part ?? '', contractor: picked })
      : addressOf(to, { contractor: picked, order, part });
  const go = (to: Step, picked?: string) => {
    setRefusal(null);
    void navigate(at(to, picked));
  };
  const before = stepBefore(step, way);
  const back = before
    ? { to: at(before), label: t('issue.back') }
    : way === 'order' && order
      ? { to: orderAddress(order), label: t('give.back') }
      : undefined;
  const name = jobs.data?.contractor.fullName ?? '';
  const said = (on: Step) => (refusal?.step === on ? refusal.message : null);

  async function issue() {
    if (!contractor || !order || !part || !dueOn || rate === null || !terms.rateKind) {
      return;
    }

    setBusy(true);
    setRefusal(null);
    try {
      const issued = await workOrdersApi.issue({
        productionOrderId: order,
        partId: part,
        contractorId: contractor,
        quantity: Number(terms.count),
        dueOn,
        rateKind: terms.rateKind,
        rate,
      });
      queryClient.setQueryData(workOrderKey(issued.id), issued);
      void queryClient.invalidateQueries({ queryKey: contractorWorkKey(contractor) });
      void queryClient.invalidateQueries({ queryKey: openWorkKey });
      void queryClient.invalidateQueries({ queryKey: issuingsKey });
      void queryClient.invalidateQueries({ queryKey: orderKey(order) });
      void queryClient.invalidateQueries({ queryKey: orderSearchesKey });
      // Nothing typed is kept for a second issue by mistake from the back button; the days are. The new
      // address is drawn at once, with that: left to the router's own time, the count's step was drawn
      // before it, empty and with the focus, as if nothing had been issued (2.12e).
      setTyped({ job: null, terms: { ...noTerms, days: terms.days } });
      void navigate(
        way === 'order' ? givenAddress(order, contractor, issued.id) : issuedAddress(contractor, issued.id),
        { replace: true, flushSync: true },
      );
    } catch (error) {
      const { code } = toProblem(error);
      const backTo = refusalStep(code, way);
      // Read again before the step is shown: its message says to look at the new rate or pieces
      // left, so the step must not draw the old ones first (found by the walk on the real API).
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: contractorWorkKey(contractor) }),
        queryClient.invalidateQueries({ queryKey: issuingsKey }),
        queryClient.invalidateQueries({ queryKey: orderKey(order) }),
      ]);
      setRefusal({
        step: backTo,
        message: code === 'production.order_changed' ? t('issue.orderMoved') : refusalMessage(error),
      });
      if (code === 'production.rate_changed') {
        change({ rateKind: null, otherRate: '' });
      }

      if (backTo !== 'check') {
        void navigate(at(backTo), { replace: true });
      }
    } finally {
      setBusy(false);
    }
  }

  if (address.issued && contractor) {
    return <IssuedPage id={address.issued} contractor={contractor} way={way} />;
  }

  const inOrder = stepsOf(way);
  const stepIndex = inOrder.indexOf(step);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader
        title={t('issue.title')}
        hint={t('issue.step', {
          step: digits(stepIndex + 1),
          count: digits(inOrder.length),
          name: t(stepNames[step]),
        })}
        back={back}
      />
      <StepBar index={stepIndex} count={inOrder.length} />

      {step === 'who' && way === 'order' ? (
        given.isPending ? (
          <ListSkeleton rows={4} />
        ) : given.isError ? (
          toProblem(given.error).code === 'production.order_not_found' ? (
            <p className="text-body">{t('order.notFound')}</p>
          ) : (
            <LoadError error={given.error} onRetry={() => void given.refetch()} />
          )
        ) : (
          <WhoForPart order={given.data} part={part} onPick={(id) => go('count', id)} refusal={said('who')} />
        )
      ) : step === 'who' ? (
        <WhoStep onPick={(id) => go('job', id)} refusal={said('who')} />
      ) : jobs.isPending || open.isPending || (step !== 'job' && (issuing.isPending || readingJob)) ? (
        <ListSkeleton rows={4} />
      ) : jobs.isError ? (
        toProblem(jobs.error).code === 'production.contractor_not_found' ? (
          <p className="text-body">{t('issue.missing')}</p>
        ) : (
          <LoadError error={jobs.error} onRetry={readAgain} />
        )
      ) : open.isError ? (
        <LoadError error={open.error} onRetry={readAgain} />
      ) : step === 'job' ? (
        <JobStep jobs={jobs.data} open={open.data.workOrders} refusal={said('job')} />
      ) : issuing.isError ? (
        <LoadError error={issuing.error} onRetry={readAgain} />
      ) : gone || !issuing.data ? (
        <div className="flex flex-col items-start gap-2">
          <Notice tone="warning">{t('issue.jobGone')}</Notice>
          {way === 'order' && order ? (
            <TextLink to={orderAddress(order)}>{t('give.back')}</TextLink>
          ) : (
            <TextLink to={at('job')}>{t('issue.toJobs', { name })}</TextLink>
          )}
        </div>
      ) : step === 'count' ? (
        <>
          {way === 'order' && <ReworkNotice name={name} open={open.data.workOrders} />}
          <CountStep
            job={job}
            left={left}
            terms={terms}
            onChange={change}
            onNext={() => go('rate')}
            today={today}
            refusal={said('count')}
          />
          {way === 'order' && open.data.workOrders.length > 0 && (
            <OpenWorkCard name={name} open={open.data.workOrders} />
          )}
        </>
      ) : step === 'rate' ? (
        <RateStep
          job={job}
          contractorName={name}
          issuing={issuing.data}
          terms={terms}
          onChange={change}
          onNext={() => go('check')}
          refusal={said('rate')}
        />
      ) : (
        <CheckStep
          job={job}
          contractorName={name}
          terms={terms}
          rate={rate ?? 0}
          dueOn={dueOn ?? today}
          open={open.data.workOrders}
          busy={busy}
          onIssue={() => void issue()}
          refusal={said('check')}
        />
      )}
    </div>
  );
}

/**
 * Step 1, «به چه کسی؟»: the shared `SearchPicker` over the active contractors, searched on the
 * server (decided on the plan of 2.9: about forty, found by a few letters, as a model on a new
 * order), each with his kinds of work under his name. Picking one goes on to his jobs. With a `stage`,
 * only those who do that kind of work are offered, under what they are to be given.
 */
function WhoStep({
  onPick,
  refusal,
  stage,
  children,
}: {
  onPick: (id: string) => void;
  refusal: string | null;
  stage?: { id: string; name: string };
  children?: ReactNode;
}) {
  const [query, setQuery] = useState('');
  const search = useSettled(query.trim());
  const contractors = useQuery({
    queryKey: stage ? contractorsOfStageKey(search, stage.id) : partySearchKey('contractors', search, false, 1),
    queryFn: () =>
      stage ? searchContractorsOfStage(search, stage.id) : partiesApi.contractors.search(search, false, 1),
    placeholderData: keepPreviousData,
  });
  const settling = query.trim() !== search || contractors.isPending || contractors.isPlaceholderData;

  const items: PickerItem[] = (contractors.data?.items ?? []).map((item) => ({
    id: item.id,
    title: item.fullName,
    detail: item.stages.map((stage) => stage.name).join(t('list.separator')) || t('parties.noStages'),
  }));

  return (
    <Card gap={4}>
      {children}
      {refusal && <Notice tone="danger">{refusal}</Notice>}
      {contractors.isError ? (
        <LoadError error={contractors.error} onRetry={() => void contractors.refetch()} />
      ) : (
        <SearchPicker
          label={t('issue.contractor')}
          query={query}
          onQueryChange={setQuery}
          items={items}
          chosen={null}
          onPick={(item) => item && onPick(item.id)}
          emptyText={
            stage
              ? search
                ? t('give.notFound', { search, stage: stage.name })
                : t('give.nobody', { stage: stage.name })
              : search
                ? t('issue.contractorNotFound', { search })
                : t('issue.noContractors')
          }
          loading={settling}
          hint={stage ? t('moveWork.toHint', { stage: stage.name }) : t('issue.contractorHint')}
          autoFocus
        />
      )}
    </Card>
  );
}

const giveProblems: Record<GiveProblem, MessageKey> = {
  closed: 'give.closed',
  missing: 'give.missing',
  inactive: 'give.inactive',
  allGiven: 'give.allGiven',
};

/**
 * Step 1 from an order's page (2.12b): the part to give out and its pieces left, and under them those who
 * do its kind of work. When it cannot be given any more (the order closed, the part switched off or all
 * given since the page was opened), it says so before anyone is picked.
 */
function WhoForPart({
  order,
  part,
  onPick,
  refusal,
}: {
  order: OrderDetails;
  part: string | null;
  onPick: (id: string) => void;
  refusal: string | null;
}) {
  const row = order.progress.parts.find((each) => each.part.id === part);
  const problem = giveProblem(order, row);

  if (problem || !row?.part.stage) {
    return (
      <Notice tone="warning">
        {t(giveProblems[problem ?? 'missing'], { number: digits(order.number), part: row?.part.name ?? '' })}
      </Notice>
    );
  }

  return (
    <WhoStep onPick={onPick} refusal={refusal} stage={row.part.stage}>
      <JobHeading job={{ part: row.part, product: order.product, order }} left={row.left} />
    </WhoStep>
  );
}

/**
 * The page that says a work order was issued, read from the work order itself: what went to whom
 * and by when, then «کار دیگر برای …», where the focus goes, and «نفر دیگر». Opened from an order's page,
 * the focus goes to the way back to it, since its next part is most often given next. It does not promise
 * that the manager is told of a late one: the late list comes with 2.11. The slip is printed from here
 * too, last and quiet, because the workshop may not print it at all (2.9d).
 */
function IssuedPage({ id, contractor, way }: { id: string; contractor: string; way: Way }) {
  const workOrder = useQuery({ queryKey: workOrderKey(id), queryFn: () => workOrdersApi.get(id) });
  const actions = useRef<HTMLDivElement>(null);
  const loaded = workOrder.data !== undefined;

  useLayoutEffect(() => {
    if (loaded) {
      focusVisible(actions.current, 'a');
    }
  }, [loaded]);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('issue.title')} />
      {/* What was issued stays when it cannot be read again, or it would be taken for not issued (ADR 0094). */}
      {workOrder.data ? (
        <IssuedCard workOrder={workOrder.data} contractor={contractor} way={way} actions={actions} />
      ) : workOrder.isPending ? (
        <ListSkeleton rows={3} />
      ) : (
        <LoadError error={workOrder.error} onRetry={() => void workOrder.refetch()} />
      )}
    </div>
  );
}

function IssuedCard({
  workOrder,
  contractor,
  way,
  actions,
}: {
  workOrder: WorkOrderDetails;
  contractor: string;
  way: Way;
  actions: RefObject<HTMLDivElement | null>;
}) {
  const name = workOrder.contractor.fullName;
  const { productionOrder } = workOrder;
  const jobsAddress = addressOf('job', { contractor });
  return (
    <Card gap={5}>
      <div>
        <h2 className="text-lg font-bold">{t('issue.doneTitle', { number: digits(workOrder.number) })}</h2>
        <p className="mt-1 text-sm text-muted">
          {t('issue.doneHint', { name, date: formatWeekdayDay(workOrder.dueOn) })}
        </p>
      </div>
      <p className="text-ink">
        {t('issue.pieces', { count: digits(workOrder.quantity) })}
        {t('list.separator')}
        {jobTitle(workOrder.part, workOrder.product)}
        {t('list.separator')}
        {t('issue.orderOf', { number: digits(productionOrder.number) })}
      </p>
      <div ref={actions} className="flex flex-wrap items-center gap-4">
        {way === 'order' ? (
          <>
            <ButtonLink to={orderAddress(productionOrder.id)}>
              {t('give.toOrder', { number: digits(productionOrder.number) })}
            </ButtonLink>
            <TextLink to={jobsAddress}>{t('issue.another', { name })}</TextLink>
          </>
        ) : (
          <>
            <ButtonLink to={jobsAddress}>{t('issue.another', { name })}</ButtonLink>
            <TextLink to={addressOf('who', {})}>{t('issue.someoneElse')}</TextLink>
          </>
        )}
        <PrintSlip workOrder={workOrder} variant="link" />
      </div>
    </Card>
  );
}
