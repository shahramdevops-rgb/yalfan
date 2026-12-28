import type { ReactNode } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Notice } from '@yalfan/shared/ui/Notice';
import { t } from '../../shared/i18n/fa';
import type { HelpTopic } from '../../shared/i18n/help.fa';
import { ButtonLink } from '../../shared/ui/Links';
import { useSession } from '../auth/useSession';
import { maySeeMoney } from '../money/money';
import { HelpText } from './HelpText';

/** A piece's steps and the page they start on, on the piece's own page and under the assistant's answer. */
export function TopicSteps({ topic, more }: { topic: HelpTopic; more?: ReactNode }) {
  const { steps, opens, managersOnly } = topic;
  const session = useSession();
  // «بانک و صندوق» is the one page the operator has no way into, so they are not led to «پیدا نشد».
  const hasPage = !opens.managersOnly || maySeeMoney(session.status === 'signedIn' ? session.user.role : undefined);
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
        {hasPage && <ButtonLink to={opens.to}>{t('help.open', { page: t(opens.page) })}</ButtonLink>}
        {more}
      </div>
    </>
  );
}
