import { formatDate, formatDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import type { RialAmount } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { DataTable, type Column } from '../../shared/ui/DataTable';
import { TextLink } from '../../shared/ui/Links';
import { Money } from '@yalfan/shared/ui/Money';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { workOrderAddress } from '../production/receiveSteps';
import { accountSums, ledgerRows, type LedgerRow as Row } from '@yalfan/shared/format/ledger';
import { entryTitle, mayBeTakenBack } from './account';
import { magnitude, sideOf } from '@yalfan/shared/format/balance';
import type { ContractorAccount, LedgerEntry } from './accountApi';
import { MaskedIban } from '@yalfan/shared/ui/MaskedIban';

const digits = (value: number) => toPersianDigits(String(value));

type LedgerRow = Row<LedgerEntry>;

/** The work order an entry names, whose page it opens. */
function workOrderOf(entry: LedgerEntry): string | null {
  return entry.payLine?.workOrderId ?? entry.workOrder?.id ?? null;
}

interface LedgerTableProps {
  account: ContractorAccount;
  canTakeBack: boolean;
  disabled: boolean;
  onTakeBack: (entry: LedgerEntry) => void;
}

/**
 * The account's entries, the last first, each with the balance after it, and what the two columns
 * add up to (task 2.10): the notebook's page, where nothing is rubbed out. An entry taken back stays,
 * struck out, and its reversal stands above it with the reason.
 */
export function LedgerTable({ account, canTakeBack, disabled, onTakeBack }: LedgerTableProps) {
  const sums = accountSums(account.entries);

  const columns: Column<LedgerRow>[] = [
    { header: t('account.columnDate'), place: 'detail', cell: ({ entry }) => formatDate(entry.recordedAt) },
    {
      header: t('account.columnEntry'),
      place: 'title',
      cell: (row) => (
        <EntryText
          row={row}
          onTakeBack={canTakeBack && mayBeTakenBack(row.entry) ? () => onTakeBack(row.entry) : undefined}
          disabled={disabled}
        />
      ),
      footer: t('account.sum'),
    },
    {
      header: t('account.earned'),
      place: 'amount',
      cell: (row) => row.earned && <Amount amount={row.earned} struck={row.entry.reversedBy !== null} />,
      footer: <Money amount={sums.earned} />,
    },
    {
      header: t('account.columnTaken'),
      place: 'amount',
      cell: (row) => row.taken && <Amount amount={row.taken} struck={row.entry.reversedBy !== null} />,
      footer: <Money amount={sums.taken} />,
    },
    {
      header: t('account.columnBalance'),
      place: 'amount',
      cell: (row) => <RunningBalance balance={row.balance} />,
      footer: <RunningBalance balance={account.balance} />,
    },
  ];

  return (
    <DataTable
      rows={ledgerRows(account.entries)}
      columns={columns}
      rowKey={(row) => row.entry.id}
      label={t('account.ledger')}
      emptyText={t('account.noEntries')}
      tall
    />
  );
}

/** An amount that no longer counts is struck out: its reversal takes it back in the same column. */
function Amount({ amount, struck }: { amount: RialAmount; struck: boolean }) {
  return (
    <span className={struck ? 'text-faint line-through' : ''}>
      <Money amount={amount} muted={struck} />
    </span>
  );
}

/** A balance in a row: the figure, and the word when he owes it. */
function RunningBalance({ balance }: { balance: RialAmount }) {
  return (
    <span className="flex flex-col gap-0.5">
      <Money amount={magnitude(balance)} />
      {sideOf(balance) === 'owes' && (
        <span>
          <StatusBadge tone="warning">{t('account.debt')}</StatusBadge>
        </span>
      )}
    </span>
  );
}

interface EntryTextProps {
  row: LedgerRow;
  /** Given for an entry this person may take back. */
  onTakeBack?: () => void;
  disabled: boolean;
}

/** What an entry is, what it was for or where it went, and taking it back. */
function EntryText({ row: { entry, takesBack }, onTakeBack, disabled }: EntryTextProps) {
  const reversed = entry.reversedBy !== null;
  const title = entryTitle(takesBack ?? entry);
  const workOrder = workOrderOf(entry);

  return (
    <span className="flex min-w-0 flex-col items-start gap-0.5">
      <span className="flex flex-wrap items-center gap-2">
        <span className={reversed ? 'text-faint' : ''}>
          {takesBack ? (
            t('account.reversalOf', { title, date: formatDate(takesBack.recordedAt) })
          ) : workOrder ? (
            <TextLink to={workOrderAddress(workOrder)}>{title}</TextLink>
          ) : (
            title
          )}
        </span>
        {reversed && <StatusBadge>{t('workOrder.reversed')}</StatusBadge>}
      </span>
      <EntryDetail entry={entry} />
      {onTakeBack && (
        <Button
          variant="link"
          disabled={disabled}
          onClick={onTakeBack}
          aria-label={t('account.takeBackLabel', { title, date: formatDate(entry.recordedAt) })}
          className="-ms-1"
        >
          {t('account.takeBack')}
        </Button>
      )}
    </span>
  );
}

/**
 * The quieter lines under an entry's name: the pieces it pays, where a transfer went, or why. The printed
 * statement says the same, smaller (`small`), so a page holds the rows since a settlement; it leaves out which of the
 * workshop's accounts a transfer left, which is the workshop's own business (task 7.1c).
 */
export function EntryDetail({ entry, small = false }: { entry: LedgerEntry; small?: boolean }) {
  const { payLine, transfer, reason } = entry;
  const line = `${small ? 'text-xs' : 'text-sm'} text-muted`;

  return (
    <>
      {payLine && (
        <span className={line}>
          {t('account.pieces', { delivery: digits(payLine.deliveryNumber), count: digits(payLine.pieces) })}
        </span>
      )}
      {transfer && (
        <span className={line}>
          {t('account.sentOn', { date: formatDay(transfer.paidOn) })} <MaskedIban masked={transfer.maskedIban} />
        </span>
      )}
      {!small && transfer?.fromAccount && (
        <span className={line}>{t('account.sentFrom', { name: transfer.fromAccount.name })}</span>
      )}
      {transfer?.bankReference && (
        <span className={line}>
          {t('account.reference')} <bdi>{toPersianDigits(transfer.bankReference)}</bdi>
        </span>
      )}
      {reason && <span className={line}>{t(entry.reverses ? 'workOrder.reason' : 'account.for', { reason })}</span>}
    </>
  );
}
