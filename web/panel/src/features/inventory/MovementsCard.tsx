import { useId, type RefObject } from 'react';
import { dayInTehran, formatDate, formatDay } from '@yalfan/shared/format/dates';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { t } from '../../shared/i18n/fa';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { amountText } from './amounts';
import { movementDay, movementTitle } from './movements';
import { stands, stockRows, type Movement, type Stock, type StockRow } from './stock';

interface MovementsCardProps {
  stock: Stock;
  disabled: boolean;
  onTakeBack: (movement: Movement) => void;
  /** Takes the focus after a row is taken back, whose own button is gone. */
  heading: RefObject<HTMLHeadingElement | null>;
}

/**
 * Every purchase and count of a material, the last written first (task 6.2b, ADR 0004): nothing is rubbed out. One
 * taken back stays, struck out, and the row that did it stands above it with why. A count says what was used until it.
 */
export function MovementsCard({ stock, disabled, onTakeBack, heading }: MovementsCardProps) {
  const titleId = useId();

  const columns: Column<StockRow>[] = [
    { header: t('movements.columnDate'), place: 'detail', cell: ({ movement }) => movementDay(movement) },
    {
      header: t('movements.columnEntry'),
      place: 'title',
      cell: (row) => <Entry row={row} disabled={disabled} onTakeBack={onTakeBack} />,
    },
    {
      header: t('movements.columnAmount'),
      place: 'end',
      // Struck out where it no longer counts, and quieter on the row that only says so.
      cell: ({ movement }) => (
        <span
          className={
            movement.reversedBy !== null
              ? 'text-faint line-through'
              : movement.reverses !== null
                ? 'text-faint'
                : 'text-base text-ink'
          }
        >
          {amountText(movement.amount, movement.unit)}
        </span>
      ),
    },
  ];

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('movements.title')} hint={t('movements.hint')} heading={heading} />
      <DataTable
        rows={stockRows(stock.movements)}
        columns={columns}
        rowKey={(row) => row.movement.id}
        label={t('movements.title')}
        emptyText={t('movements.empty')}
        tall
      />
    </Card>
  );
}

interface EntryProps {
  row: StockRow;
  disabled: boolean;
  onTakeBack: (movement: Movement) => void;
}

/** What a row is, what it says beside its amount, and taking it back. */
function Entry({ row: { movement, takesBack }, disabled, onTakeBack }: EntryProps) {
  const reversed = movement.reversedBy !== null;
  const title = movementTitle(movement);

  return (
    <span className="flex min-w-0 flex-col items-start gap-0.5">
      <span className="flex flex-wrap items-center gap-2">
        <span className={reversed ? 'text-faint' : ''}>
          {takesBack ? t('movements.reversalOf', { title, date: movementDay(takesBack) }) : title}
        </span>
        {reversed && <StatusBadge>{t('workOrder.reversed')}</StatusBadge>}
      </span>
      {detailsOf(movement).map((detail) => (
        <span key={detail} className="text-sm text-muted">
          {detail}
        </span>
      ))}
      {movement.used !== null && movement.used < 0 && (
        <StatusBadge tone="warning">
          {t('movements.more', { amount: amountText(-movement.used, movement.unit) })}
        </StatusBadge>
      )}
      {stands(movement) && (
        <Button
          variant="link"
          disabled={disabled}
          onClick={() => onTakeBack(movement)}
          aria-label={t('movements.takeBackLabel', {
            title,
            amount: amountText(movement.amount, movement.unit),
            date: formatDay(movement.occurredOn),
          })}
          className="-ms-1"
        >
          {t('movements.takeBack')}
        </Button>
      )}
    </span>
  );
}

/** The quieter lines under a row's name: when it was written, whether a count has it, what was used, or why. */
function detailsOf(movement: Movement): string[] {
  const lines: string[] = [];
  if (movement.reverses === null) {
    if (dayInTehran(new Date(movement.recordedAt)) !== movement.occurredOn) {
      lines.push(t('movements.recordedOn', { date: formatDate(movement.recordedAt) }));
    }

    if (movement.onShelfAtCount !== null) {
      lines.push(t(movement.onShelfAtCount ? 'movements.onShelf' : 'movements.afterCount'));
    }

    if (movement.used !== null && movement.used >= 0) {
      lines.push(t('movements.used', { amount: amountText(movement.used, movement.unit) }));
    }
  }

  if (movement.reason !== null) {
    lines.push(t('workOrder.reason', { reason: movement.reason }));
  }

  return lines;
}
