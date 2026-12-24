import { useId, useLayoutEffect, useRef, useState, type FormEvent } from 'react';
import { formatWeekdayDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { payOf } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, FormCard } from '@yalfan/shared/ui/Card';
import { FormActions, FormFields } from '../../shared/ui/Form';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { TextField } from '@yalfan/shared/ui/TextField';
import { ReworkNotice } from './IssueJobs';
import { countLength, countProblem, dueOnOf, jobTitle, rateErrors, type RateErrors, type Terms } from './issueSteps';
import { typedDigits } from './orderForm';
import { NoModelRate, RateQuestion } from './RateQuestion';
import { SummaryRow } from '../../shared/ui/SummaryRow';
import type { ContractorJob, IssuingDetails, OpenWorkOrder } from './workOrdersApi';

const digits = (value: number | string) => toPersianDigits(String(value));

/**
 * The job a step is about, as its card's title says it: the part, the model, the order; and the pieces
 * left, where the step does not say them itself.
 */
export function JobHeading({ job, left }: { job: Pick<ContractorJob, 'part' | 'product' | 'order'>; left?: number }) {
  return (
    <div>
      <h2 className="text-lg font-bold">{jobTitle(job.part, job.product)}</h2>
      <p className="mt-1 text-sm text-muted">
        {t('issue.orderOf', { number: digits(job.order.number) })}
        {left !== undefined && `${t('list.separator')}${t('issue.left', { count: digits(left) })}`}
      </p>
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
 * Step 4, «با چه نرخی؟» (ADR 0003, as drawn in 2.0): the rate question, with the focus on its two
 * answers. A part with no rate today cannot be given out, and says where its rate is written.
 */
export function RateStep({ job, contractorName, issuing, terms, onChange, onNext, refusal }: RateStepProps) {
  const [errors, setErrors] = useState<RateErrors>({});
  const chips = useRef<HTMLDivElement>(null);
  const modelRate = issuing.modelRate;

  useLayoutEffect(() => {
    chips.current?.querySelector('button')?.focus();
  }, []);

  if (!modelRate) {
    return (
      <Card gap={4}>
        <JobHeading job={job} />
        <NoModelRate part={job.part.name} productId={job.product.id} />
      </Card>
    );
  }

  const { amount } = modelRate;

  function submit(event: FormEvent) {
    event.preventDefault();
    const found = rateErrors(terms, amount);
    setErrors(found);
    if (!found.choice && !found.amount) {
      onNext();
    }
  }

  return (
    <FormCard onSubmit={submit} gap={6}>
      <JobHeading job={job} />
      {refusal && <Notice tone="danger">{refusal}</Notice>}
      <RateQuestion
        part={job.part.name}
        contractorName={contractorName}
        modelRate={amount}
        issuing={issuing}
        answer={terms}
        onChange={(change) => {
          onChange(change);
          setErrors({});
        }}
        errors={errors}
        chips={chips}
      />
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

  useLayoutEffect(() => {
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
        <Money amount={payOf(count, rate)} large />
        <p className="mt-2 text-sm text-muted">{t('issue.rateCopied')}</p>
      </div>
      {refusal && <Notice tone="danger">{refusal}</Notice>}
      <Button busy={busy} onClick={onIssue} className="self-start">
        {t('issue.issue', { count: digits(count), name: contractorName })}
      </Button>
    </Card>
  );
}
