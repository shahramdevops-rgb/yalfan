import { useId } from 'react';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { t } from '../../shared/i18n/fa';
import type { HelpTopic } from '../../shared/i18n/help.fa';
import { TextLink } from '../../shared/ui/Links';
import { topicAddress } from './help';
import { HelpText } from './HelpText';
import { TopicLinks } from './TopicLinks';
import { TopicSteps } from './TopicSteps';

/**
 * What the assistant found (task 3.11, ADR 0092): its own sentence, then the first piece's steps as the how-to writes
 * them, never as the model does, because a step it made up would mislead. The other pieces are one tap away.
 */
export function Answer({ sentence, topics }: { sentence?: string | null; topics: readonly HelpTopic[] }) {
  const titleId = useId();
  const alsoId = useId();
  const [first, ...others] = topics;
  if (!first) {
    return null;
  }

  return (
    <>
      <Card labelledBy={titleId} gap={6}>
        <div className="flex flex-col gap-2">
          <CardHeader id={titleId} title={first.title} />
          {sentence && <HelpText>{sentence}</HelpText>}
        </div>
        <TopicSteps topic={first} more={<TextLink to={topicAddress(first.slug)}>{t('help.more')}</TextLink>} />
        <p className="text-sm text-muted">{t('help.answeredBy')}</p>
      </Card>

      {others.length > 0 && (
        <Card labelledBy={alsoId} gap={4}>
          <CardHeader id={alsoId} title={t('help.also')} />
          <TopicLinks topics={others} />
        </Card>
      )}
    </>
  );
}
