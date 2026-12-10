import type { ReactNode } from 'react';
import { formatDate } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import type { RialAmount } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import { Money } from '@yalfan/shared/ui/Money';
import { PaperHeader, PrintSheet } from '../../shared/ui/PrintSheet';
import { jobTitle } from '../production/issueSteps';
import { statementOf, type LedgerRow as Row } from '@yalfan/shared/format/ledger';
import { balanceWord, entryTitle } from './account';
import { magnitude, sideOf } from '@yalfan/shared/format/balance';
import type { ContractorAccount, LedgerEntry } from './accountApi';
import { EntryDetail } from './LedgerTable';
import type { Settlement } from './settling';

const digits = (value: number) => toPersianDigits(String(value));

type LedgerRow = Row<LedgerEntry>;

/** The cells of a table on paper: the heading over a column, and a cell, each at the top of its row. */
const head = 'py-2 pe-3 text-start align-bottom text-xs font-medium text-body last:pe-0';
const cell = 'py-1 pe-3 align-top last:pe-0';

/**
 * What the account's page prints (task 2.10c, ADR 0040 points 31 to 38), one paper at a time, since every
 * sheet in the page would be printed: the receipt of the settlement asked for while it is printed, and
 * otherwise the statement, so Ctrl+P on the page prints the statement too. Nothing for an account with no
 * entry, which has nothing to say.
 */
export function AccountPaper({ account, receipt }: { account: ContractorAccount; receipt: string | null }) {
  const settlement = receipt === null ? undefined : account.settlements.find((each) => each.id === receipt);
  if (settlement) {
    return (
      <PrintSheet paper="a5">
        <ReceiptPaper settlement={settlement} name={account.contractor.fullName} />
      </PrintSheet>
    );
  }

  if (account.entries.length === 0) {
    return null;
  }

  return (
    <PrintSheet paper="a4">
      <StatementPaper account={account} />
    </PrintSheet>
  );
}

/**
 * The statement, on A4 upright: his entries since his last settlement, the oldest first as the notebook
 * reads, after the balance brought forward from it, and what they come to. Each row says what the ledger
 * on the screen says of it, from the same code: a transfer its day, masked IBAN and bank's number, a
 * credit its work order, what was taken back struck through beside its reversal.
 */
function StatementPaper({ account }: { account: ContractorAccount }) {
  const { contractor, entries } = account;
  const statement = statementOf(account);
  const { from, rows } = statement;
  const name = contractor.fullName;

  return (
    <section className="flex flex-col gap-3 text-ink" aria-label={t('statement.title')}>
      <PaperHeader title={t('statement.title')} />
      <Whose name={name}>
        {from
          ? t('statement.fromSettlement', {
              number: digits(from.number),
              from: formatDate(from.recordedAt),
              to: formatDate(new Date()),
            })
          : t('statement.fromStart', { from: formatDate(entries[0]!.recordedAt), to: formatDate(new Date()) })}
      </Whose>

      <table className="w-full table-fixed border-collapse text-sm">
        <colgroup>
          <col className="w-[13%]" />
          <col />
          <col className="w-[20%]" />
          <col className="w-[20%]" />
          <col className="w-[20%]" />
        </colgroup>
        <thead>
          <tr className="border-b-2 border-ink">
            <th scope="col" className={head}>
              {t('account.columnDate')}
            </th>
            <th scope="col" className={head}>
              {t('account.columnEntry')}
            </th>
            <th scope="col" className={head}>
              {t('account.earned')}
            </th>
            <th scope="col" className={head}>
              {t('account.columnTaken')}
            </th>
            <th scope="col" className={head}>
              {t('account.columnBalance')}
            </th>
          </tr>
        </thead>
        <tbody>
          {from && (
            <Line date={from.recordedAt} balance={statement.broughtForward}>
              <span className="font-bold">{t('statement.broughtForward', { number: digits(from.number) })}</span>
            </Line>
          )}
          {rows.map((row) => (
            <EntryLine key={row.entry.id} row={row} />
          ))}
          {rows.length > 0 && (
            <tr className="break-inside-avoid border-t-2 border-ink">
              <td className={cell} />
              <th scope="row" className={`${cell} text-start font-bold`}>
                {from ? t('statement.sumSince', { number: digits(from.number) }) : t('account.sum')}
              </th>
              <td className={cell}>
                <Money amount={statement.earned} />
              </td>
              <td className={cell}>
                <Money amount={statement.taken} />
              </td>
              <td className={cell} />
            </tr>
          )}
        </tbody>
      </table>

      <div className="break-inside-avoid">
        <Total word={balanceWord(name, statement.balance)} amount={magnitude(statement.balance)} />
      </div>
    </section>
  );
}

/** Whose paper it is and of when, on one line under its title: the page is kept for the rows. */
function Whose({ name, children }: { name: string; children: ReactNode }) {
  return (
    <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
      <span className="min-w-0 text-lg font-bold wrap-break-word">{name}</span>
      <span className="text-sm text-body">{children}</span>
    </div>
  );
}

/**
 * The balance a paper comes to, named by whose it is, on one line under its table: the figure its reader
 * looks for, without a minus.
 */
function Total({ label, word, amount }: { label?: string; word: string; amount: RialAmount }) {
  return (
    <div className="flex items-start justify-between gap-4 border-b-2 border-ink pb-2">
      <span className="flex min-w-0 flex-col wrap-break-word">
        {label && <span className="text-sm text-body">{label}</span>}
        <span className="font-bold">{word}</span>
      </span>
      <span className="shrink-0">
        <Money amount={amount} large />
      </span>
    </div>
  );
}

/** A row of the statement: its day, what it is, what it did in its column, and the balance after it. */
function Line({
  date,
  earned = null,
  taken = null,
  struck = false,
  balance,
  children,
}: {
  date: string;
  earned?: RialAmount | null;
  taken?: RialAmount | null;
  struck?: boolean;
  balance: RialAmount;
  children: ReactNode;
}) {
  return (
    <tr className="break-inside-avoid border-b border-line-strong">
      <td className={`${cell} whitespace-nowrap`}>{formatDate(date)}</td>
      <td className={`${cell} wrap-break-word`}>{children}</td>
      <td className={cell}>{earned !== null && <Amount amount={earned} struck={struck} />}</td>
      <td className={cell}>{taken !== null && <Amount amount={taken} struck={struck} />}</td>
      <td className={cell}>
        <span className="flex flex-col gap-0.5">
          <Money amount={magnitude(balance)} />
          {sideOf(balance) === 'owes' && <span className="text-xs font-bold">{t('account.debt')}</span>}
        </span>
      </td>
    </tr>
  );
}

/** An entry as the ledger on the screen names it, without its links and buttons, which paper has not. */
function EntryLine({ row }: { row: LedgerRow }) {
  const { entry, takesBack, earned, taken, balance } = row;
  const reversed = entry.reversedBy !== null;
  const title = entryTitle(takesBack ?? entry);

  return (
    <Line date={entry.recordedAt} earned={earned} taken={taken} struck={reversed} balance={balance}>
      <span className="flex flex-col gap-0.5">
        <span>{takesBack ? t('account.reversalOf', { title, date: formatDate(takesBack.recordedAt) }) : title}</span>
        {reversed && <span className="text-xs font-bold">{t('workOrder.reversed')}</span>}
        <EntryDetail entry={entry} small />
      </span>
    </Line>
  );
}

/**
 * An amount that no longer counts is struck through, as on the screen, but in the ink's own colour: its
 * reversal takes it back in the same column, and the paper's reader must still read it.
 */
function Amount({ amount, struck }: { amount: RialAmount; struck: boolean }) {
  return (
    <span className={struck ? 'line-through' : ''}>
      <Money amount={amount} />
    </span>
  );
}

/**
 * The settlement's receipt, on A5 upright like the slip: its number, his name and its day, never today's,
 * so it says the same each time it is printed; each work order with what it sews, its good pieces, rate and
 * work; what they come to, and the account's balance at its moment, added up by the API and never moved
 * since. It says that the settlement moves no money, so nobody reads it as a receipt of a payment.
 */
function ReceiptPaper({ settlement, name }: { settlement: Settlement; name: string }) {
  const { number, recordedAt, workOrders, work, balance } = settlement;
  const title = t('receipt.title', { number: digits(number) });

  return (
    <section className="flex flex-col gap-3 text-ink" aria-label={title}>
      <PaperHeader title={title} />
      <Whose name={name}>{formatDate(recordedAt)}</Whose>

      <table className="w-full table-fixed border-collapse text-sm">
        <colgroup>
          <col />
          <col className="w-[14%]" />
          <col className="w-[25%]" />
          <col className="w-[25%]" />
        </colgroup>
        <thead>
          <tr className="border-b-2 border-ink">
            <th scope="col" className={head}>
              {t('receipt.columnWorkOrder')}
            </th>
            <th scope="col" className={head}>
              {t('receipt.columnPieces')}
            </th>
            <th scope="col" className={head}>
              {t('receipt.columnRate')}
            </th>
            <th scope="col" className={head}>
              {t('account.kind.work')}
            </th>
          </tr>
        </thead>
        <tbody>
          {workOrders.map((workOrder) => (
            <tr key={workOrder.id} className="break-inside-avoid border-b border-line-strong">
              <td className={`${cell} wrap-break-word`}>
                <span className="flex flex-col gap-0.5">
                  <span className="font-bold">{t('workOrder.title', { number: digits(workOrder.number) })}</span>
                  <span className="text-xs text-body">{jobTitle(workOrder.part, workOrder.product)}</span>
                </span>
              </td>
              <td className={cell}>{digits(workOrder.pieces)}</td>
              <td className={cell}>
                <Money amount={workOrder.rate} />
              </td>
              <td className={cell}>
                <Money amount={workOrder.work} />
              </td>
            </tr>
          ))}
          <tr className="break-inside-avoid border-t-2 border-ink">
            <th scope="row" colSpan={3} className={`${cell} text-start font-bold`}>
              {t('receipt.sum')}
            </th>
            <td className={cell}>
              <Money amount={work} />
            </td>
          </tr>
        </tbody>
      </table>

      <div className="flex break-inside-avoid flex-col gap-2">
        <Total label={t('settle.balanceThen')} word={balanceWord(name, balance)} amount={magnitude(balance)} />
        <p className="text-xs text-body">{t('receipt.note')}</p>
      </div>
    </section>
  );
}
