import { useLayoutEffect, useRef } from 'react';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { t } from '../../shared/i18n/fa';
import { Chip } from '../../shared/ui/Chip';
import { Field } from '../../shared/ui/Form';
import { TextLink } from '../../shared/ui/Links';
import { expenseCategoriesAddress, type ExpenseCategory } from './categories';

interface CategoryChipsProps {
  /** Those in use, in the order to show. */
  categories: readonly ExpenseCategory[];
  chosen: ExpenseCategory | undefined;
  /** Whether anything is typed in the form, which leaving the page would lose. */
  typed: boolean;
  onPick: (category: ExpenseCategory) => void;
  error?: string;
  disabled?: boolean;
}

/**
 * «برای چه رفت؟» (task 7.3, ADR 0096): one press in place of words, none chosen until one is pressed. It is the next
 * thing asked once money is said to have gone out, so it takes the focus as it is drawn. The way to the list is there
 * until one is pressed or something is typed, which leaving the page would lose; with none in use it is the only way on.
 */
export function CategoryChips({ categories, chosen, typed, onPick, error, disabled }: CategoryChipsProps) {
  const chips = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const row = chips.current;
    (row?.querySelector<HTMLElement>('[aria-pressed="true"]') ?? row?.querySelector('button'))?.focus();
  }, []);

  return (
    <Field label={t('moneyForm.category')}>
      {categories.length === 0 ? (
        <p className="text-sm text-body">{t('moneyForm.categoryNone')}</p>
      ) : (
        <div ref={chips} className="flex flex-wrap gap-2">
          {categories.map((category) => (
            <Chip
              key={category.id}
              label={category.name}
              on={category.id === chosen?.id}
              onToggle={() => onPick(category)}
              disabled={disabled}
            />
          ))}
        </div>
      )}
      {error && <FieldError>{error}</FieldError>}
      {(categories.length === 0 || (!chosen && !typed)) && (
        <div className="flex pt-1">
          <TextLink to={expenseCategoriesAddress}>{t('moneyForm.categoryEdit')}</TextLink>
        </div>
      )}
    </Field>
  );
}
