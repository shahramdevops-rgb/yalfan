import { useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { formatWeekdayDay } from '../../shared/format/dates';
import { toPersianDigits } from '../../shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { Button } from '../../shared/ui/Button';
import { Card, FormCard } from '../../shared/ui/Card';
import { Chip } from '../../shared/ui/Chip';
import { Field, FieldError, FormActions, FormFields } from '../../shared/ui/Form';
import { TextLink } from '../../shared/ui/Links';
import { Money } from '../../shared/ui/Money';
import { Notice } from '../../shared/ui/Notice';
import { TextField } from '../../shared/ui/TextField';
import { ReworkNotice } from './IssueJobs';
import { agreedRate, countProblem, dueOnOf, jobTitle, payIfAllGood, type Terms } from './issueSteps';
import { typedDigits } from './orderForm';
import { mistypedAmount } from './rates';
import type { ContractorJob, IssuingDetails, OpenWorkOrder, PastRate } from './workOrdersApi';

const digits = (value: number | string) => toPersianDigits(String(value));

/** The longest count typed: an order holds at most 100 bags of 100,000 pieces. */
const countLength = 7;

/** The job a step is about, as its card's title says it: the part, the model, the order. */
function JobHeading({ job }: { job: ContractorJob }) {
  return (
    <div>
      <h2 className="text-lg font-bold">{jobTitle(job.part, job.product)}</h2>
      <p className="mt-1 text-sm text-muted">{t('issue.orderOf', { number: digits(job.order.number) })}</p>
    </div>
  );
}

interface CountStepProps {
  job: ContractorJob;
  /** The pieces of the part still to give out, read with the rate step's details. */
  left: number;
  terms: Terms;
  onChange: (change: Partial<Terms>) => void;
  onNext: () => void;
  today: string;
  refusal: string | null;
}

/**
 * Step 3, «چند تا و چند روز؟»: the count typed, starting empty, with «همه‌ی … تکه» (decided on the
 * plan of 2.9: the operator types from the paper on the numpad, and a count filled in for him
 * would be issued by an Enter pressed from habit); the days typed, required for a work order, the
 * day they fall on said under them. One count for every colour (decided 1405/09/08).
 */
export function CountStep({ job, left, terms, onChange, onNext, today, refusal }: CountStepProps) {
  const [errors, setErrors] = useState<{ count?: string; days?: string }>({});
  const due = dueOnOf(terms.days, today);
  const count = Number(terms.count);

  function submit(event: FormEvent) {
    event.preventDefault();
    const problem = countProblem(terms.count, left);
    const found = {
      count:
        problem === 'missing'
          ? t('issue.countMissing')
          : problem === 'over'
            ? t('issue.countOver', { left: digits(left) })
            : undefined,
      days: due ? undefined : t('issue.daysMissing'),
    };
    setErrors(found);
    if (!found.count && !found.days) {
      onNext();
    }
  }

  return (
    <FormCard onSubmit={submit} gap={6}>
      <JobHeading job={job} />
      {refusal && <Notice tone="danger">{refusal}</Notice>}
      <FormFields>
        <div className="flex flex-col items-start gap-1">
          <TextField
            label={t('issue.count')}
            inputMode="numeric"
            autoComplete="off"
            autoFocus
            value={toPersianDigits(terms.count)}
            onChange={(event) => {
              onChange({ count: typedDigits(event.target.value, countLength) });
              setErrors((before) => ({ ...before, count: undefined }));
            }}
            hint={t('issue.countHint', { left: digits(left) })}
            error={errors.count}
            className="sm:w-40"
          />
          <Button
            variant="link"
            onClick={() => {
              onChange({ count: String(left) });
              setErrors((before) => ({ ...before, count: undefined }));
            }}
          >
            {t('issue.all', { count: digits(left) })}
          </Button>
        </div>
        <TextField
          label={t('issue.days')}
          inputMode="numeric"
          autoComplete="off"
          value={toPersianDigits(terms.days)}
          onChange={(event) => {
            onChange({ days: typedDigits(event.target.value, 3) });
            setErrors((before) => ({ ...before, days: undefined }));
          }}
          hint={due ? t('issue.daysHint', { date: formatWeekdayDay(due) }) : t('issue.daysEmpty')}
          error={errors.days}
          className="sm:w-40"
        />
      </FormFields>
      <FormActions>
        <Button type="submit" className="self-start">
          {count > 0 && due ? t('issue.toRate', { count: digits(count), days: digits(terms.days) }) : t('issue.next')}
        </Button>
      </FormActions>
    </FormCard>
  );
}

/** One rate given before: to whom, on which work order, and how much a piece. */
function PastRateRow({ past }: { past: PastRate }) {
  return (
    <li className="flex items-start justify-between gap-4 py-2">
      <span className="text-sm text-body">
        {t('issue.lastTo', { name: past.contractor.fullName, number: digits(past.workOrderNumber) })}
      </span>
      <Money amount={past.rate} />
    </li>
  );
}

interface RateStepProps {
  job: ContractorJob;
  contractorName: string;
  issuing: IssuingDetails;
  terms: Terms;
  onChange: (change: Partial<Terms>) => void;
  onNext: () => void;
  refusal: string | null;
}

/**
 * Step 4, «با چه نرخی؟» (ADR 0003, as drawn in 2.0): the model's rate for the part, the rates given
 * before to him and to the others, read from the work orders, then the question, with nothing
 * chosen at the start (decided 1405/09/08: the manager is asked). Another rate is for this work
 * order only, and warns when it looks mistyped against the model's (ADR 0031). A part with no rate
 * today cannot be given out, and says where its rate is written.
 */
export function RateStep({ job, contractorName, issuing, terms, onChange, onNext, refusal }: RateStepProps) {
  const [error, setError] = useState<{ choice?: string; amount?: string }>({});
  const chips = useRef<HTMLDivElement>(null);
  const modelRate = issuing.modelRate;

  useEffect(() => {
    chips.current?.querySelector('button')?.focus();
  }, []);

  if (!modelRate) {
    return (
      <Card gap={4}>
        <JobHeading job={job} />
        <Notice tone="danger">{t('issue.noModelRate', { part: job.part.name })}</Notice>
        <TextLink to={`/models/${job.product.id}`}>{t('issue.toModel')}</TextLink>
      </Card>
    );
  }

  const others = issuing.lastToOthers;
  const mistyped = terms.rateKind === 'other' ? mistypedAmount(Number(terms.otherRate), modelRate.amount) : null;

  function submit(event: FormEvent) {
    event.preventDefault();
    const found = {
      choice: terms.rateKind ? undefined : t('issue.rateMissing'),
      amount:
        terms.rateKind === 'other' && agreedRate(terms, modelRate?.amount ?? null) === null
          ? t('issue.otherMissing')
          : undefined,
    };
    setError(found);
    if (!found.choice && !found.amount) {
      onNext();
    }
  }

  function choose(kind: Terms['rateKind']) {
    onChange({ rateKind: kind });
    setError({});
  }

  return (
    <FormCard onSubmit={submit} gap={6}>
      <JobHeading job={job} />
      {refusal && <Notice tone="danger">{refusal}</Notice>}
      <div className="flex flex-col gap-1">
        <div className="flex items-start justify-between gap-4 py-2">
          <span className="text-sm text-body">{t('issue.modelRateIs', { part: job.part.name })}</span>
          <Money amount={modelRate.amount} large />
        </div>
        {issuing.lastToContractor || others.length > 0 ? (
          <ul className="flex flex-col divide-y divide-line-soft rounded-lg bg-subtle px-3">
            {issuing.lastToContractor && <PastRateRow past={issuing.lastToContractor} />}
            {others.map((past) => (
              <PastRateRow key={past.workOrderId} past={past} />
            ))}
          </ul>
        ) : (
          <p className="text-sm text-muted">{t('issue.neverGiven')}</p>
        )}
      </div>
      <Field label={t('issue.rateQuestion', { name: contractorName })}>
        <div ref={chips} className="flex flex-wrap gap-2">
          <Chip label={t('issue.modelRate')} on={terms.rateKind === 'model'} onToggle={() => choose('model')} />
          <Chip label={t('issue.otherRate')} on={terms.rateKind === 'other'} onToggle={() => choose('other')} />
        </div>
        {error.choice && <FieldError>{error.choice}</FieldError>}
      </Field>
      {terms.rateKind === 'other' && (
        <div className="flex flex-col gap-2">
          <AmountField
            label={t('issue.otherAmount', { name: contractorName })}
            value={terms.otherRate}
            onChange={(typed) => {
              onChange({ otherRate: typed });
              setError({});
            }}
            error={error.amount}
            autoFocus
          />
          {/* Always present, so a screen reader hears the warning when it appears. */}
          <div aria-live="polite">
            {mistyped && (
              <Notice tone="warning">
                {t(mistyped === 'higher' ? 'rates.form.muchHigher' : 'rates.form.muchLower', {
                  rate: t('issue.modelRateName'),
                })}
              </Notice>
            )}
          </div>
        </div>
      )}
      <FormActions>
        <p className="text-sm text-muted">{t('issue.rateCopied')}</p>
        <Button type="submit" className="self-start">
          {t('issue.toCheck')}
        </Button>
      </FormActions>
    </FormCard>
  );
}

interface CheckStepProps {
  job: ContractorJob;
  contractorName: string;
  terms: Terms;
  /** The rate agreed, in Rial; the step is shown only once there is one. */
  rate: number;
  dueOn: string;
  open: readonly OpenWorkOrder[];
  busy: boolean;
  onIssue: () => void;
  refusal: string | null;
}

/** One line of the work order's summary. */
function SummaryRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-0.5 sm:flex-row sm:gap-6">
      <dt className="text-sm text-muted sm:w-24 sm:shrink-0 sm:pt-0.5">{label}</dt>
      <dd className="text-ink">{children}</dd>
    </div>
  );
}

/**
 * Step 5, «بررسی و صدور» (as drawn in 2.0): what will be issued, the rework he still owes, what it
 * pays if all comes back good, and the button that says what it does (ADR 0023). The focus goes
 * to the summary, not the button, so an Enter pressed twice on the step before does not issue
 * unread.
 */
export function CheckStep({ job, contractorName, terms, rate, dueOn, open, busy, onIssue, refusal }: CheckStepProps) {
  const summary = useRef<HTMLElement>(null);
  const titleId = useId();
  const count = Number(terms.count);

  useEffect(() => {
    summary.current?.focus();
  }, []);

  return (
    <Card gap={5}>
      <section ref={summary} tabIndex={-1} aria-labelledby={titleId} className="flex flex-col gap-4 outline-none">
        <h2 id={titleId} className="text-lg font-bold">
          {t('issue.summary')}
        </h2>
        <dl className="flex flex-col gap-3">
          <SummaryRow label={t('issue.to')}>{contractorName}</SummaryRow>
          <SummaryRow label={t('issue.jobLabel')}>
            {jobTitle(job.part, job.product)}
            {t('list.separator')}
            {t('issue.orderOf', { number: digits(job.order.number) })}
          </SummaryRow>
          <SummaryRow label={t('issue.countLabel')}>{t('issue.pieces', { count: digits(count) })}</SummaryRow>
          <SummaryRow label={t('issue.returnLabel')}>
            {t('issue.returnIn', { days: digits(terms.days), date: formatWeekdayDay(dueOn) })}
          </SummaryRow>
          <SummaryRow label={t('issue.rateLabel')}>
            <Money amount={rate} />
            {terms.rateKind === 'other' && (
              <span className="mt-1 block text-sm text-muted">
                {t('issue.otherRateNote', { name: contractorName })}
              </span>
            )}
          </SummaryRow>
        </dl>
      </section>
      <ReworkNotice name={contractorName} open={open} />
      <div className="flex flex-col gap-1 border-t border-line-soft pt-4">
        <span className="text-xs text-muted">{t('issue.payIfAll', { count: digits(count) })}</span>
        <Money amount={payIfAllGood(count, rate)} large />
        <p className="mt-2 text-sm text-muted">{t('issue.rateCopied')}</p>
      </div>
      {refusal && <Notice tone="danger">{refusal}</Notice>}
      <Button busy={busy} onClick={onIssue} className="self-start">
        {t('issue.issue', { count: digits(count), name: contractorName })}
      </Button>
    </Card>
  );
}
