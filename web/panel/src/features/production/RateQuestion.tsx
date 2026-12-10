import type { RefObject } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { Chip } from '../../shared/ui/Chip';
import { Field } from '../../shared/ui/Form';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { TextLink } from '../../shared/ui/Links';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import type { RateAnswer, RateErrors } from './issueSteps';
import { mistypedAmount } from './rates';
import type { IssuingDetails, PastRate } from './workOrdersApi';

/** A part with no rate today cannot be given out, and says where its rate is written. */
export function NoModelRate({ part, productId }: { part: string; productId: string }) {
  return (
    <>
      <Notice tone="danger">{t('issue.noModelRate', { part })}</Notice>
      <TextLink to={`/models/${productId}`}>{t('issue.toModel')}</TextLink>
    </>
  );
}

/** One rate given before: to whom, on which work order, and how much a piece. */
function PastRateRow({ past }: { past: PastRate }) {
  return (
    <li className="flex items-start justify-between gap-4 py-2">
      <span className="text-sm text-body">
        {t('issue.lastTo', { name: past.contractor.fullName, number: toPersianDigits(String(past.workOrderNumber)) })}
      </span>
      <Money amount={past.rate} />
    </li>
  );
}

interface RateQuestionProps {
  part: string;
  contractorName: string;
  /** The model's rate for the part today; with none, `NoModelRate` is shown instead. */
  modelRate: number;
  issuing: IssuingDetails;
  answer: RateAnswer;
  onChange: (change: Partial<RateAnswer>) => void;
  errors: RateErrors;
  disabled?: boolean;
  /** The row of the two answers, which the page gives the focus to when the question is reached. */
  chips: RefObject<HTMLDivElement | null>;
}

/**
 * «با چه نرخی؟» (ADR 0003, as drawn in 2.0): the model's rate for the part, the rates given before to
 * this contractor and to the others, read from the work orders, then the question, with nothing
 * chosen at the start (decided 1405/09/08: the manager is asked). Another rate is for this work
 * order only, and warns when it looks mistyped against the model's (ADR 0031). Asked whenever a
 * contractor is chosen: the rate step of issuing, and moving work (2.9c).
 */
export function RateQuestion({
  part,
  contractorName,
  modelRate,
  issuing,
  answer,
  onChange,
  errors,
  disabled = false,
  chips,
}: RateQuestionProps) {
  const others = issuing.lastToOthers;
  const mistyped = answer.rateKind === 'other' ? mistypedAmount(Number(answer.otherRate), modelRate) : null;

  return (
    <>
      <div className="flex flex-col gap-1">
        <div className="flex items-start justify-between gap-4 py-2">
          <span className="text-sm text-body">{t('issue.modelRateIs', { part })}</span>
          <Money amount={modelRate} large />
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
          <Chip
            label={t('issue.modelRate')}
            on={answer.rateKind === 'model'}
            onToggle={() => onChange({ rateKind: 'model' })}
            disabled={disabled}
          />
          <Chip
            label={t('issue.otherRate')}
            on={answer.rateKind === 'other'}
            onToggle={() => onChange({ rateKind: 'other' })}
            disabled={disabled}
          />
        </div>
        {errors.choice && <FieldError>{errors.choice}</FieldError>}
      </Field>
      {answer.rateKind === 'other' && (
        <div className="flex flex-col gap-2">
          <AmountField
            label={t('issue.otherAmount', { name: contractorName })}
            value={answer.otherRate}
            onChange={(typed) => onChange({ otherRate: typed })}
            error={errors.amount}
            disabled={disabled}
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
    </>
  );
}
