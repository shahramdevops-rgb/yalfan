import type { ReactNode } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Notice } from '@yalfan/shared/ui/Notice';
import { t } from '../../shared/i18n/fa';
import type { HelpTopic } from '../../shared/i18n/help.fa';
import { ButtonLink } from '../../shared/ui/Links';
import { HelpText } from './HelpText';

/** A piece's steps and the page they start on, on the piece's own page and under the assistant's answer. */
export function TopicSteps({ topic, more }: { topic: HelpTopic; more?: ReactNode }) {
  const { steps, opens, managersOnly } = topic;
  return (
    <>
      {managersOnly && <Notice tone="warning">{t('help.managersOnly')}</Notice>}
      <ol className="flex flex-col gap-4">
        {steps.map((step, index) => (
          <li key={step} className="flex gap-3">
            <span
              aria-hidden
              className="flex size-7 shrink-0 items-center justify-center rounded-full bg-brand-soft text-sm font-bold text-brand-strong"
            >
              {toPersianDigits(String(index + 1))}
            </span>
            <HelpText>{step}</HelpText>
          </li>
        ))}
      </ol>
      <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
        <ButtonLink to={opens.to}>{t('help.open', { page: t(opens.page) })}</ButtonLink>
        {more}
      </div>
    </>
  );
}
