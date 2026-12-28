import { useId, useLayoutEffect, useRef, useState, type FormEvent, type ReactNode, type RefObject } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { dayInTehran, formatWeekdayDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { toJalali } from '@yalfan/shared/format/jalali';
import type { RialAmount } from '@yalfan/shared/format/money';
import { errorMessage, reasonHint, t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { Button } from '@yalfan/shared/ui/Button';
import { Chip } from '../../shared/ui/Chip';
import { ConfirmDialog } from '../../shared/ui/Dialog';
import { Field, InsetForm } from '../../shared/ui/Form';
import { JalaliDateField } from '../../shared/ui/JalaliDateField';
import { TextLink } from '../../shared/ui/Links';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { SummaryRow } from '../../shared/ui/SummaryRow';
import { TextField } from '@yalfan/shared/ui/TextField';
import { toast } from '../../shared/ui/toasts';
import { useSession } from '../auth/useSession';
import { maySeeMoney, moneyAddress } from '../money/money';
import {
  accountPaidFrom,
  balanceAfter,
  beyondBalance,
  earliestPaidOn,
  isTransfer,
  paidOnProblem,
  paymentKinds,
  reasonMaxLength,
  referenceMaxLength,
  refusedAt,
  startKind,
  type PaymentField,
  type PaymentKind,
} from './account';
import { sideOf } from '@yalfan/shared/format/balance';
import { accountApi, accountChanged, type ContractorAccount, type PaymentAccount } from './accountApi';
import { Balance } from './Balance';
import { MaskedIban } from '@yalfan/shared/ui/MaskedIban';
import type { PaymentAccountsRead } from './usePaymentAccounts';

interface PaymentFormProps {
  account: ContractorAccount;
  /** The workshop's accounts the money can have left. */
  accounts: PaymentAccountsRead;
  busy: boolean;
  setBusy: (busy: boolean) => void;
  onSaved: (next: ContractorAccount) => void;
  /** Reads the account again, after a save refused because what the page shows no longer holds. */
  onStale: () => Promise<void>;
  onClose: () => void;
  /** The line that opened it, which gets the focus back when it closes. */
  line: RefObject<HTMLElement | null>;
}

type Errors = Partial<Record<PaymentField, string>>;

/**
 * An advance, a payment or a deduction recorded in the account (ADR 0039, as drawn in 2.0). The amount
 * starts empty, with «همهٔ طلب» (decided on the plan of 2.10): what is recorded is what was really sent,
 * and an amount filled in would be sent by an Enter pressed from habit. An amount beyond what he is
 * owed is said, never refused. Before it is saved, a dialog says all of it (promised by 1.7d), because
 * the operator cannot take it back himself.
 *
 * Money leaves one of the workshop's bank accounts (task 7.1c, ADR 0093 point 25): with one there is nothing to
 * ask, with several the last payment's is ticked, and with none nothing is recorded, since what the bank says could
 * then never be found again in the panel.
 */
export function PaymentForm({ account, accounts, busy, setBusy, onSaved, onStale, onClose, line }: PaymentFormProps) {
  const titleId = useId();
  const { contractor, balance, revision } = account;
  const name = contractor.fullName;
  const today = dayInTehran();

  const [kind, setKind] = useState<PaymentKind>(() => startKind(balance));
  const [amount, setAmount] = useState('');
  const [reference, setReference] = useState('');
  const [paidOn, setPaidOn] = useState(today);
  const [reason, setReason] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  // The summary being read, with what its answer goes back to: the form's own save, waiting. The account is kept with
  // it, so the one read there is the one saved, whatever is read of the accounts meanwhile.
  const [asking, setAsking] = useState<{ from?: PaymentAccount; answer: (yes: boolean) => void } | null>(null);

  const transfer = isTransfer(kind);
  const noIban = transfer && !contractor.maskedIban;
  const paidFrom = accounts.data;
  const [pickedId, setPickedId] = useState<string>();
  const from = transfer && paidFrom ? accountPaidFrom(paidFrom, pickedId) : undefined;
  const noAccount = transfer && !noIban && paidFrom?.accounts.length === 0;
  const typed = Number(amount) > 0;
  const beyond = beyondBalance(kind, amount, balance);
  const kindName = t(`account.kind.${kind}`);
  // With no IBAN there is no amount to take the focus, which would fall to the start of the page. Nor is there once the
  // accounts are read and there is none; and «دوباره» goes with the focus on it.
  const chips = useRef<HTMLDivElement>(null);
  const drawn = useRef(false);
  useLayoutEffect(() => {
    const now = document.activeElement;
    const lost = drawn.current ? now === null || now === document.body : !chips.current?.closest('form')?.contains(now);
    drawn.current = true;
    if (lost) {
      chips.current?.querySelector('button')?.focus();
    }
  }, [accounts.reading, paidFrom]);

  const clear = (field: PaymentField) => setErrors((before) => ({ ...before, [field]: undefined, form: undefined }));

  async function save(event: FormEvent) {
    event.preventDefault();
    const late = transfer ? paidOnProblem(paidOn, today) : null;
    const found: Errors = {
      amount: typed ? undefined : t('pay.amountMissing'),
      fromAccount: transfer && !from ? t('pay.fromMissing') : undefined,
      paidOn: late ? errorMessage(late) : undefined,
      reason: transfer || reason.trim() ? undefined : t('pay.reasonMissing'),
    };
    setErrors(found);
    if (Object.values(found).some(Boolean)) {
      return;
    }

    const yes = await new Promise<boolean>((answer) => setAsking({ from, answer }));
    setAsking(null);
    if (yes) {
      await send();
    }
  }

  async function send() {
    setBusy(true);
    try {
      const next = isTransfer(kind)
        ? await accountApi.transfer(contractor.id, revision, {
            kind,
            amount: Number(amount),
            // None is refused above.
            fromAccountId: from!.id,
            paidOn,
            bankReference: reference.trim() || null,
          })
        : await accountApi.deduct(contractor.id, revision, { amount: Number(amount), reason: reason.trim() });
      if (from) {
        accounts.paid(from.id);
      }

      onSaved(next);
      toast(t('pay.done', { kind: kindName }));
    } catch (refused) {
      const problem = toProblem(refused);
      if (problem.code === accountChanged || problem.code === 'ledger.iban_not_set') {
        // Read again: the form closes on the account as it is now, or says that he has no IBAN.
        await onStale();
      }

      const { field, code } = refusedAt(problem);
      if (field === 'fromAccount') {
        await accounts.read();
      }

      setErrors({ [field]: errorMessage(code) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <InsetForm
        labelledBy={titleId}
        onSubmit={save}
        returnFocus={line}
        onKeyDown={(event) => {
          // Escape in an open list closes the list, not the form.
          if (event.key === 'Escape' && !(event.target instanceof HTMLSelectElement) && !busy) {
            event.preventDefault();
            onClose();
          }
        }}
      >
        <h3 id={titleId} className="font-bold">
          {t('pay.title', { name })}
        </h3>
        <Field label={t('pay.kind')}>
          <div ref={chips} className="flex flex-wrap gap-2">
            {paymentKinds.map((each) => (
              <Chip
                key={each}
                label={t(`account.kind.${each}`)}
                on={kind === each}
                onToggle={() => {
                  setKind(each);
                  setErrors({});
                }}
                disabled={busy}
              />
            ))}
          </div>
        </Field>

        {noIban || noAccount ? (
          <>
            {noIban ? (
              <div className="flex flex-col items-start gap-2">
                <Notice tone="danger">{t('pay.noIban', { name })}</Notice>
                <TextLink to={`/contractors/${contractor.id}`}>{t('account.toProfile', { name })}</TextLink>
              </div>
            ) : (
              <NoAccount />
            )}
            <div className="flex">
              <Button variant="secondary" onClick={onClose}>
                {t('pay.close')}
              </Button>
            </div>
          </>
        ) : (
          <>
            <div className="flex flex-col gap-1">
              <AmountField
                label={t('pay.amount')}
                value={amount}
                onChange={(next) => {
                  setAmount(next);
                  clear('amount');
                }}
                error={errors.amount}
                disabled={busy}
                autoFocus
              />
              {kind === 'payment' && sideOf(balance) === 'owed' && (
                <div className="flex">
                  <Button
                    variant="link"
                    disabled={busy}
                    onClick={() => {
                      setAmount(String(balance));
                      clear('amount');
                    }}
                  >
                    {t('pay.all')}
                  </Button>
                </div>
              )}
            </div>
            {transfer ? (
              <>
                <Field label={t('pay.toIban')}>
                  <p className="text-ink">
                    <MaskedIban masked={contractor.maskedIban ?? ''} />
                  </p>
                </Field>
                {paidFrom?.accounts.length === 1 ? (
                  <Field label={t('pay.fromAccount')}>
                    <p className="text-ink">{paidFrom.accounts[0]!.name}</p>
                    {errors.fromAccount && <FieldError>{errors.fromAccount}</FieldError>}
                  </Field>
                ) : (
                  <Field label={t('pay.fromWhich')}>
                    {paidFrom ? (
                      <div className="flex flex-wrap gap-2">
                        {paidFrom.accounts.map((each) => (
                          <Chip
                            key={each.id}
                            label={each.name}
                            on={each === from}
                            onToggle={() => {
                              setPickedId(each.id);
                              clear('fromAccount');
                            }}
                            disabled={busy}
                          />
                        ))}
                      </div>
                    ) : accounts.reading ? (
                      <ListSkeleton rows={1} />
                    ) : (
                      <LoadError error={accounts.error} onRetry={() => void accounts.read()} />
                    )}
                    {errors.fromAccount && <FieldError>{errors.fromAccount}</FieldError>}
                  </Field>
                )}
                <TextField
                  label={t('pay.reference')}
                  autoComplete="off"
                  maxLength={referenceMaxLength}
                  value={reference}
                  onChange={(event) => {
                    setReference(event.target.value);
                    clear('reference');
                  }}
                  hint={t('pay.referenceHint')}
                  error={errors.reference}
                  disabled={busy}
                  className="sm:max-w-xs"
                />
                <JalaliDateField
                  label={t('pay.paidOn')}
                  value={paidOn}
                  onChange={(day) => {
                    setPaidOn(day);
                    clear('paidOn');
                  }}
                  years={{ from: toJalali(earliestPaidOn(today)).year, to: toJalali(today).year }}
                  error={errors.paidOn}
                  disabled={busy}
                />
              </>
            ) : (
              <TextField
                label={t('pay.reason')}
                autoComplete="off"
                maxLength={reasonMaxLength}
                value={reason}
                onChange={(event) => {
                  setReason(event.target.value);
                  clear('reason');
                }}
                hint={reasonHint('pay.reasonHint')}
                error={errors.reason}
                disabled={busy}
              />
            )}
            {kind === 'advance' && <p className="text-sm text-muted">{t('pay.advanceHint')}</p>}
            {/* Always present, so a screen reader hears what is said in it as the amount is typed. */}
            <div aria-live="polite">{beyond && <Beyond name={name} amount={beyond} />}</div>
            {errors.form && <Notice tone="danger">{errors.form}</Notice>}
            <div className="flex flex-wrap gap-3">
              {/* Until it is known which accounts there are, nothing can be said to have left one. */}
              <Button type="submit" busy={busy} disabled={transfer && !paidFrom}>
                {t('pay.save', { kind: kindName })}
              </Button>
              <Button variant="secondary" onClick={onClose} disabled={busy}>
                {t('rates.form.cancel')}
              </Button>
            </div>
          </>
        )}
      </InsetForm>
      {/* Outside the form, so nothing in the question can reach the form's own keys. */}
      {asking && (
        <PaymentSummary
          account={account}
          kind={kind}
          amount={amount as `${number}`}
          from={asking.from}
          paidOn={paidOn}
          reference={reference.trim()}
          reason={reason.trim()}
          onAnswer={asking.answer}
        />
      )}
    </>
  );
}

/** Why no money is recorded before the workshop has a bank account in the panel, and who can add one. */
function NoAccount() {
  const session = useSession();
  const mayAdd = maySeeMoney(session.status === 'signedIn' ? session.user.role : undefined);
  const page = t('moneyAccounts.title');

  return (
    <div className="flex flex-col items-start gap-2">
      <Notice tone="danger">
        {t('pay.noAccount')} {!mayAdd && t('pay.noAccountAsk', { page })}
      </Notice>
      {mayAdd && <TextLink to={moneyAddress}>{t('pay.toAccounts', { page })}</TextLink>}
    </div>
  );
}

/** How much of the amount becomes his debt. */
function Beyond({ name, amount }: { name: string; amount: RialAmount }) {
  return (
    <div className="flex flex-col gap-2 rounded-lg bg-warning-soft px-3 py-2 text-sm text-warning-strong">
      <p>{t('pay.beyond', { name })}</p>
      <Money amount={amount} />
    </div>
  );
}

interface PaymentSummaryProps {
  account: ContractorAccount;
  kind: PaymentKind;
  amount: RialAmount;
  /** The workshop's account it left; none for a deduction, which moves no money. */
  from?: PaymentAccount;
  paidOn: string;
  reference: string;
  reason: string;
  onAnswer: (yes: boolean) => void;
}

/**
 * What is about to be recorded, read before it is (promised by 1.7d): to whom, how much in figures and
 * in words, for what, to which IBAN, out of which account, and the balance after it. The pieces he still has out for rework
 * are said beside any money paid to him, and the button then says that it is paid all the same
 * (decided 1405/09/06).
 */
function PaymentSummary({ account, kind, amount, from, paidOn, reference, reason, onAnswer }: PaymentSummaryProps) {
  const { contractor, balance, reworkOutstanding } = account;
  const name = contractor.fullName;
  const kindName = t(`account.kind.${kind}`);
  const transfer = isTransfer(kind);
  const beyond = beyondBalance(kind, String(amount), balance);
  const warnRework = transfer && reworkOutstanding > 0;

  return (
    <ConfirmDialog
      title={t('pay.askTitle', { kind: kindName })}
      confirmLabel={t(warnRework ? 'pay.saveAnyway' : 'pay.save', { kind: kindName })}
      confirmVariant="primary"
      onConfirm={() => onAnswer(true)}
      onCancel={() => onAnswer(false)}
    >
      <dl className="flex flex-col gap-3">
        <SummaryRow label={t(transfer ? 'pay.to' : 'pay.from')} beside>
          {name}
        </SummaryRow>
        <SummaryRow label={t('pay.amount')} beside>
          <Money amount={amount} large />
        </SummaryRow>
        <SummaryRow label={t('pay.forWhat')} beside>
          {transfer ? kindName : reason}
        </SummaryRow>
        {transfer && (
          <>
            <SummaryRow label={t('pay.toIban')} beside>
              <MaskedIban masked={contractor.maskedIban ?? ''} />
            </SummaryRow>
            <SummaryRow label={t('pay.from')} beside>
              {from?.name}
            </SummaryRow>
            <SummaryRow label={t('pay.paidOn')} beside>
              {formatWeekdayDay(paidOn)}
            </SummaryRow>
            {reference && (
              <SummaryRow label={t('account.reference')} beside>
                <bdi>{toPersianDigits(reference)}</bdi>
              </SummaryRow>
            )}
          </>
        )}
      </dl>
      {warnRework && <Rework name={name} count={reworkOutstanding} />}
      {beyond && <Beyond name={name} amount={beyond} />}
      <Section title={t('pay.after')}>
        <Balance name={name} balance={balanceAfter(balance, amount)} />
      </Section>
      <p className="text-sm text-muted">{t('pay.askNote')}</p>
    </ConfirmDialog>
  );
}

/** The warning of the pieces he still has out to be fixed (decided 1405/09/06). */
export function Rework({ name, count }: { name: string; count: number }) {
  return <Notice tone="warning">{t('account.reworkNote', { name, count: toPersianDigits(String(count)) })}</Notice>;
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-1 border-t border-line-soft pt-3">
      <span className="text-xs text-muted">{title}</span>
      {children}
    </div>
  );
}
