import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useLayoutEffect, useRef, useState, type FormEvent, type RefObject } from 'react';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { refusalMessage } from '../../shared/api/refusal';
import { formatDate } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { formatRial, payWithCredits } from '@yalfan/shared/format/money';
import { reasonHint, t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { Button } from '@yalfan/shared/ui/Button';
import { InsetForm } from '../../shared/ui/Form';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { TextField } from '@yalfan/shared/ui/TextField';
import { toast } from '../../shared/ui/toasts';
import { accountApi, accountChanged, accountKey, type ContractorAccount } from '../ledger/accountApi';
import { reasonMaxLength } from './receiveSteps';
import type { WorkOrderForms } from './workOrderForms';
import { creditsOf, mayBeCredited, overWholePay, type Credit } from './workOrderChanges';
import type { WorkOrderDetails } from './workOrdersApi';

const digits = (value: number) => toPersianDigits(String(value));

interface CreditsProps {
  workOrder: WorkOrderDetails;
  form: WorkOrderForms;
  /** The owner or the manager (ADR 0041 point 6). */
  canCredit: boolean;
}

/**
 * The credits of a work order under its pay (ADR 0041), read from its contractor's account: for
 * every staff role, because the pay reads short without them, and so that the same underpayment is
 * not made right twice; and «کم‌پرداخت», for the owner and the manager. Its form belongs to the account
 * it was opened on: another entry typed since closes it, and says so.
 */
export function WorkOrderCredits({ workOrder, form, canCredit }: CreditsProps) {
  const contractorId = workOrder.contractor.id;
  const account = useQuery({ queryKey: accountKey(contractorId), queryFn: () => accountApi.get(contractorId) });
  const onlyKept = useOnlyKept(account, contractorId);
  // The revision of the account the form was opened on.
  const [openedOn, setOpenedOn] = useState<number | null>(null);
  const button = useRef<HTMLButtonElement>(null);
  const box = useRef<HTMLDivElement>(null);
  const line = useRef<HTMLElement>(null);
  useLayoutEffect(() => {
    line.current = button.current ?? box.current;
  });

  if (isReading(account)) {
    return <ListSkeleton rows={1} />;
  }

  if (!account.data || onlyKept) {
    return <LoadError error={account.error} onRetry={() => void account.refetch()} />;
  }

  const { revision } = account.data;
  const credits = creditsOf(account.data.entries, workOrder.id);
  const total = payWithCredits(workOrder, credits);
  const offered = canCredit && mayBeCredited(workOrder);
  const chosen = offered && form.open === 'credit';
  const open = chosen && openedOn === revision;

  return (
    <div ref={box} tabIndex={-1} className="flex flex-col gap-4 outline-none empty:hidden">
      {credits.length > 0 && <CreditList credits={credits} />}
      {total && (
        <div className="flex flex-col gap-1">
          <span className="text-xs text-muted">{t('credit.total')}</span>
          <Money amount={total} large />
        </div>
      )}
      {chosen && !open && (
        <div role="alert">
          <Notice tone="warning">{t('credit.changed', { name: workOrder.contractor.fullName })}</Notice>
        </div>
      )}
      {offered && !open && (
        <div className="flex">
          <Button
            ref={button}
            variant="link"
            disabled={form.busy}
            onClick={() => {
              setOpenedOn(revision);
              form.show('credit');
            }}
          >
            {t('credit.open')}
          </Button>
        </div>
      )}
      {open && (
        <CreditForm
          workOrder={workOrder}
          account={account.data}
          form={form}
          line={line}
          reload={() => account.refetch()}
        />
      )}
    </div>
  );
}

/** Each credit with its reason and day; one taken back stays, struck out, as everything in the account does. */
function CreditList({ credits }: { credits: readonly Credit[] }) {
  const titleId = useId();
  return (
    <div className="flex flex-col gap-2">
      <h3 id={titleId} className="text-sm font-medium text-label">
        {t('credit.list')}
      </h3>
      <ul aria-labelledby={titleId} className="flex flex-col divide-y divide-line-soft rounded-lg bg-subtle px-3">
        {credits.map((credit) => (
          <li key={credit.id} className="flex flex-wrap items-start justify-between gap-x-4 gap-y-1 py-2">
            <div className="flex min-w-0 flex-col gap-0.5">
              <p className="flex flex-wrap items-center gap-2 text-sm text-body">
                {t('workOrder.reason', { reason: credit.reason })}
                {credit.takenBack && <StatusBadge>{t('workOrder.reversed')}</StatusBadge>}
              </p>
              <p className="text-sm text-muted">{formatDate(credit.recordedAt)}</p>
            </div>
            <span className={credit.takenBack ? 'text-faint line-through' : ''}>
              <Money amount={credit.amount} muted={credit.takenBack} />
            </span>
          </li>
        ))}
      </ul>
    </div>
  );
}

interface CreditFormProps {
  workOrder: WorkOrderDetails;
  account: ContractorAccount;
  form: WorkOrderForms;
  line: RefObject<HTMLElement | null>;
  reload: () => Promise<unknown>;
}

/**
 * «کم‌پرداخت» (ADR 0041): the amount, which only the owner or the manager knows, and what it is for. On a
 * work order still open it says that it is for the rate only, because its counts are corrected. An
 * amount over the whole work order's pay is warned of, never refused. What it adds, to whose
 * account and for which work order, is said before the save, the summary a money action has (ADR
 * 0031), and the button says the amount.
 */
function CreditForm({ workOrder, account, form, line, reload }: CreditFormProps) {
  const queryClient = useQueryClient();
  const titleId = useId();
  const [amount, setAmount] = useState('');
  const [reason, setReason] = useState('');
  const [error, setError] = useState<{ amount?: string; reason?: string; form?: string }>({});

  const number = digits(workOrder.number);
  const name = workOrder.contractor.fullName;
  const settled = workOrder.settlement !== null;
  const typed = Number(amount) > 0;

  async function save(event: FormEvent) {
    event.preventDefault();
    const why = reason.trim();
    setError({
      amount: typed ? undefined : t('credit.amountMissing'),
      reason: why ? undefined : t('workOrder.reasonMissing'),
    });
    if (!typed || !why) {
      return;
    }

    form.setBusy(true);
    try {
      const next = await accountApi.credit(account.contractor.id, account.revision, {
        workOrderId: workOrder.id,
        amount: Number(amount),
        reason: why,
      });
      form.close();
      queryClient.setQueryData(accountKey(account.contractor.id), next);
      toast(t('credit.done', { number }));
    } catch (refused) {
      await say(refused);
    } finally {
      form.setBusy(false);
    }
  }

  async function say(refused: unknown) {
    const problem = toProblem(refused);
    if (problem.code === accountChanged) {
      // Read again: the form closes on the account as it is now, and the page says why. The entry
      // it did not know of may be this very credit, its answer lost on the line.
      await reload();
    }

    if (problem.code.startsWith('ledger.amount_') || fieldCode(problem, 'amount')) {
      setError({ amount: refusalMessage(refused, 'amount') });
    } else if (problem.code.startsWith('ledger.reason_') || fieldCode(problem, 'reason')) {
      setError({ reason: refusalMessage(refused, 'reason') });
    } else {
      setError({ form: refusalMessage(refused) });
    }
  }

  return (
    <InsetForm
      labelledBy={titleId}
      onSubmit={save}
      returnFocus={line}
      onKeyDown={(event) => {
        if (event.key === 'Escape' && !form.busy) {
          event.preventDefault();
          form.close();
        }
      }}
    >
      <div>
        <h3 id={titleId} className="font-bold">
          {t('credit.title', { number })}
        </h3>
        <p className="mt-1 text-sm text-muted">{t('credit.hint', { name })}</p>
      </div>
      {!settled && <Notice tone="warning">{t('credit.openNote')}</Notice>}
      <AmountField
        label={t('credit.amount')}
        value={amount}
        onChange={(next) => {
          setAmount(next);
          setError((before) => ({ reason: before.reason }));
        }}
        error={error.amount}
        disabled={form.busy}
        autoFocus
      />
      <TextField
        label={t('credit.reason')}
        autoComplete="off"
        maxLength={reasonMaxLength}
        value={reason}
        onChange={(event) => {
          setReason(event.target.value);
          setError((before) => ({ amount: before.amount }));
        }}
        hint={reasonHint(settled ? 'credit.reasonHint' : 'credit.reasonHintOpen')}
        error={error.reason}
        disabled={form.busy}
      />
      {/* Always present, so a screen reader hears what is said in it as the amount is typed. */}
      <div aria-live="polite" className="flex flex-col gap-3">
        {overWholePay(amount, workOrder) && (
          <Notice tone="warning">
            {t('credit.muchHigher', { count: digits(workOrder.accepted + workOrder.rejected) })}
          </Notice>
        )}
        {typed && (
          <div className="flex flex-col gap-1">
            <span className="text-xs text-muted">{t('credit.adds', { name, number })}</span>
            <Money amount={Number(amount)} large />
          </div>
        )}
      </div>
      {error.form && <Notice tone="danger">{error.form}</Notice>}
      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={form.busy}>
          {typed ? t('credit.saveAmount', { amount: formatRial(Number(amount)) }) : t('credit.save')}
        </Button>
        <Button variant="secondary" onClick={form.close} disabled={form.busy}>
          {t('rates.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
