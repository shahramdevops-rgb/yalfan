import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Card } from '@yalfan/shared/ui/Card';
import { t } from '../../shared/i18n/fa';
import { PagedTable, type Column } from '../../shared/ui/DataTable';
import { PlusIcon } from '../../shared/ui/icons';
import { ButtonLink } from '../../shared/ui/Links';
import { useListAddress } from '../../shared/ui/listAddress';
import { SearchField } from '../../shared/ui/ListSearch';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Switch } from '../../shared/ui/Switch';
import { amountText, unitWord } from './amounts';
import { materialSearchKey, materialsApi, type Material } from './materialsApi';

/** A material's name, what it is counted in, and when to say it is running out. */
const columns: Column<Material>[] = [
  { header: t('list.columnName'), place: 'title', cell: (item) => item.name },
  { header: t('materials.unit'), place: 'detail', cell: (item) => unitWord(item.unit) },
  {
    header: t('materials.lowLevel'),
    place: 'detail',
    cell: (item) => item.lowLevel !== null && t('materials.below', { amount: amountText(item.lowLevel, item.unit) }),
    cardCell: (item) =>
      item.lowLevel !== null && t('materials.warnsBelow', { amount: amountText(item.lowLevel, item.unit) }),
  },
];

/**
 * What the workshop buys and uses up, in Persian alphabetical order, twenty at a time, found by part of the name
 * (task 6.1, ADR 0004). Only those in use unless the switch asks for the others too, as for the people (ADR 0025).
 */
export function MaterialsPage() {
  const list = useListAddress();
  const { search, page, withInactive } = list;

  const results = useQuery({
    queryKey: materialSearchKey(search, withInactive, page),
    queryFn: () => materialsApi.search(search, withInactive, page),
    placeholderData: keepPreviousData,
  });

  const emptyText = search
    ? t('materials.notFound', { search })
    : withInactive
      ? t('materials.empty')
      : t('materials.noActive');

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader
        title={t('materials.title')}
        hint={t('materials.hint')}
        actions={
          <ButtonLink to="/materials/new">
            <PlusIcon />
            {t('materials.new')}
          </ButtonLink>
        }
      />

      <Card gap={4}>
        <SearchField label={t('materials.search')} value={list.typed} onChange={list.setTyped} />
        <div className="flex items-center gap-3">
          <Switch checked={withInactive} onChange={list.showInactive} label={t('materials.withInactive')} />
          <span className="text-sm text-label" aria-hidden>
            {t('materials.withInactive')}
          </span>
        </div>

        <PagedTable
          results={results}
          page={page}
          onGo={list.goToPage}
          onReplacePage={list.replacePage}
          pagesLabel={t('materials.pages')}
          columns={columns}
          rowKey={(item) => item.id}
          rowLink={(item) => `/materials/${item.id}`}
          inactive={(item) => !item.isActive}
          label={t('materials.title')}
          emptyText={emptyText}
        />
      </Card>
    </div>
  );
}
