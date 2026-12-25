import { Link } from 'react-router';
import type { HelpTopic } from '../../shared/i18n/help.fa';
import { topicAddress } from './help';

/** Pieces of the how-to by their questions, each a whole row to tap. */
export function TopicLinks({ topics }: { topics: readonly HelpTopic[] }) {
  return (
    <ul className="flex flex-col divide-y divide-line-soft">
      {topics.map((topic) => (
        <li key={topic.slug}>
          <Link
            to={topicAddress(topic.slug)}
            className="-mx-2 block rounded-lg px-2 py-3 text-base text-ink hover:bg-subtle focus-visible:outline-2 focus-visible:outline-brand"
          >
            {topic.title}
          </Link>
        </li>
      ))}
    </ul>
  );
}
