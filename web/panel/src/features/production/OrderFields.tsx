import { useContext, useId } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { EnterMovesOn } from '@yalfan/shared/ui/formKeys';
import { TextField } from '@yalfan/shared/ui/TextField';
import { typedDigits, type Pieces, type SizeBox } from './orderForm';

/** The sum of the sizes typed, «جمع: ۲۵۰ عدد»; not shown for one number alone, which is its own sum. */
export function OrderTotal({ lines }: { lines: readonly { quantity: number }[] }) {
  const sum = lines.reduce((total, line) => total + line.quantity, 0);
  return (
    <p className="text-sm text-body" aria-live="polite">
      {sum === 0 ? t('order.noneYet') : t('order.total', { pieces: toPersianDigits(String(sum)) })}
    </p>
  );
}

interface OrderPiecesProps {
  /** The model's sizes, or one box alone when it has none (`sizeBoxes`). */
  boxes: readonly SizeBox[];
  pieces: Pieces;
  onChange: (pieces: Pieces) => void;
  /** The boxes asked for more than an order may hold. */
  tooMany: ReadonlySet<string>;
  /** Why the pieces as a whole were refused: none is typed. */
  error?: string;
}

/**
 * How many to make (ADR 0080): one number for a model without sizes, and for one with sizes a row with
 * a number box for each, the same on a desk and a phone, Enter going down the boxes in the order they
 * are read. A box left empty leaves its size off the order.
 */
export function OrderPieces({ boxes, pieces, onChange, tooMany, error }: OrderPiecesProps) {
  const id = useId();
  const movesOn = useContext(EnterMovesOn);
  const only = boxes.length === 1 && boxes[0]!.name === null ? boxes[0]! : null;

  if (only) {
    return (
      <TextField
        label={t('order.count')}
        inputMode="numeric"
        autoComplete="off"
        value={toPersianDigits(pieces[only.id] ?? '')}
        onChange={(event) => onChange({ ...pieces, [only.id]: typedDigits(event.target.value) })}
        error={tooMany.has(only.id) ? t('order.tooMany') : error}
        className="sm:w-40"
      />
    );
  }

  return (
    <div role="group" aria-labelledby={`${id}-title`} aria-describedby={`${id}-hint`} className="flex flex-col gap-3">
      <div>
        <h2 id={`${id}-title`} className="text-lg font-bold">
          {t('order.sizes')}
        </h2>
        <p id={`${id}-hint`} className="mt-1 text-sm text-muted">
          {t('order.sizesHint')}
        </p>
      </div>
      {error && <FieldError>{error}</FieldError>}
      <ul className="flex flex-col divide-y divide-line-soft sm:max-w-md">
        {boxes.map((box) => {
          const inputId = `${id}-${box.id}`;
          const wrong = tooMany.has(box.id);
          return (
            <li key={box.id} className="flex flex-col gap-1 py-2">
              <div className="flex items-center gap-3">
                <label htmlFor={inputId} className="grow text-base text-ink">
                  {box.name ?? t('order.noSize')}
                </label>
                <input
                  id={inputId}
                  type="text"
                  inputMode="numeric"
                  enterKeyHint={movesOn ? 'next' : undefined}
                  autoComplete="off"
                  value={toPersianDigits(pieces[box.id] ?? '')}
                  onChange={(event) => onChange({ ...pieces, [box.id]: typedDigits(event.target.value) })}
                  aria-invalid={wrong || undefined}
                  aria-describedby={wrong ? `${inputId}-error` : undefined}
                  className={`h-12 w-28 rounded-lg border bg-surface px-3 text-center text-lg text-ink outline-none focus:border-brand-line focus:ring-2 focus:ring-brand-glow ${wrong ? 'border-danger-line' : 'border-line-strong'}`}
                />
              </div>
              {wrong && <FieldError id={`${inputId}-error`}>{t('order.tooMany')}</FieldError>}
            </li>
          );
        })}
      </ul>
    </div>
  );
}
