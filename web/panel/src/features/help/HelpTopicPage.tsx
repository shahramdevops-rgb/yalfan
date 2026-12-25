import { useId, type ReactNode } from 'react';
import { useParams } from 'react-router';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Notice } from '@yalfan/shared/ui/Notice';
import { NotFoundPage } from '../../app/NotFoundPage';
import { t } from '../../shared/i18n/fa';
import { ButtonLink } from '../../shared/ui/Links';
import { PageHeader } from '../../shared/ui/PageHeader';
import { findTopic, helpAddress, quotedParts } from './help';
import { TopicLinks } from './TopicLinks';

/**
 * One piece of the how-to (task 3.5b, ADR 0091): the steps, the page they start on one tap away,
 * and then what to do when it went wrong, before what is only good to know, because a person who
 * comes back to a piece comes back with a mistake.
 */
export function HelpTopicPage() {
  const { slug } = useParams();
  const topic = findTopic(slug);

  if (!topic) {
    return <NotFoundPage />;
  }

  const { title, intro, steps, mistake, notes = [], see = [], opens, managersOnly } = topic;
  const near = see.map(findTopic).filter((each) => each !== undefined);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader back={{ to: helpAddress, label: t('help.back') }} title={title} hint={intro} />

      <Card gap={6}>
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
              <Text>{step}</Text>
            </li>
          ))}
        </ol>
        <div className="flex">
          <ButtonLink to={opens.to}>{t('help.open', { page: t(opens.page) })}</ButtonLink>
        </div>
      </Card>

      {mistake && (
        <Part title={t('help.mistake')}>
          <Text>{mistake}</Text>
        </Part>
      )}

      {notes.length > 0 && (
        <Part title={t('help.notes')}>
          <ul className="flex list-disc flex-col gap-2 ps-5 marker:text-faint">
            {notes.map((note) => (
              <li key={note}>
                <Text>{note}</Text>
              </li>
            ))}
          </ul>
        </Part>
      )}

      {near.length > 0 && (
        <Part title={t('help.near')}>
          <TopicLinks topics={near} />
        </Part>
      )}
    </div>
  );
}

function Part({ title, children }: { title: string; children: ReactNode }) {
  const titleId = useId();
  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={title} />
      {children}
    </Card>
  );
}

/** A sentence whose quoted words, a button's or a page's name, stand out from the rest. */
function Text({ children }: { children: string }) {
  return (
    <p className="leading-7 text-body">
      {quotedParts(children).map(({ part, quoted }, index) =>
        quoted ? (
          <span key={index} className="font-medium text-ink">
            {part}
          </span>
        ) : (
          part
        ),
      )}
    </p>
  );
}
