import type { FormEvent, ReactNode } from 'react';
import { Button } from '@yalfan/shared/ui/Button';
import { Notice } from '@yalfan/shared/ui/Notice';
import { t } from '../../shared/i18n/fa';
import { InsetForm } from '../../shared/ui/Form';
import type { MoneyFormProps } from './useMoneySave';

interface FrameProps extends Pick<MoneyFormProps, 'busy' | 'onClose' | 'line'> {
  titleId: string;
  title: string;
  /** Undefined while nothing is there to save yet. */
  saveLabel?: string;
  onSubmit: (event: FormEvent) => Promise<void>;
  /** Why it was refused, when it belongs to no field. */
  error?: string;
  children: ReactNode;
}

/**
 * The frame of an account's two forms. No question is asked before a save: the owner and the manager, who alone come
 * here, take a mistake back themselves, and the form says what will be in the account.
 */
export function MoneyForm({ titleId, title, saveLabel, onSubmit, error, children, busy, onClose, line }: FrameProps) {
  return (
    <InsetForm
      labelledBy={titleId}
      onSubmit={onSubmit}
      returnFocus={line}
      onKeyDown={(event) => {
        // Escape in an open list closes the list, not the form.
        if (event.key === 'Escape' && !(event.target instanceof HTMLSelectElement) && !busy) {
          event.preventDefault();
          onClose();
        }
      }}
    >
      <h3 id={titleId} className="font-bold">
        {title}
      </h3>
      {children}
      {error && <Notice tone="danger">{error}</Notice>}
      <div className="flex flex-wrap gap-3">
        {saveLabel && (
          <Button type="submit" busy={busy}>
            {saveLabel}
          </Button>
        )}
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('dialog.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
