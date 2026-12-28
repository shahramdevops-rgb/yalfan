import { useId, useState, type FormEvent } from 'react';
import { formatDay } from '@yalfan/shared/format/dates';
import { t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { moneyApi } from './moneyApi';
import { MoneyForm } from './MoneyForm';
import { useMoneySave, type MoneyFormProps } from './useMoneySave';

/**
 * What was in the account on its first day (ADR 0093 point 8): written again after a wrong one was taken back, or for an
 * account first said to be empty. It is of that day, whenever it is written.
 */
export function OpeningForm(props: MoneyFormProps) {
  const { account, revision, busy } = props;
  const titleId = useId();
  const [amount, setAmount] = useState('');
  const { errors, setErrors, clear, save } = useMoneySave(props);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!(Number(amount) > 0)) {
      setErrors({ amount: t('pay.amountMissing') });
      return;
    }

    await save(() => moneyApi.open(account.id, revision, Number(amount)), t('openingForm.done'));
  }

  return (
    <MoneyForm
      {...props}
      titleId={titleId}
      title={t('moneyRows.opening')}
      saveLabel={t('openingForm.save')}
      onSubmit={submit}
      error={errors.form}
    >
      <p className="text-sm text-body">{t('openingForm.hint', { date: formatDay(account.openedOn) })}</p>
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
      {account.kind === 'bank' && <p className="text-sm text-body">{t('openingForm.paid')}</p>}
    </MoneyForm>
  );
}
