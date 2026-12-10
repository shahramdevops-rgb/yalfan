import { useContext, useId } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { EnterMovesOn } from '@yalfan/shared/ui/formKeys';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { TextField } from '@yalfan/shared/ui/TextField';
import { inUse, typedDigits, type BagGroup, type Pieces } from './orderForm';

interface OrderBagsProps {
  groups: readonly BagGroup[];
  modelIsActive: boolean;
  pieces: Pieces;
  onChange: (pieces: Pieces) => void;
  /** The bags asked for more than an order may hold. */
  tooMany: ReadonlySet<string>;
  /** Why the bags as a whole were refused: none has pieces. */
  error?: string;
}

/**
 * The bags of the order's model, a number box each, grouped by fabric (decided 1405/09/08 with
 * 2.1b's plan): one row per bag, the same on a desk and a phone, and Enter goes down the boxes in
 * the order they are read. A box left empty leaves its bag off the order.
 */
export function OrderBags({ groups, modelIsActive, pieces, onChange, tooMany, error }: OrderBagsProps) {
  const id = useId();
  const movesOn = useContext(EnterMovesOn);

  return (
    <div role="group" aria-labelledby={`${id}-title`} aria-describedby={`${id}-hint`} className="flex flex-col gap-3">
      <div>
        <h2 id={`${id}-title`} className="text-lg font-bold">
          {t('order.bags')}
        </h2>
        <p id={`${id}-hint`} className="mt-1 text-sm text-muted">
          {t('order.bagsHint')}
        </p>
      </div>
      {error && <FieldError>{error}</FieldError>}
      {groups.map((group) => (
        <section key={group.fabric.id} aria-labelledby={`${id}-${group.fabric.id}`} className="flex flex-col">
          <h3 id={`${id}-${group.fabric.id}`} className="font-bold text-ink-soft">
            {group.fabric.name}
          </h3>
          <ul className="flex flex-col divide-y divide-line-soft sm:max-w-md">
            {group.bags.map((bag) => {
              const inputId = `${id}-${bag.id}`;
              const wrong = tooMany.has(bag.id);
              return (
                <li key={bag.id} className="flex flex-col gap-1 py-2">
                  <div className="flex items-center gap-3">
                    <label
                      id={`${inputId}-label`}
                      htmlFor={inputId}
                      className="flex grow flex-wrap items-center gap-2 text-base text-ink"
                    >
                      {bag.size ? `${bag.colour.name}${t('list.separator')}${bag.size.name}` : bag.colour.name}
                      {!inUse(bag, modelIsActive) && <StatusBadge>{t('list.inactive')}</StatusBadge>}
                    </label>
                    <input
                      id={inputId}
                      // Named with its fabric too: two fabrics may both have «مشکی · کوچک», and a
                      // screen reader reads the box's name alone.
                      aria-labelledby={`${id}-${group.fabric.id} ${inputId}-label`}
                      type="text"
                      inputMode="numeric"
                      enterKeyHint={movesOn ? 'next' : undefined}
                      autoComplete="off"
                      value={toPersianDigits(pieces[bag.id] ?? '')}
                      onChange={(event) => onChange({ ...pieces, [bag.id]: typedDigits(event.target.value) })}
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
        </section>
      ))}
    </div>
  );
}

/**
 * The due date, typed as days from the workshop's today (decided 1405/09/08), with the day it falls
 * on written under it, so the operator sees the date. Empty: no due date.
 */
export function DueDaysField({
  days,
  onChange,
  hint,
  error,
}: {
  days: string;
  onChange: (days: string) => void;
  hint: string;
  error?: string;
}) {
  return (
    <TextField
      label={t('order.dueDays')}
      inputMode="numeric"
      autoComplete="off"
      value={toPersianDigits(days)}
      onChange={(event) => onChange(typedDigits(event.target.value, 3))}
      hint={hint}
      error={error}
      className="sm:w-40"
    />
  );
}
