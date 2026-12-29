import type { UseQueryResult } from '@tanstack/react-query';
import { useId, type RefObject } from 'react';
import { magnitude } from '@yalfan/shared/format/balance';
import { dayInTehran, formatDate, formatDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { formatRial } from '@yalfan/shared/format/money';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Money } from '@yalfan/shared/ui/Money';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { t } from '../../shared/i18n/fa';
import { PagedTable, type Column } from '../../shared/ui/DataTable';
import { TextLink } from '../../shared/ui/Links';
import { accountAddress } from '../ledger/account';
import { cameIn, mayBeTakenBack, moneyAccountAddress, movementTitle } from './money';
import type { MoneyAccountPageData, MoneyMovement } from './moneyApi';

interface MoneyRowsCardProps {
  rows: UseQueryResult<MoneyAccountPageData['latest']>;
  page: number;
  onGo: (page: number) => void;
  onReplacePage: (page: number) => void;
  disabled: boolean;
  onTakeBack: (movement: MoneyMovement) => void;
  /** Takes the focus after a row is taken back, whose own button is gone. */
  heading: RefObject<HTMLHeadingElement | null>;
}

/**
 * Every row of an account, the last written first (task 7.1b, ADR 0093): nothing is rubbed out. One taken back stays,
 * struck out, and the row that did it stands above it, in the same column with a minus, with why.
 */
export function MoneyRowsCard({ rows, page, onGo, onReplacePage, disabled, onTakeBack, heading }: MoneyRowsCardProps) {
  const titleId = useId();

  const columns: Column<MoneyMovement>[] = [
    // Of a row that takes another back, the day it was written: its name says the other's.
    {
      header: t('movements.columnDate'),
      place: 'detail',
      cell: (row) => (row.reverses === null ? formatDay(row.occurredOn) : formatDate(row.recordedAt)),
    },
    {
      header: t('movements.columnEntry'),
      place: 'title',
      cell: (row) => <Entry movement={row} disabled={disabled} onTakeBack={onTakeBack} />,
    },
    {
      header: t('moneyRows.columnIn'),
      place: 'amount',
      cell: (row) => cameIn(row) && <Amount movement={row} />,
    },
    {
      header: t('moneyRows.columnOut'),
      place: 'amount',
      cell: (row) => !cameIn(row) && <Amount movement={row} />,
    },
  ];

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('moneyRows.title')} hint={t('movements.hint')} heading={heading} />
      <PagedTable
        results={rows}
        page={page}
        onGo={onGo}
        onReplacePage={onReplacePage}
        pagesLabel={t('moneyRows.pages')}
        columns={columns}
        rowKey={(row) => row.id}
        label={t('moneyRows.title')}
        emptyText={t('moneyRows.empty')}
        tall
      />
    </Card>
  );
}

/** In its column with no minus; struck out once taken back, and negative on the row that takes it back. */
function Amount({ movement }: { movement: MoneyMovement }) {
  const struck = movement.reversedBy !== null;
  const amount = Math.abs(movement.amount);
  return (
    <span className={struck ? 'text-faint line-through' : ''}>
      <Money amount={movement.reverses === null ? amount : -amount} muted={struck} />
    </span>
  );
}

interface EntryProps {
  movement: MoneyMovement;
  disabled: boolean;
  onTakeBack: (movement: MoneyMovement) => void;
}

/**
 * What a row is, what it was for or why it was taken back, and taking it back. A payment leads to the contractor's
 * account, where it was recorded and where it is taken back.
 */
function Entry({ movement, disabled, onTakeBack }: EntryProps) {
  const { reverses, reversedBy, reason, otherAccount, payment, expenseCategory } = movement;
  const title = movementTitle(movement);
  const date = formatDay(movement.occurredOn);

  return (
    <span className="flex min-w-0 flex-col items-start gap-0.5">
      <span className="flex flex-wrap items-center gap-2">
        <span className={reversedBy === null ? '' : 'text-faint'}>
          {reverses !== null ? (
            t('movements.reversalOf', { title, date })
          ) : otherAccount ? (
            <TextLink to={moneyAccountAddress(otherAccount.id)}>{title}</TextLink>
          ) : payment ? (
            <TextLink to={accountAddress(payment.contractorId)}>{title}</TextLink>
          ) : (
            title
          )}
        </span>
        {reversedBy !== null && <StatusBadge>{t('workOrder.reversed')}</StatusBadge>}
      </span>
      {reason !== null && (
        <span className="text-sm text-muted">
          {/* Under a category's name the words are more about it («اجاره»، «آذر»), not what the money was for. */}
          {reverses === null && expenseCategory
            ? reason
            : t(reverses === null ? 'account.for' : 'workOrder.reason', { reason })}
        </span>
      )}
      {reverses === null && payment?.bankReference && (
        <span className="text-sm text-muted">
          {t('account.reference')} <bdi>{toPersianDigits(payment.bankReference)}</bdi>
        </span>
      )}
      {reverses === null && dayInTehran(new Date(movement.recordedAt)) !== movement.occurredOn && (
        <span className="text-sm text-muted">
          {t('movements.recordedOn', { date: formatDate(movement.recordedAt) })}
        </span>
      )}
      {mayBeTakenBack(movement) && (
        <Button
          variant="link"
          disabled={disabled}
          onClick={() => onTakeBack(movement)}
          aria-label={t('movements.takeBackLabel', { title, amount: formatRial(magnitude(movement.amount)), date })}
          className="-ms-1"
        >
          {t('movements.takeBack')}
        </Button>
      )}
    </span>
  );
}
