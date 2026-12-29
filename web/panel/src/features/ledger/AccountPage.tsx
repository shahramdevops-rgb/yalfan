import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useLayoutEffect, useRef, useState, type ReactNode, type RefObject } from 'react';
import { flushSync } from 'react-dom';
import { useParams } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { TextLink } from '../../shared/ui/Links';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { toast } from '../../shared/ui/toasts';
import { useOneForm } from '../../shared/ui/useOneForm';
import { useOthersChanges } from '../../shared/ui/useOthersChanges';
import { useSession } from '../auth/useSession';
import { accountSums } from '@yalfan/shared/format/ledger';
import { balanceWord, entryTitle, mayBeTakenBack, mayTakeBack } from './account';
import { magnitude, sideOf } from '@yalfan/shared/format/balance';
import { accountApi, accountKey, type ContractorAccount } from './accountApi';
import { AccountPaper } from './AccountPapers';
import { LedgerTable } from './LedgerTable';
import { PaymentForm, Rework } from './PaymentForm';
import { SettleCard } from './SettleCard';
import { SettlementsCard } from './SettlementsCard';
import type { UnsettledWorkOrder } from './settling';
import { TakeBackDialog } from './TakeBackDialog';
import { usePaymentAccounts } from './usePaymentAccounts';

/** The forms of the page: recording a payment, an entry taken back, named by the entry, and settling. */
type AccountForm = 'pay' | `takeBack:${string}` | 'settle';

/**
 * A contractor's account (task 2.10, ADR 0037, ADR 0039), as the owner chose it in 2.0: the summary first, his
 * work orders not settled yet with the finished ones ticked (2.10b, ADR 0040), his settlements, and the
 * whole ledger folded under them. Every staff role reads it, records in it, settles and prints its statement
 * and its receipts (2.10c, ADR 0040); only the owner and the manager take an entry back.
 */
export function AccountPage() {
  const { id = '' } = useParams();
  const account = useQuery({ queryKey: accountKey(id), queryFn: () => accountApi.get(id) });
  const onlyKept = useOnlyKept(account, id);

  // Read afresh when the page opens: money is recorded from what it shows.
  if (isReading(account)) {
    return <ListSkeleton rows={6} />;
  }

  if (!account.data || onlyKept) {
    return (
      <div className="flex max-w-3xl flex-col gap-4">
        <PageHeader back={{ to: '/contractors', label: t('parties.contractors.back') }} />
        {toProblem(account.error).code === 'ledger.contractor_not_found' ? (
          <p className="text-body">{t('parties.contractors.missing')}</p>
        ) : (
          <LoadError error={account.error} onRetry={() => void account.refetch()} />
        )}
      </div>
    );
  }

  // Keyed by the contractor, so nothing typed for one carries over to another.
  return <AccountView key={id} account={account.data} reload={() => account.refetch()} />;
}

function AccountView({ account, reload }: { account: ContractorAccount; reload: () => Promise<unknown> }) {
  const session = useSession();
  const queryClient = useQueryClient();
  const others = useOthersChanges(account.revision);
  const form = useOneForm<AccountForm>(account.revision);
  const paymentAccounts = usePaymentAccounts(Boolean(account.contractor.maskedIban));
  const [ledgerOpen, setLedgerOpen] = useState(false);
  // The settlement whose receipt is being printed; otherwise the page's paper is the statement.
  const [receipt, setReceipt] = useState<string | null>(null);
  // What was recorded meanwhile may be this page's own entry, its answer lost on the line, so the
  // ledger is opened for it to be looked at (ADR 0041 point 16), however the page came to know: from a
  // refused save, or read again by itself when the line came back.
  const [told, setTold] = useState(others.changed);
  if (told !== others.changed) {
    setTold(others.changed);
    if (others.changed) {
      setLedgerOpen(true);
    }
  }

  const payButton = useRef<HTMLButtonElement>(null);
  const ledgerButton = useRef<HTMLButtonElement>(null);
  const settlementsHeading = useRef<HTMLHeadingElement>(null);
  // After a settlement that opens no payment, the focus goes to the settlements, once they are drawn: the
  // card of a contractor's first settlement is drawn only with the answer, after the save has returned.
  const toSettlements = useRef(false);
  useLayoutEffect(() => {
    const heading = settlementsHeading.current;
    if (toSettlements.current && heading) {
      toSettlements.current = false;
      const now = document.activeElement;
      if (now === null || now === document.body) {
        heading.focus();
      }
    }
  });

  const { contractor, entries } = account;
  const name = contractor.fullName;
  const role = session.status === 'signedIn' ? session.user.role : undefined;
  const canTakeBack = mayTakeBack(role);
  const takingBack = canTakeBack
    ? entries.find((entry) => form.open === `takeBack:${entry.id}` && mayBeTakenBack(entry))
    : undefined;

  const onSaved = (next: ContractorAccount) => {
    others.saved(next.revision);
    form.close();
    queryClient.setQueryData(accountKey(contractor.id), next);
  };
  // Whose payment was the last one may have changed with it, so the accounts are read again too.
  const onStale = async () => {
    void paymentAccounts.read();
    await reload();
  };
  // A settlement writes nothing to the account, so it answers on the same revision: another one means an
  // entry typed by someone else meanwhile, which the page then says (and which keeps the payment closed).
  // So does an entry the page already says came meanwhile: it may be this page's own payment, its answer
  // lost, and an empty payment offered now would have it typed twice (ADR 0040 point 27). Otherwise a
  // payment usually follows, and its form is offered when he is owed, as drawn in 2.0.
  const onSettled = (next: ContractorAccount, sent: readonly UnsettledWorkOrder[]) => {
    form.close();
    queryClient.setQueryData(accountKey(contractor.id), next);
    const made = next.settlements.find((settlement) =>
      settlement.workOrders.some((workOrder) => workOrder.id === sent[0]?.id),
    );
    if (made) {
      toast(
        t('settle.done', {
          number: toPersianDigits(String(made.number)),
          count: toPersianDigits(String(made.workOrders.length)),
        }),
      );
    }

    const offerPayment =
      next.revision === account.revision &&
      !others.changed &&
      sideOf(next.balance) === 'owed' &&
      Boolean(next.contractor.maskedIban);
    if (offerPayment) {
      form.show('pay');
    } else {
      toSettlements.current = true;
    }
  };

  // One paper at a time (ADR 0040 point 33): the receipt is put in the statement's place, drawn before the
  // print dialog opens, and the statement given back once it has closed. A browser that never says so
  // leaves the receipt in place, so the statement's button puts the statement back before it prints: each
  // button prints what it names. Printing records nothing.
  const printReceipt = (settlementId: string) => {
    flushSync(() => setReceipt(settlementId));
    window.addEventListener('afterprint', () => setReceipt(null), { once: true });
    window.print();
  };
  const printStatement = () => {
    flushSync(() => setReceipt(null));
    window.print();
  };

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader
        back={{ to: `/contractors/${contractor.id}`, label: t('account.back', { name }) }}
        title={t('account.title', { name })}
        actions={
          entries.length > 0 && (
            <Button variant="secondary" disabled={form.busy} onClick={printStatement}>
              {t('statement.print')}
            </Button>
          )
        }
      />

      <Card gap={5}>
        {others.changed && (
          <div role="alert">
            <Notice tone="warning">{t('account.changed')}</Notice>
          </div>
        )}
        <Summary account={account} />
        <Warnings account={account} />
        {form.open === 'pay' ? (
          <PaymentForm
            account={account}
            accounts={paymentAccounts}
            busy={form.busy}
            setBusy={form.setBusy}
            onSaved={onSaved}
            onStale={onStale}
            onClose={form.close}
            line={payButton}
          />
        ) : (
          <div className="flex">
            <Button ref={payButton} disabled={form.busy} onClick={() => form.show('pay')}>
              {t('pay.open')}
            </Button>
          </div>
        )}
      </Card>

      <SettleCard
        account={account}
        asking={form.open === 'settle'}
        onAsk={() => form.show('settle')}
        onClose={form.close}
        busy={form.busy}
        setBusy={form.setBusy}
        onSettled={onSettled}
        onStale={onStale}
      />

      <SettlementsCard
        account={account}
        heading={settlementsHeading}
        onPrint={printReceipt}
        printDisabled={form.busy}
      />

      <Ledger
        count={entries.length}
        open={ledgerOpen}
        onToggle={() => setLedgerOpen((before) => !before)}
        button={ledgerButton}
      >
        <LedgerTable
          account={account}
          canTakeBack={canTakeBack}
          disabled={form.busy}
          onTakeBack={(entry) => form.show(`takeBack:${entry.id}`)}
        />
      </Ledger>

      {takingBack && (
        <TakeBackDialog
          key={takingBack.id}
          account={account}
          entry={takingBack}
          busy={form.busy}
          setBusy={form.setBusy}
          onSaved={(next) => {
            // The account of the last payment that stands is another one now, or this one's mistake would be ticked again.
            void paymentAccounts.read();
            onSaved(next);
            toast(t('account.takenBack', { title: entryTitle(takingBack) }));
          }}
          onStale={onStale}
          onClose={form.close}
          returnFocus={ledgerButton}
        />
      )}

      <AccountPaper account={account} receipt={receipt} />
    </div>
  );
}

/** The three figures at the top: what he earned, what he was paid or had taken off, and what is left. */
function Summary({ account }: { account: ContractorAccount }) {
  const sums = accountSums(account.entries);

  return (
    <dl className="grid gap-3 sm:grid-cols-3">
      <Figure label={t('account.earned')}>
        <Money amount={sums.earned} />
      </Figure>
      <Figure label={t('account.taken')}>
        <Money amount={sums.taken} />
      </Figure>
      <Figure label={balanceWord(account.contractor.fullName, account.balance)} main>
        <Money amount={magnitude(account.balance)} large />
      </Figure>
    </dl>
  );
}

function Figure({ label, main = false, children }: { label: string; main?: boolean; children: ReactNode }) {
  return (
    <div className={`flex flex-col gap-1 rounded-xl p-4 ${main ? 'bg-brand-soft' : 'bg-subtle'}`}>
      <dt className="text-sm text-body">{label}</dt>
      <dd>{children}</dd>
    </div>
  );
}

/** What to notice before he is paid: his debt, his pieces out for rework, no IBAN, switched off. */
function Warnings({ account: { contractor, balance, reworkOutstanding } }: { account: ContractorAccount }) {
  const name = contractor.fullName;

  return (
    <div className="flex flex-col gap-3 empty:hidden">
      {!contractor.isActive && <Notice tone="warning">{t('account.inactiveNote', { name })}</Notice>}
      {sideOf(balance) === 'owes' && <Notice tone="warning">{t('account.debtNote')}</Notice>}
      {reworkOutstanding > 0 && <Rework name={name} count={reworkOutstanding} />}
      {!contractor.maskedIban && (
        <div className="flex flex-col items-start gap-2">
          <Notice tone="warning">{t('account.noIban', { name })}</Notice>
          <TextLink to={`/contractors/${contractor.id}`}>{t('account.toProfile', { name })}</TextLink>
        </div>
      )}
    </div>
  );
}

interface LedgerProps {
  count: number;
  open: boolean;
  onToggle: () => void;
  button: RefObject<HTMLButtonElement | null>;
  children: ReactNode;
}

/** The whole ledger, folded until it is asked for (as drawn in 2.0). */
function Ledger({ count, open, onToggle, button, children }: LedgerProps) {
  const titleId = useId();
  const tableId = useId();

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('account.ledger')} hint={t('account.ledgerHint')} />
      {count === 0 ? (
        <p className="text-muted">{t('account.noEntries')}</p>
      ) : (
        <>
          <div className="flex">
            <Button ref={button} variant="secondary" aria-expanded={open} aria-controls={tableId} onClick={onToggle}>
              {open ? t('account.closeLedger') : t('account.openLedger', { count: toPersianDigits(String(count)) })}
            </Button>
          </div>
          <div id={tableId} className="empty:hidden">
            {open && children}
          </div>
        </>
      )}
    </Card>
  );
}
