import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Navigate, useParams } from 'react-router';
import { upsert } from '../../shared/api/listCache';
import { attempt } from '../../shared/api/refusal';
import { byPersianName } from '../../shared/format/persianOrder';
import { t } from '../../shared/i18n/fa';
import { AddNameForm } from '../../shared/ui/AddNameForm';
import { Card } from '@yalfan/shared/ui/Card';
import { InlineName } from '../../shared/ui/InlineName';
import { NameList } from '../../shared/ui/NameList';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { TabLinks } from '../../shared/ui/TabLinks';
import {
  catalogKinds,
  catalogListKey,
  catalogLists,
  isCatalogKind,
  type CatalogKind,
  type CatalogListItem,
} from './catalogListsApi';
import { languageNames, languages, type Language } from './translations';

/**
 * Fabrics, prints and categories on one page with a tab each, because the three work exactly
 * alike and the sidebar stays short for the operator (decided 1405/09/03). The tab is in the
 * address, so a reload or a bookmark opens the same list.
 */
export function CatalogListsPage() {
  const { kind } = useParams();
  if (!isCatalogKind(kind)) {
    return <Navigate to={`/lists/${catalogKinds[0]}`} replace />;
  }

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('lists.title')} hint={t('lists.hint')} />

      <TabLinks
        label={t('lists.title')}
        tabs={catalogKinds.map((tab) => ({ to: `/lists/${tab}`, label: t(`lists.tab.${tab}`) }))}
      />

      <Card>
        <CatalogList key={kind} kind={kind} />
      </Card>
    </div>
  );
}

function CatalogList({ kind }: { kind: CatalogKind }) {
  const queryClient = useQueryClient();
  const key = catalogListKey(kind);
  const endpoints = catalogLists[kind];
  const list = useQuery({ queryKey: key, queryFn: endpoints.list });

  const put = (item: CatalogListItem) =>
    queryClient.setQueryData<CatalogListItem[]>(key, (items) => upsert(items, item));

  return (
    <div className="flex flex-col gap-6">
      <AddNameForm
        label={t(`lists.add.${kind}`)}
        hint={t(`lists.about.${kind}`)}
        onAdd={(name) => attempt(() => endpoints.create(name), put, 'name')}
      />

      {list.isPending && <ListSkeleton />}
      {list.isError && <LoadError error={list.error} onRetry={() => void list.refetch()} />}
      {list.data && (
        <NameList
          items={byPersianName(list.data)}
          onRename={(id, name) => attempt(() => endpoints.rename(id, name), put, 'name')}
          onSetActive={(id, isActive) => attempt(() => endpoints.setActive(id, isActive), put)}
          emptyText={t(`lists.empty.${kind}`)}
          renderDetail={(item) => (
            <InOtherLanguages
              item={item}
              onSave={(language, name) => attempt(() => endpoints.translate(item.id, language, name), put, 'name')}
            />
          )}
        />
      )}
    </div>
  );
}

interface InOtherLanguagesProps {
  item: CatalogListItem;
  /** Answers the message to show when the API refuses, or nothing. */
  onSave: (language: Language, name: string) => Promise<string | undefined>;
}

/**
 * The item's name on the store's Arabic and English pages (task 11.5c, ADR 0084), each edited where it stands
 * like the Persian one, and emptied to take it off. Here and not on a model's page, because every model has it.
 */
function InOtherLanguages({ item, onSave }: InOtherLanguagesProps) {
  return (
    <div className="grid gap-x-6 text-sm sm:grid-cols-2">
      {languages.map((language) => {
        const label = t('lists.nameIn', { language: t(languageNames[language]), name: item.name });
        return (
          <div key={language} role="group" aria-label={label} className="flex min-h-8 min-w-0 items-center gap-3">
            <span className="w-14 shrink-0 text-muted">{t(languageNames[language])}</span>
            <InlineName
              small
              allowEmpty
              written={language}
              maxLength={50}
              value={item.translations[language] ?? ''}
              label={label}
              placeholder={t('lists.nameInEmpty')}
              muted={!item.isActive}
              onSave={(name) => onSave(language, name)}
            />
          </div>
        );
      })}
    </div>
  );
}
