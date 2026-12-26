import { useId, type FormEvent } from 'react';
import { Notice } from '@yalfan/shared/ui/Notice';
import { TextField } from '@yalfan/shared/ui/TextField';
import { t } from '../../shared/i18n/fa';
import { amountMaxLength, amountText, readAmount, unitWord } from './amounts';
import { usedUntilNow } from './stock';
import { stockApi } from './stockApi';
import { BeforeAfter, StockForm } from './StockForm';
import { useStockSave, useTypedAmount, type StockFormProps } from './useStockSave';

/**
 * «شمردیم» (task 6.2b, ADR 0004 points 13 and 19): all there is now, which the stock becomes. What was used since the
 * count before it is said as it is typed, and so is more than there should be, which is told and never refused: the
 * shelf is right, and a purchase was not written.
 */
export function CountForm(props: StockFormProps) {
  const { stock, busy } = props;
  const titleId = useId();
  const [typed, setTyped] = useTypedAmount(stock.unit);
  const { errors, setErrors, clear, save } = useStockSave(props);

  const read = readAmount(typed, stock.unit, 'count');
  const counted = typeof read.amount === 'number' ? read.amount : null;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (counted === null) {
      setErrors({ amount: read.error ?? t('stock.amountMissing') });
      return;
    }

    await save(() => stockApi.count(stock, counted), t('count.done', { amount: amountText(counted, stock.unit) }));
  }

  return (
    <StockForm
      {...props}
      titleId={titleId}
      title={t('count.title')}
      saveLabel={t('count.save')}
      onSubmit={submit}
      error={errors.form}
    >
      <TextField
        label={t('count.amount', { unit: unitWord(stock.unit) })}
        hint={t('count.hint')}
        value={typed}
        onChange={(event) => {
          setTyped(event.target.value);
          clear('amount');
        }}
        error={errors.amount}
        maxLength={amountMaxLength}
        inputMode="decimal"
        autoComplete="off"
        autoFocus
        disabled={busy}
        className="sm:max-w-xs"
      />
      {stock.onHand !== null && (
        <BeforeAfter unit={stock.unit} now={stock.onHand} after={counted}>
          {counted !== null && <Used used={usedUntilNow(stock.onHand, counted)} unit={stock.unit} />}
        </BeforeAfter>
      )}
    </StockForm>
  );
}

function Used({ used, unit }: { used: number; unit: string }) {
  if (used < 0) {
    return <Notice tone="warning">{t('count.more', { amount: amountText(-used, unit) })}</Notice>;
  }

  return (
    <p className="text-sm text-body">
      {used === 0 ? t('count.usedNone') : t('count.used', { amount: amountText(used, unit) })}
    </p>
  );
}
