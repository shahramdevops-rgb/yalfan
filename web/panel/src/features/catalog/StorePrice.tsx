import { useQueryClient } from '@tanstack/react-query';
import { useId, useRef, useState, type FormEvent, type KeyboardEvent, type RefObject } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { Button } from '@yalfan/shared/ui/Button';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { refusalMessage } from '../../shared/api/refusal';
import type { Write } from '../../shared/api/serialWrites';
import { t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { InsetForm } from '../../shared/ui/Form';
import { mistypedAmount } from '../production/rates';
import { productKey, productsApi, type ProductDetails } from './productsApi';

interface StorePriceProps {
  product: ProductDetails;
  write: Write<ProductDetails>;
}

/**
 * What the store sells the model for (task 11.5, ADR 0079): one price for all its bags. A tap on it opens
 * the field to type another; a model with none says what the store writes in its place. The words in Toman
 * under it are the panel's, as under every amount: the store shows the Rial figure alone.
 */
export function StorePrice({ product, write }: StorePriceProps) {
  const [open, setOpen] = useState(false);
  const line = useRef<HTMLButtonElement>(null);
  const change = t('price.change', { name: product.name });

  return (
    <div className="flex flex-col gap-3">
      <div className="flex items-start gap-2">
        <span className="shrink-0 pt-1 text-sm text-muted sm:w-20">{t('price.label')}</span>
        <button
          ref={line}
          type="button"
          onClick={() => setOpen(true)}
          title={change}
          aria-expanded={open}
          className="-my-0.5 rounded-md px-2 py-1 text-start hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand"
        >
          {product.price !== null ? (
            <Money amount={product.price} />
          ) : (
            <span className="flex flex-col">
              <span className={`font-medium ${product.isInStore ? 'text-warning' : 'text-body'}`}>
                {t('price.none')}
              </span>
              <span className="text-xs text-muted">{t('price.noneTap')}</span>
            </span>
          )}
          <span className="sr-only">{change}</span>
        </button>
      </div>

      {open && <PriceForm product={product} write={write} line={line} onClose={() => setOpen(false)} />}
    </div>
  );
}

interface PriceFormProps extends StorePriceProps {
  /** The price, which gets the focus back when the form closes. */
  line: RefObject<HTMLButtonElement | null>;
  onClose: () => void;
}

/**
 * The field opens on the price as it is, so one digit can be put right; emptied, the button takes the price
 * off, so there is no second button for it.
 */
function PriceForm({ product, write, line, onClose }: PriceFormProps) {
  const queryClient = useQueryClient();
  const headingId = useId();
  // The price this form was opened on, sent with the new one: the API refuses it if someone changed the
  // price meanwhile (Q.13), rather than one of two people's prices going unseen.
  const [shown, setShown] = useState(product.price);
  const [digits, setDigits] = useState(product.price === null ? '' : String(product.price));
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  // A zero too many, or Toman typed into the Rial field, would stand before every visitor (ADR 0031).
  const mistyped = shown !== null && digits !== '' ? mistypedAmount(Number(digits), shown) : null;
  const removing = digits === '' && shown !== null;

  async function save(event: FormEvent) {
    event.preventDefault();
    if (digits !== '' && Number(digits) === 0) {
      setError(t('price.form.zero'));
      return;
    }

    const amount = digits === '' ? null : Number(digits);
    // Nothing to save only while the page still shows the price the form was opened on: another person's price
    // may have come up since, with a change made elsewhere on the page, and closing would leave it standing.
    if (amount === shown && product.price === shown) {
      onClose();
      return;
    }

    setBusy(true);
    setError(undefined);
    try {
      await write(() => productsApi.setPrice(product.id, amount, shown));
      onClose();
    } catch (refused) {
      if (toProblem(refused).code === 'catalog.price_changed') {
        // The price as it is now comes up above the form; what was typed stays, to be saved again or not.
        await queryClient.invalidateQueries({ queryKey: productKey(product.id) });
        setShown(queryClient.getQueryData<ProductDetails>(productKey(product.id))?.price ?? null);
      }

      setError(refusalMessage(refused, 'amount'));
      setBusy(false);
    }
  }

  function onKeyDown(event: KeyboardEvent<HTMLFormElement>) {
    if (event.key === 'Escape' && !busy) {
      event.preventDefault();
      onClose();
    }
  }

  return (
    <InsetForm labelledBy={headingId} onSubmit={save} onKeyDown={onKeyDown} returnFocus={line}>
      <h3 id={headingId} className="font-bold">
        {t('price.form.title', { name: product.name })}
      </h3>
      <p className="-mt-2 text-sm text-muted">{t('price.form.hint')}</p>

      <AmountField
        label={t('price.form.amount')}
        value={digits}
        onChange={(typed) => {
          setDigits(typed);
          setError(undefined);
        }}
        error={error}
        autoFocus
        disabled={busy}
      />

      {/* Always present, so a screen reader hears the warning when it appears. */}
      <div aria-live="polite">
        {mistyped && (
          <Notice tone="warning">
            {t(mistyped === 'higher' ? 'rates.form.muchHigher' : 'rates.form.muchLower', {
              rate: t('price.form.today'),
            })}
          </Notice>
        )}
      </div>

      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={busy} disabled={digits === '' && shown === null}>
          {t(removing ? 'price.form.remove' : 'price.form.save')}
        </Button>
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('price.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
