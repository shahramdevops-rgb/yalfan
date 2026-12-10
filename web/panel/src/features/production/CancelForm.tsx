import { useId, useState, type FormEvent } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { reasonHint, t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { InsetForm } from '../../shared/ui/Form';
import { Notice } from '@yalfan/shared/ui/Notice';
import { TextField } from '@yalfan/shared/ui/TextField';
import { toast } from '../../shared/ui/toasts';
import type { ChangeFormProps } from './MoveForm';
import { reasonMaxLength } from './receiveSteps';
import { workOrderChanged, workOrdersApi } from './workOrdersApi';

const digits = (value: number) => toPersianDigits(String(value));

/**
 * A mistaken work order cancelled, «باطل» (ADR 0036), while none of its pieces has come back: why is
 * typed and required, and the button names the work order. No dialog asks again: the reason typed
 * is already the pause, and what was cancelled by mistake is issued again (decided on the plan of
 * 2.9c).
 */
export function CancelForm({ workOrder, form, line, onSaved, onStale }: ChangeFormProps) {
  const titleId = useId();
  const [reason, setReason] = useState('');
  const [error, setError] = useState<{ reason?: string; form?: string }>({});
  const number = digits(workOrder.number);

  async function save(event: FormEvent) {
    event.preventDefault();
    const why = reason.trim();
    setError(why ? {} : { reason: t('workOrder.reasonMissing') });
    if (!why) {
      return;
    }

    form.setBusy(true);
    try {
      const next = await workOrdersApi.cancel(workOrder.id, workOrder.revision, why);
      onSaved(next);
      toast(t('cancelWork.done', { number }));
    } catch (refused) {
      const { code } = toProblem(refused);
      if (code === workOrderChanged) {
        await onStale();
      } else if (code.startsWith('production.reason_')) {
        setError({ reason: refusalMessage(refused) });
      } else {
        setError({ form: refusalMessage(refused, 'reason') });
      }
    } finally {
      form.setBusy(false);
    }
  }

  return (
    <InsetForm
      labelledBy={titleId}
      onSubmit={save}
      returnFocus={line}
      onKeyDown={(event) => {
        if (event.key === 'Escape' && !form.busy) {
          event.preventDefault();
          form.close();
        }
      }}
    >
      <div>
        <h2 id={titleId} className="font-bold">
          {t('cancelWork.title', { number })}
        </h2>
        <p className="mt-1 text-sm text-muted">
          {t('cancelWork.hint', { count: digits(workOrder.outstanding), name: workOrder.contractor.fullName })}
        </p>
      </div>
      {workOrder.takenBack > 0 && (
        <Notice tone="warning">{t('cancelWork.movedStay', { count: digits(workOrder.takenBack) })}</Notice>
      )}
      <TextField
        label={t('cancelWork.reason')}
        autoComplete="off"
        autoFocus
        maxLength={reasonMaxLength}
        value={reason}
        onChange={(event) => {
          setReason(event.target.value);
          setError({});
        }}
        hint={reasonHint('cancelWork.reasonHint')}
        error={error.reason}
        disabled={form.busy}
      />
      {error.form && <Notice tone="danger">{error.form}</Notice>}
      <div className="flex flex-wrap gap-3">
        <Button type="submit" variant="danger" busy={form.busy}>
          {t('cancelWork.save', { number })}
        </Button>
        <Button variant="secondary" onClick={form.close} disabled={form.busy}>
          {t('rates.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
