import { useId, type ReactNode } from 'react';
import { useParams } from 'react-router';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { NotFoundPage } from '../../app/NotFoundPage';
import { t } from '../../shared/i18n/fa';
import { PageHeader } from '../../shared/ui/PageHeader';
import { findTopic, helpAddress } from './help';
import { HelpText } from './HelpText';
import { TopicLinks } from './TopicLinks';
import { TopicSteps } from './TopicSteps';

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

  const { title, intro, mistake, notes = [], see = [] } = topic;
  const near = see.map(findTopic).filter((each) => each !== undefined);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader back={{ to: helpAddress, label: t('help.back') }} title={title} hint={intro} />

      <Card gap={6}>
        <TopicSteps topic={topic} />
      </Card>

      {mistake && (
        <Part title={t('help.mistake')}>
          <HelpText>{mistake}</HelpText>
        </Part>
      )}

      {notes.length > 0 && (
        <Part title={t('help.notes')}>
          <ul className="flex list-disc flex-col gap-2 ps-5 marker:text-faint">
            {notes.map((note) => (
              <li key={note}>
                <HelpText>{note}</HelpText>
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
