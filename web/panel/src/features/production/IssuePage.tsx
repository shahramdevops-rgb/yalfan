import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState, type RefObject } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { toProblem } from '../../shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { dayInTehran, formatWeekdayDay } from '../../shared/format/dates';
import { toPersianDigits } from '../../shared/format/digits';
import { t, type MessageKey } from '../../shared/i18n/fa';
import { Card } from '../../shared/ui/Card';
import { ButtonLink, TextLink } from '../../shared/ui/Links';
import { Notice } from '../../shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { SearchPicker, type PickerItem } from '../../shared/ui/SearchPicker';
import { useSettled } from '../../shared/ui/useSettled';
import { partiesApi, partySearchKey } from '../parties/partiesApi';
import { focusVisible } from '../../shared/ui/focusVisible';
import { JobStep } from './IssueJobs';
import {
  addressOf,
  agreedRate,
  countProblem,
  dueOnOf,
  issuedAddress,
  jobTitle,
  noTerms,
  readAddress,
  refusalStep,
  shownStep,
  stepBefore,
  steps,
  type Step,
  type Terms,
} from './issueSteps';
import { CheckStep, CountStep, RateStep } from './IssueTerms';
import { orderKey, orderSearchesKey } from './ordersApi';
import {
  contractorWorkKey,
  issuingKey,
  issuingsKey,
  jobsKey,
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
 */
export function IssuePage() {
  const [params] = useSearchParams();
  const address = readAddress(params);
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

  const job = jobs.data?.jobs.find((each) => each.order.id === order && each.part.id === part) ?? null;
  const left = issuing.data?.piecesLeft ?? 0;
  const dueOn = dueOnOf(terms.days, today);
  const rate = agreedRate(terms, issuing.data?.modelRate?.amount ?? null);
  const step = shownStep(address, {
    count: issuing.data !== undefined && countProblem(terms.count, left) === null && dueOn !== null,
    rate: rate !== null,
  });

  const choices = { contractor, order, part };
  const go = (to: Step) => {
    setRefusal(null);
    void navigate(addressOf(to, choices));
  };
  const before = stepBefore(step);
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
      void queryClient.invalidateQueries({ queryKey: issuingsKey });
      void queryClient.invalidateQueries({ queryKey: orderKey(order) });
      void queryClient.invalidateQueries({ queryKey: orderSearchesKey });
      // Nothing typed is kept for a second issue by mistake from the back button; the days are.
      setTyped({ job: null, terms: { ...noTerms, days: terms.days } });
      void navigate(issuedAddress(contractor, issued.id), { replace: true });
    } catch (error) {
      const { code } = toProblem(error);
      const back = refusalStep(code);
      // Read again before the step is shown: its message says to look at the new rate or pieces
      // left, so the step must not draw the old ones first (found by the walk on the real API).
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: contractorWorkKey(contractor) }),
        queryClient.invalidateQueries({ queryKey: issuingsKey }),
      ]);
      setRefusal({
        step: back,
        message: code === 'production.order_changed' ? t('issue.orderMoved') : refusalMessage(error),
      });
      if (code === 'production.rate_changed') {
        change({ rateKind: null, otherRate: '' });
      }

      if (back !== 'check') {
        void navigate(addressOf(back, choices), { replace: true });
      }
    } finally {
      setBusy(false);
    }
  }

  if (address.issued && contractor) {
    return <IssuedPage id={address.issued} contractor={contractor} />;
  }

  const stepIndex = steps.indexOf(step);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader
        title={t('issue.title')}
        hint={t('issue.step', {
          step: digits(stepIndex + 1),
          count: digits(steps.length),
          name: t(stepNames[step]),
        })}
        back={before ? { to: addressOf(before, choices), label: t('issue.back') } : undefined}
      />
      <StepBar index={stepIndex} />

      {step === 'who' ? (
        <WhoStep
          onPick={(id) => {
            setRefusal(null);
            void navigate(addressOf('job', { contractor: id }));
          }}
          refusal={said('who')}
        />
      ) : jobs.isPending || open.isPending || (step !== 'job' && issuing.isPending) ? (
        <ListSkeleton rows={4} />
      ) : jobs.isError ? (
        toProblem(jobs.error).code === 'production.contractor_not_found' ? (
          <p className="text-body">{t('issue.missing')}</p>
        ) : (
          <LoadError error={jobs.error} onRetry={() => void jobs.refetch()} />
        )
      ) : open.isError ? (
        <LoadError error={open.error} onRetry={() => void open.refetch()} />
      ) : step === 'job' ? (
        <JobStep jobs={jobs.data} open={open.data.workOrders} refusal={said('job')} />
      ) : issuing.isError ? (
        <LoadError error={issuing.error} onRetry={() => void issuing.refetch()} />
      ) : !job || !issuing.data || issuing.data.piecesLeft <= 0 ? (
        <div className="flex flex-col items-start gap-2">
          <Notice tone="warning">{t('issue.jobGone')}</Notice>
          <TextLink to={addressOf('job', choices)}>{t('issue.toJobs', { name })}</TextLink>
        </div>
      ) : step === 'count' ? (
        <CountStep
          job={job}
          left={left}
          terms={terms}
          onChange={change}
          onNext={() => go('rate')}
          today={today}
          refusal={said('count')}
        />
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

/** How far along the five steps the page is, drawn as five bars; the sentence above says it in words. */
function StepBar({ index }: { index: number }) {
  return (
    <div className="-mt-3 flex gap-1.5" aria-hidden>
      {steps.map((each, at) => (
        <span key={each} className={`h-1.5 flex-1 rounded-full ${at <= index ? 'bg-brand' : 'bg-fill'}`} />
      ))}
    </div>
  );
}

/**
 * Step 1, «به چه کسی؟»: the shared `SearchPicker` over the active contractors, searched on the
 * server (decided on the plan of 2.9: about forty, found by a few letters, as a model on a new
 * order), each with his kinds of work under his name. Picking one goes on to his jobs.
 */
function WhoStep({ onPick, refusal }: { onPick: (id: string) => void; refusal: string | null }) {
  const [query, setQuery] = useState('');
  const search = useSettled(query.trim());
  const contractors = useQuery({
    queryKey: partySearchKey('contractors', search, false, 1),
    queryFn: () => partiesApi.contractors.search(search, false, 1),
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
          emptyText={search ? t('issue.contractorNotFound', { search }) : t('issue.noContractors')}
          loading={settling}
          hint={t('issue.contractorHint')}
          autoFocus
        />
      )}
    </Card>
  );
}

/**
 * The page that says a work order was issued, read from the work order itself: what went to whom
 * and by when, then «کار دیگر برای …», where the focus goes, and «نفر دیگر». It does not promise
 * that the manager is told of a late one: the late list comes with 2.11. Printing the slip joins
 * this page in 2.9d.
 */
function IssuedPage({ id, contractor }: { id: string; contractor: string }) {
  const workOrder = useQuery({ queryKey: workOrderKey(id), queryFn: () => workOrdersApi.get(id) });
  const actions = useRef<HTMLDivElement>(null);
  const loaded = workOrder.data !== undefined;

  useEffect(() => {
    if (loaded) {
      focusVisible(actions.current, 'a');
    }
  }, [loaded]);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('issue.title')} />
      {workOrder.isPending ? (
        <ListSkeleton rows={3} />
      ) : workOrder.isError ? (
        <LoadError error={workOrder.error} onRetry={() => void workOrder.refetch()} />
      ) : (
        <IssuedCard workOrder={workOrder.data} contractor={contractor} actions={actions} />
      )}
    </div>
  );
}

function IssuedCard({
  workOrder,
  contractor,
  actions,
}: {
  workOrder: WorkOrderDetails;
  contractor: string;
  actions: RefObject<HTMLDivElement | null>;
}) {
  const name = workOrder.contractor.fullName;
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
        {t('issue.orderOf', { number: digits(workOrder.productionOrder.number) })}
      </p>
      <div ref={actions} className="flex flex-wrap items-center gap-4">
        <ButtonLink to={addressOf('job', { contractor })}>{t('issue.another', { name })}</ButtonLink>
        <TextLink to={addressOf('who', {})}>{t('issue.someoneElse')}</TextLink>
      </div>
    </Card>
  );
}
