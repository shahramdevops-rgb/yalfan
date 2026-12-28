import { useRef, useState, type FormEvent, type RefObject } from 'react';
import { magnitude } from '@yalfan/shared/format/balance';
import { formatDay } from '@yalfan/shared/format/dates';
import { Money } from '@yalfan/shared/ui/Money';
import { TextField } from '@yalfan/shared/ui/TextField';
import { t } from '../../shared/i18n/fa';
import { FormDialog } from '../../shared/ui/Dialog';
import { AccountBalance } from './AccountBalance';
import { balanceWithout, movementTitle, reasonMaxLength } from './money';
import { moneyApi, type MoneyMovement } from './moneyApi';
import { useMoneySave, type MoneyFormProps } from './useMoneySave';

interface TakeBackMoneyProps extends Omit<MoneyFormProps, 'line'> {
  movement: MoneyMovement;
  /** Where the focus goes once the row's own button is gone with it. */
  returnFocus: RefObject<HTMLElement | null>;
}

/**
 * «برگشت زدن» (ADR 0093 point 4): which row, why, and what will be in the account without it. The row stays, and the
 * one that takes it back stands above it. A transfer goes from both its accounts at once, which it says.
 */
export function TakeBackMoney({ movement, returnFocus, ...form }: TakeBackMoneyProps) {
  const { account, revision, busy, onClose } = form;
  const field = useRef<HTMLInputElement>(null);
  const [reason, setReason] = useState('');
  const { errors, setErrors, save } = useMoneySave(form);
  const title = movementTitle(movement);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const why = reason.trim();
    if (!why) {
      setErrors({ reason: t('movements.takeBackReasonMissing') });
      return;
    }

    await save(() => moneyApi.takeBack(account.id, movement.id, revision, why), t('movements.takenBack', { title }));
  }

  return (
    <FormDialog
      title={t('movements.takeBackTitle', { title })}
      submitLabel={t('movements.takeBackSave', { title })}
      submitVariant="danger"
      onSubmit={submit}
      onCancel={onClose}
      busy={busy}
      error={errors.form}
      initialFocus={field}
      returnFocus={returnFocus}
    >
      <div className="flex flex-col gap-1">
        <span className="text-sm text-muted">{formatDay(movement.occurredOn)}</span>
        <Money amount={magnitude(movement.amount)} large />
      </div>
      <p className="text-sm text-body">
        {movement.kind === 'opening'
          ? t('moneyRows.takeBackOpening')
          : movement.otherAccount
            ? t('moneyRows.takeBackTransfer', { name: movement.otherAccount.name })
            : t('movements.takeBackHint')}
      </p>
      <TextField
        ref={field}
        label={t('movements.takeBackReason')}
        autoComplete="off"
        maxLength={reasonMaxLength}
        value={reason}
        onChange={(event) => {
          setReason(event.target.value);
          setErrors({});
        }}
        hint={t('movements.takeBackReasonHint')}
        error={errors.reason}
        disabled={busy}
      />
      <div className="flex flex-col gap-1 border-t border-line-soft pt-4">
        <span className="text-xs text-muted">{t('movements.afterTakeBack')}</span>
        <AccountBalance amount={balanceWithout(account.balance, movement.amount)} large />
      </div>
    </FormDialog>
  );
}
