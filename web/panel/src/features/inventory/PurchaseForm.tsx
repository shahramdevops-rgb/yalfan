import { useId, useState, type FormEvent } from 'react';
import { dayInTehran } from '@yalfan/shared/format/dates';
import { toJalali } from '@yalfan/shared/format/jalali';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { TextField } from '@yalfan/shared/ui/TextField';
import { errorMessage, t } from '../../shared/i18n/fa';
import { Chip } from '../../shared/ui/Chip';
import { Field } from '../../shared/ui/Form';
import { JalaliDateField } from '../../shared/ui/JalaliDateField';
import { amountMaxLength, amountText, readAmount, unitWord } from './amounts';
import { asksIfOnShelf, earliestReceivedOn, isInCount, receivedOnProblem, withPurchase } from './stock';
import { stockApi } from './stockApi';
import { BeforeAfter, StockForm } from './StockForm';
import { useStockSave, useTypedAmount, type StockFormProps } from './useStockSave';

/**
 * «خریدیم» (task 6.2b, ADR 0004 points 13 and 17): so much came in, on the day it came. What there is before and
 * after it is said as it is typed, so a zero too many is seen before it is saved. Of the last count's own day it
 * asks whether the purchase was on the shelf then, with nothing chosen beforehand; of any other day it does not.
 */
export function PurchaseForm(props: StockFormProps) {
  const { stock, busy } = props;
  const titleId = useId();
  const today = dayInTehran();
  const [typed, setTyped] = useTypedAmount(stock.unit);
  const [receivedOn, setReceivedOn] = useState(today);
  const [onShelf, setOnShelf] = useState<boolean | null>(null);
  const { errors, setErrors, clear, save } = useStockSave(props);

  const asked = asksIfOnShelf(stock, receivedOn);
  const inCount = isInCount(stock, receivedOn, onShelf);
  const read = readAmount(typed, stock.unit, 'purchase');

  async function submit(event: FormEvent) {
    event.preventDefault();
    const late = receivedOnProblem(receivedOn, today);
    const { amount } = read;
    const found = {
      amount: read.error ?? (amount === null ? t('stock.amountMissing') : undefined),
      receivedOn: late ? errorMessage(late) : undefined,
      onShelf: asked && onShelf === null ? errorMessage('inventory.on_shelf_unanswered') : undefined,
    };
    setErrors(found);
    if (amount === undefined || amount === null || found.receivedOn || found.onShelf) {
      return;
    }

    await save(
      () => stockApi.purchase(stock, { amount, receivedOn, onShelfAtCount: asked ? onShelf : null }),
      t('purchase.done', { amount: amountText(amount, stock.unit) }),
    );
  }

  return (
    <StockForm
      {...props}
      titleId={titleId}
      title={t('purchase.title')}
      saveLabel={t('purchase.save')}
      onSubmit={submit}
      error={errors.form}
    >
      <TextField
        label={t('purchase.amount', { unit: unitWord(stock.unit) })}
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
      <JalaliDateField
        label={t('purchase.receivedOn')}
        value={receivedOn}
        onChange={(day) => {
          setReceivedOn(day);
          // The answer was of the day it was given for.
          setOnShelf(null);
          clear('receivedOn');
          clear('onShelf');
        }}
        years={{ from: toJalali(earliestReceivedOn(today)).year, to: toJalali(today).year }}
        error={errors.receivedOn}
        disabled={busy}
      />
      {asked && (
        <Field
          label={t('purchase.onShelf')}
          hint={t('purchase.onShelfHint', { amount: amountText(lastCounted(stock), stock.unit) })}
        >
          <div className="flex flex-wrap gap-2">
            {[true, false].map((answer) => (
              <Chip
                key={String(answer)}
                label={t(answer ? 'purchase.onShelfYes' : 'purchase.onShelfNo')}
                on={onShelf === answer}
                onToggle={() => {
                  setOnShelf(answer);
                  clear('onShelf');
                }}
                disabled={busy}
              />
            ))}
          </div>
          {errors.onShelf && <FieldError>{errors.onShelf}</FieldError>}
        </Field>
      )}
      {stock.onHand === null ? (
        <p className="text-sm text-muted">{t('purchase.notCounted')}</p>
      ) : (
        <BeforeAfter
          unit={stock.unit}
          now={stock.onHand}
          after={
            typeof read.amount !== 'number' || inCount === null
              ? null
              : inCount
                ? stock.onHand
                : withPurchase(stock.onHand, read.amount)
          }
        >
          {inCount && <p className="text-sm text-body">{t('purchase.inCount')}</p>}
        </BeforeAfter>
      )}
    </StockForm>
  );
}

/** What the last count found: the stock without what was bought since. */
const lastCounted = ({ onHand, boughtSince }: StockFormProps['stock']) => withPurchase(onHand ?? 0, -boughtSince);
