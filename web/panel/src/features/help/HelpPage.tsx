import { useId } from 'react';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { t } from '../../shared/i18n/fa';
import { helpGroups, helpTopics } from '../../shared/i18n/help.fa';
import { SearchField } from '../../shared/ui/ListSearch';
import { useListAddress } from '../../shared/ui/listAddress';
import { PageHeader } from '../../shared/ui/PageHeader';
import { findTopics } from './help';
import { TopicLinks } from './TopicLinks';

/**
 * The how-to (task 3.5b, ADR 0091): every job by its question, under the part of the day's work it
 * belongs to, and a box that finds one by asking. For every staff role, and with nothing of the
 * workshop's records in it, so it asks the API for nothing.
 */
export function HelpPage() {
  const { typed, setTyped } = useListAddress();
  const found = findTopics(typed);

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('help.title')} hint={t('help.hint')} />

      <SearchField label={t('help.search')} value={typed} onChange={setTyped} />

      {/* Always present, so a screen reader hears that nothing was found as it is typed. */}
      <div aria-live="polite" className="empty:hidden">
        {found?.length === 0 && <p className="text-body">{t('help.notFound', { search: typed.trim() })}</p>}
      </div>

      {found && found.length > 0 ? (
        <Card gap={4}>
          <CardHeader title={t('help.found')} />
          <TopicLinks topics={found} />
        </Card>
      ) : (
        // With nothing found, the whole list still stands under the sentence that says so.
        helpGroups.map((group) => <Group key={group} group={group} />)
      )}
    </div>
  );
}

function Group({ group }: { group: (typeof helpGroups)[number] }) {
  const titleId = useId();
  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t(`help.group.${group}`)} />
      <TopicLinks topics={helpTopics.filter((topic) => topic.group === group)} />
    </Card>
  );
}
