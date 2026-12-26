import type { FormEvent, ReactNode } from 'react';
import { Button } from '@yalfan/shared/ui/Button';
import { Notice } from '@yalfan/shared/ui/Notice';
import { t } from '../../shared/i18n/fa';
import { InsetForm } from '../../shared/ui/Form';
import { amountText } from './amounts';
import type { StockFormProps } from './useStockSave';

interface FrameProps extends StockFormProps {
  titleId: string;
  title: string;
  saveLabel: string;
  onSubmit: (event: FormEvent) => Promise<void>;
  /** Why it was refused, when it belongs to no field. */
  error?: string;
  children: ReactNode;
}

/**
 * The frame «خریدیم» and «شمردیم» share. No question is asked before a save: a mistake is taken back by whoever made
 * it (ADR 0004 point 22), and the form itself says what there will be.
 */
export function StockForm({ titleId, title, saveLabel, onSubmit, error, children, busy, onClose, line }: FrameProps) {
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
      <h2 id={titleId} className="font-bold">
        {title}
      </h2>
      {children}
      {error && <Notice tone="danger">{error}</Notice>}
      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={busy}>
          {saveLabel}
        </Button>
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('dialog.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}

interface BeforeAfterProps {
  unit: string;
  now: number;
  /** Null while what is typed does not say it yet. */
  after: number | null;
  children?: ReactNode;
}

/** What there is, and what there will be once the form is saved, with a sentence under them where one is due. */
export function BeforeAfter({ unit, now, after, children }: BeforeAfterProps) {
  return (
    <div className="flex flex-col gap-3 rounded-xl bg-subtle p-4" aria-live="polite">
      <dl className="grid grid-cols-2 gap-3">
        <div className="flex flex-col gap-1">
          <dt className="text-sm text-muted">{t('stock.now')}</dt>
          <dd className="text-body">{amountText(now, unit)}</dd>
        </div>
        <div className="flex flex-col gap-1">
          <dt className="text-sm text-muted">{t('stock.after')}</dt>
          <dd className="font-bold text-ink">{after === null ? t('stock.afterUnknown') : amountText(after, unit)}</dd>
        </div>
      </dl>
      {children}
    </div>
  );
}
