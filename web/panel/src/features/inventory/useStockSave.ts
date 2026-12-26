import { useState, type RefObject } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { errorMessage } from '../../shared/i18n/fa';
import { toast } from '../../shared/ui/toasts';
import { typedAmount } from './amounts';
import { refusedAt, type Stock, type StockField } from './stock';
import { stockChanged } from './stockApi';

export interface StockFormProps {
  stock: Stock;
  busy: boolean;
  setBusy: (busy: boolean) => void;
  onSaved: (next: Stock) => void;
  /** Reads the stock and its unit again, after a save refused because the page no longer shows them. */
  onStale: () => Promise<void>;
  onClose: () => void;
  /** The button that opened it, which gets the focus back when it closes. */
  line: RefObject<HTMLElement | null>;
}

type Errors = Partial<Record<StockField, string>>;

/**
 * The amount as it is typed, which is one of the unit it was typed in: when someone else changes the unit meanwhile the
 * box is empty again, or pressing save once more would make 50 metres 50 rolls (ADR 0004 point 24).
 */
export function useTypedAmount(unit: string) {
  const [entry, setEntry] = useState({ text: '', unit });
  return [
    entry.unit === unit ? entry.text : '',
    (text: string) => setEntry({ text: typedAmount(text), unit }),
  ] as const;
}

/** Sends a row of the stock from a form or a dialog, and keeps what is wrong with it beside its field. */
export function useStockSave({ setBusy, onSaved, onStale }: Pick<StockFormProps, 'setBusy' | 'onSaved' | 'onStale'>) {
  const [errors, setErrors] = useState<Errors>({});

  async function save(send: () => Promise<Stock>, done: string) {
    setBusy(true);
    setErrors({});
    try {
      onSaved(await send());
      toast(done);
    } catch (refused) {
      const problem = toProblem(refused);
      if (problem.code === stockChanged) {
        await onStale();
      }

      const { field, code } = refusedAt(problem);
      setErrors({ [field]: errorMessage(code) });
    } finally {
      setBusy(false);
    }
  }

  return {
    errors,
    setErrors,
    clear: (field: StockField) => setErrors((before) => ({ ...before, [field]: undefined, form: undefined })),
    save,
  };
}
