import { useQuery } from '@tanstack/react-query';
import { magnitude, sideOf } from '@yalfan/shared/format/balance';
import { formatDate, formatDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { statementOf, type LedgerRow } from '@yalfan/shared/format/ledger';
import type { RialAmount } from '@yalfan/shared/format/money';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { MaskedIban } from '@yalfan/shared/ui/MaskedIban';
import { Money } from '@yalfan/shared/ui/Money';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { useId } from 'react';
import { ownApi, ownKeys, type OwnAccount, type OwnLedgerEntry, type OwnSettlement } from '../../shared/api/own';
import { t } from '../../shared/i18n/fa';
import { AppLink, BackLink, rowLink } from '../../shared/ui/Links';
import { LoadError, Skeleton } from '../../shared/ui/QueryStates';
import { workOrderAddress } from '../work/work';
import { accountLines, entryLines, lineTitle, settlementAddress, workOrderOfEntry } from './account';
import { Balance } from './Balance';

const digits = (value: number) => toPersianDigits(String(value));

/**
 * His account (10.4e, ADR 0051): his balance and how his statement reaches it from his last settlement,
 * then every entry, the newest first, with the balance after each, and each settlement at its place
 * among them, opening its receipt. Read only: nothing is done here.
 */
export function AccountPage() {
  const account = useQuery({ queryKey: ownKeys.account, queryFn: ownApi.account });

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <BackLink to="/" />
        <h1 className="text-2xl font-bold">{t('account.title')}</h1>
      </div>
      {account.isPending ? (
        <Card>
          <Skeleton rows={4} />
        </Card>
      ) : account.isError ? (
        <Card>
          <LoadError error={account.error} onRetry={() => void account.refetch()} />
        </Card>
      ) : (
        <>
          <BalanceCard account={account.data} />
          <LedgerCard account={account.data} />
        </>
      )}
    </div>
  );
}

/**
 * His balance, and under it the statement's three figures (ADR 0040 point 34): what was brought forward
 * from his last settlement, what he earned since and what he was paid or had taken off since, so he sees
 * how his balance is reached without reading every row. Before his first settlement, the two sums of
 * the whole account.
 */
function BalanceCard({ account }: { account: OwnAccount }) {
  const titleId = useId();
  const { from, broughtForward, earned, taken } = statementOf(account);

  return (
    <Card labelledBy={titleId} gap={4}>
      <Balance balance={account.balance} titleId={titleId} />
      {account.entries.length > 0 && (
        <dl className="flex flex-col border-t border-line-soft pt-1">
          {from && (
            <Figure
              label={t('account.fromSettlement', { number: digits(from.number), date: formatDate(from.recordedAt) })}
              balance={broughtForward}
            />
          )}
          <Figure label={t(from ? 'account.earnedSince' : 'account.earnedAll')} amount={earned} />
          <Figure label={t(from ? 'account.takenSince' : 'account.takenAll')} amount={taken} />
        </dl>
      )}
    </Card>
  );
}

/** A figure of the statement: its words, and beside it the amount, or a balance with the word of a debt. */
function Figure({ label, amount, balance }: { label: string; amount?: RialAmount; balance?: RialAmount }) {
  return (
    <div className="flex items-start justify-between gap-4 border-b border-line-soft py-2.5 last:border-b-0">
      <dt className="flex min-w-0 flex-col items-start gap-1 text-sm text-body">
        {label}
        {balance !== undefined && <Debt balance={balance} />}
      </dt>
      <dd className="shrink-0">
        <Money amount={balance === undefined ? (amount ?? 0) : magnitude(balance)} />
      </dd>
    </div>
  );
}

/** «بدهی» beside a balance he owes, since the figure carries no minus. */
function Debt({ balance }: { balance: RialAmount }) {
  return sideOf(balance) === 'owes' ? <StatusBadge tone="warning">{t('account.debt')}</StatusBadge> : null;
}

/**
 * Every entry of his account, the newest first, as the panel's ledger shows it to the office, each with
 * the balance after it; and each settlement where the notebook closed its page. Nothing is rubbed out:
 * an entry taken back stays, struck out, under its reversal.
 */
function LedgerCard({ account }: { account: OwnAccount }) {
  const titleId = useId();
  const lines = accountLines(account);

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('account.ledger')} hint={t('account.ledgerHint')} />
      {lines.length === 0 ? (
        <p className="text-body">{t('account.noEntries')}</p>
      ) : (
        <ol className="-my-3 flex flex-col divide-y divide-line-soft">
          {lines.map((line) =>
            line.kind === 'entry' ? (
              <EntryLine key={line.row.entry.id} row={line.row} />
            ) : (
              <SettlementLine key={line.settlement.id} settlement={line.settlement} />
            ),
          )}
        </ol>
      )}
    </Card>
  );
}

/**
 * An entry as his statement says it: its name, what it pays or where it went or why, its day, its
 * amount, and the balance after it. The amount has no minus (ADR 0051): its name says which way it
 * goes, and the balance after it what it did. One that names a work order opens that work order.
 */
function EntryLine({ row }: { row: LedgerRow<OwnLedgerEntry> }) {
  const { entry } = row;
  const reversed = entry.reversedBy !== null;
  const workOrder = workOrderOfEntry(entry);
  const tone = reversed ? 'text-faint' : workOrder ? 'text-brand' : 'text-ink';

  const content = (
    <>
      <span className="flex items-start justify-between gap-4">
        <span className="flex min-w-0 flex-col gap-0.5">
          <span className="flex flex-wrap items-center gap-2">
            <span className={`font-medium ${tone}`}>{lineTitle(row)}</span>
            {reversed && <StatusBadge>{t('workOrder.reversed')}</StatusBadge>}
          </span>
          {entry.transfer && (
            <span className="text-sm text-body">
              {t('account.sentOn', { date: formatDay(entry.transfer.paidOn) })}{' '}
              <MaskedIban masked={entry.transfer.maskedIban} />
            </span>
          )}
          {entryLines(entry).map((line) => (
            <span key={line} className="text-sm wrap-break-word text-body">
              {line}
            </span>
          ))}
          <span className="text-xs text-muted">{formatDate(entry.recordedAt)}</span>
        </span>
        <span className={`shrink-0 ${reversed ? 'line-through' : ''}`}>
          <Money amount={magnitude(row.earned ?? row.taken ?? 0)} muted={reversed} />
        </span>
      </span>
      <BalanceLine label={t('account.balanceAfter')} balance={row.balance} />
    </>
  );

  return (
    <li>
      {workOrder ? (
        <AppLink to={workOrderAddress(workOrder)} className={`${rowLink} gap-2 hover:bg-subtle`}>
          {content}
        </AppLink>
      ) : (
        <div className="flex flex-col gap-2 py-3">{content}</div>
      )}
    </li>
  );
}

/**
 * A settlement at its place among the entries, opening its receipt: its number and day, how many work
 * orders it closed, and his balance at that moment as the API adds it up. No amount where an entry has
 * one: a settlement moves no money (ADR 0040 point 1).
 */
function SettlementLine({ settlement }: { settlement: OwnSettlement }) {
  return (
    <li className="py-1">
      <AppLink to={settlementAddress(settlement.number)} className={`${rowLink} gap-2 bg-subtle hover:bg-fill`}>
        <span className="flex flex-col gap-0.5">
          <span className="font-bold text-brand">{t('account.settlement', { number: digits(settlement.number) })}</span>
          <span className="text-sm text-body">
            {t('account.settledCount', { count: digits(settlement.workOrders.length) })}
          </span>
          <span className="text-xs text-muted">{formatDate(settlement.recordedAt)}</span>
        </span>
        <BalanceLine label={t('account.balanceThen')} balance={settlement.balance} />
      </AppLink>
    </li>
  );
}

/** A balance on a row of its own under what made it, with its words and the word of a debt. */
function BalanceLine({ label, balance }: { label: string; balance: RialAmount }) {
  return (
    <span className="flex items-start justify-between gap-4">
      <span className="flex shrink-0 flex-col items-start gap-1 text-sm whitespace-nowrap text-muted">
        {label}
        <Debt balance={balance} />
      </span>
      <span className="min-w-0">
        <Money amount={magnitude(balance)} />
      </span>
    </span>
  );
}
