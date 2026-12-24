import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Card } from '@yalfan/shared/ui/Card';
import { PagedTable, type Column } from '../../shared/ui/DataTable';
import { PlusIcon } from '../../shared/ui/icons';
import { ButtonLink } from '../../shared/ui/Links';
import { useListAddress } from '../../shared/ui/listAddress';
import { SearchField } from '../../shared/ui/ListSearch';
import { PageHeader } from '../../shared/ui/PageHeader';
import { modelTitle } from './orderForm';
import { orderSearchKey, ordersApi, type OrderListItem } from './ordersApi';

const digits = (value: number) => toPersianDigits(String(value));

const columns: Column<OrderListItem>[] = [
  { header: t('list.columnNumber'), place: 'lead', cell: (order) => digits(order.number) },
  { header: t('orders.columnModel'), place: 'title', cell: (order) => modelTitle(order.product) },
  {
    header: t('orders.columnPieces'),
    place: 'detail',
    cell: (order) => t('orders.pieces', { pieces: digits(order.totalQuantity) }),
  },
];

/**
 * The production orders (ADR 0034): the open ones first, then the closed ones, greyed and marked
 * «بسته», each newest first, twenty at a time, found by the order's number or the model's number or
 * name. An order has no due date, so none is late (ADR 0080): what is late is a work order, on the home
 * page and in the reports. The search and the page are in the address.
 */
export function OrdersPage() {
  const list = useListAddress();
  const { search, page } = list;

  const results = useQuery({
    queryKey: orderSearchKey(search, page),
    queryFn: () => ordersApi.search(search, page),
    placeholderData: keepPreviousData,
  });

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader
        title={t('orders.title')}
        actions={
          <ButtonLink to="/orders/new">
            <PlusIcon />
            {t('orders.new')}
          </ButtonLink>
        }
      />

      <Card gap={4}>
        <SearchField label={t('orders.search')} value={list.typed} onChange={list.setTyped} />
        <PagedTable
          results={results}
          page={page}
          onGo={list.goToPage}
          onReplacePage={list.replacePage}
          pagesLabel={t('orders.pages')}
          columns={columns}
          rowKey={(order) => order.id}
          rowLink={(order) => `/orders/${order.id}`}
          inactive={(order) => order.status === 'closed'}
          inactiveLabel={t('orders.closed')}
          label={t('orders.title')}
          emptyText={search ? t('orders.notFound', { search }) : t('orders.empty')}
        />
      </Card>
    </div>
  );
}
