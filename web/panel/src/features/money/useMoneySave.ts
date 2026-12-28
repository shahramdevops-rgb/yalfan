import { useState, type RefObject } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { errorMessage } from '../../shared/i18n/fa';
import { toast } from '../../shared/ui/toasts';
import { refusedAt, type MoneyField } from './money';
import { moneyChanged, type MoneyAccount } from './moneyApi';

export interface MoneyFormProps {
  account: MoneyAccount;
  /** The number of the last row the page shows, which goes with every row it writes (ADR 0093 point 14). */
  revision: number;
  busy: boolean;
  setBusy: (busy: boolean) => void;
  /** Takes the account as the save left it, and reads its rows again; the form waits for it, still busy. */
  onSaved: (next: MoneyAccount) => Promise<void>;
  /**
   * Reads the account and its rows again, after a save refused because another row was written meanwhile; rejects when
   * they could not be read.
   */
  onStale: () => Promise<void>;
  onClose: () => void;
  /** The button that opened it, which gets the focus back when it closes. */
  line: RefObject<HTMLElement | null>;
}

type Errors = Partial<Record<MoneyField, string>>;

/** Sends a row of an account from a form or a dialog, and keeps what is wrong with it beside its field. */
export function useMoneySave({ setBusy, onSaved, onStale }: Pick<MoneyFormProps, 'setBusy' | 'onSaved' | 'onStale'>) {
  const [errors, setErrors] = useState<Errors>({});

  async function save(send: () => Promise<MoneyAccount>, done: string) {
    setBusy(true);
    setErrors({});
    try {
      await onSaved(await send());
      toast(done);
    } catch (refused) {
      let problem = toProblem(refused);
      if (problem.code === moneyChanged) {
        try {
          await onStale();
        } catch (unread) {
          // What was written meanwhile, this very row perhaps, was not seen, so nobody is told to send it again.
          problem = toProblem(unread);
        }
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
    clear: (field: MoneyField) => setErrors((before) => ({ ...before, [field]: undefined, form: undefined })),
    save,
  };
}
