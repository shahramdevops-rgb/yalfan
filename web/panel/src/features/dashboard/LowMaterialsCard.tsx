import { useQuery } from '@tanstack/react-query';
import { useId } from 'react';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { t } from '../../shared/i18n/fa';
import { DataTable } from '../../shared/ui/DataTable';
import { TextLink } from '../../shared/ui/Links';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { lowKey, stockApi } from '../inventory/stockApi';
import { stockColumns } from '../inventory/stockColumns';

/**
 * Every material that is running out (task 6.2b, ADR 0004 point 27), all of them, as with the late work orders. With
 * none the card stays and says of what it speaks, those counted and watched: one never counted may be gone as well.
 */
export function LowMaterialsCard() {
  const titleId = useId();
  const low = useQuery({ queryKey: lowKey, queryFn: stockApi.low });
  const onlyKept = useOnlyKept(low);

  return (
    <Card labelledBy={titleId} gap={4}>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <CardHeader id={titleId} title={t('dashboard.low')} hint={t('dashboard.lowHint')} />
        <TextLink to="/materials">{t('dashboard.allMaterials')}</TextLink>
      </div>
      {isReading(low) ? (
        <ListSkeleton rows={2} />
      ) : low.data && !onlyKept ? (
        <DataTable
          rows={low.data}
          columns={stockColumns}
          rowKey={(item) => item.id}
          rowLink={(item) => `/materials/${item.id}`}
          label={t('dashboard.low')}
          emptyText={t('dashboard.noneLow')}
          wrapDetails
        />
      ) : (
        <LoadError error={low.error} onRetry={() => void low.refetch()} />
      )}
    </Card>
  );
}
