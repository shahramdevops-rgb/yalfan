import { useRef, useState, type FormEvent, type RefObject } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { formatDate, formatDay } from '@yalfan/shared/format/dates';
import { errorMessage, reasonHint, t } from '../../shared/i18n/fa';
import { FormDialog } from '../../shared/ui/Dialog';
import { Money } from '@yalfan/shared/ui/Money';
import { TextField } from '@yalfan/shared/ui/TextField';
import { balanceAfter, entryTitle, reasonMaxLength, refusedAt } from './account';
import { magnitude } from '@yalfan/shared/format/balance';
import { accountApi, accountChanged, type ContractorAccount, type LedgerEntry } from './accountApi';
import { Balance } from './Balance';
import { MaskedIban } from '@yalfan/shared/ui/MaskedIban';

interface TakeBackDialogProps {
  account: ContractorAccount;
  entry: LedgerEntry;
  busy: boolean;
  setBusy: (busy: boolean) => void;
  onSaved: (next: ContractorAccount) => void;
  /** Reads the account again, after a save refused because it has changed. */
  onStale: () => Promise<void>;
  onClose: () => void;
  /** Where the focus goes once the entry's own button is gone with it. */
  returnFocus: RefObject<HTMLElement | null>;
}

/**
 * «برگشت زدن» (ADR 0037, ADR 0039): which entry, why, and the balance once it is taken back, all in
 * the dialog that asks it, so nothing else asks again. The entry stays in the ledger and its
 * reversal beside it. It moves no money: one who was really paid is not paid less by it. A payment goes back to the
 * workshop's account it was taken from as well, in the same save (task 7.1c).
 */
export function TakeBackDialog({
  account,
  entry,
  busy,
  setBusy,
  onSaved,
  onStale,
  onClose,
  returnFocus,
}: TakeBackDialogProps) {
  const field = useRef<HTMLInputElement>(null);
  const [reason, setReason] = useState('');
  const [error, setError] = useState<{ reason?: string; form?: string }>({});

  const title = entryTitle(entry);
  const { transfer } = entry;

  async function save(event: FormEvent) {
    event.preventDefault();
    const why = reason.trim();
    if (!why) {
      setError({ reason: t('workOrder.reasonMissing') });
      return;
    }

    setBusy(true);
    setError({});
    try {
      onSaved(await accountApi.takeBack(account.contractor.id, entry.id, account.revision, why));
    } catch (refused) {
      const problem = toProblem(refused);
      const { field: at, code } = refusedAt(problem);
      if (problem.code === accountChanged) {
        await onStale();
      }

      setError(at === 'reason' ? { reason: errorMessage(code) } : { form: errorMessage(code) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <FormDialog
      title={t('account.takeBackTitle', { title })}
      submitLabel={t('account.takeBackSave', { title })}
      submitVariant="danger"
      onSubmit={save}
      onCancel={onClose}
      busy={busy}
      error={error.form}
      initialFocus={field}
      returnFocus={returnFocus}
    >
      <div className="flex flex-col gap-1">
        <span className="text-sm text-muted">
          {t('account.recordedOn', { date: formatDate(entry.recordedAt) })}
          {transfer && (
            <>
              {t('list.separator')}
              {t('account.sentOn', { date: formatDay(transfer.paidOn) })} <MaskedIban masked={transfer.maskedIban} />
            </>
          )}
        </span>
        <Money amount={magnitude(entry.amount)} large />
      </div>
      <p className="text-sm text-body">
        {t(transfer ? 'account.takeBackTransferHint' : 'account.takeBackHint', { title })}
      </p>
      {/* «اگر», since one sent before that account was added was never taken from it (ADR 0093 point 28). */}
      {transfer?.fromAccount && (
        <p className="text-sm text-body">{t('account.takeBackFromHint', { name: transfer.fromAccount.name })}</p>
      )}
      <TextField
        ref={field}
        label={t('account.takeBackReason')}
        autoComplete="off"
        maxLength={reasonMaxLength}
        value={reason}
        onChange={(event) => {
          setReason(event.target.value);
          setError({});
        }}
        hint={reasonHint('account.takeBackReasonHint')}
        error={error.reason}
        disabled={busy}
      />
      <div className="flex flex-col gap-1 border-t border-line-soft pt-4">
        <span className="text-xs text-muted">{t('account.afterTakeBack')}</span>
        <Balance name={account.contractor.fullName} balance={balanceAfter(account.balance, entry.amount)} />
      </div>
    </FormDialog>
  );
}
