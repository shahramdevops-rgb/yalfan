import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t, type MessageKey } from '../../shared/i18n/fa';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { TextField } from '@yalfan/shared/ui/TextField';
import { countLength } from './issueSteps';
import { typedDigits } from './orderForm';
import { countNames, type CheckCount, type TypedCounts } from './receiveSteps';

const labels: Record<CheckCount, MessageKey> = {
  accepted: 'receive.accepted',
  rework: 'receive.rework',
  rejected: 'receive.rejected',
};

const hints: Partial<Record<CheckCount, MessageKey>> = {
  rework: 'receive.reworkHint',
  rejected: 'receive.rejectedHint',
};

interface CheckCountsProps {
  /** What the three are, for screen readers: «چند تا آورده؟». */
  label: string;
  typed: TypedCounts;
  onChange: (typed: TypedCounts) => void;
  /** The counts not typed, once a save was tried without them. */
  missing: readonly CheckCount[];
  /** What is wrong with the three together: more than are with him, or none at all. */
  error?: string;
  /** Says under «برای تعمیر» and «خراب» what each means for his pay. */
  withHints?: boolean;
  disabled?: boolean;
}

/**
 * The three counts of a check (ADR 0035): good, back for rework, rejected, each typed on the numpad,
 * zero included, with no «همه سالم» and no stepper (decided on the plan of 2.9b: nothing is assumed
 * good, and the work is counted at the desk). Shared by receiving and correcting. A count already
 * there is selected when its box gets the focus, so typing replaces it.
 */
export function CheckCounts({ label, typed, onChange, missing, error, withHints, disabled }: CheckCountsProps) {
  return (
    <div role="group" aria-label={label} className="flex flex-col gap-2">
      <div className="grid gap-4 sm:grid-cols-3">
        {countNames.map((name) => {
          const hint = withHints ? hints[name] : undefined;
          return (
            <TextField
              key={name}
              label={t(labels[name])}
              inputMode="numeric"
              autoComplete="off"
              autoFocus={name === 'accepted'}
              disabled={disabled}
              value={toPersianDigits(typed[name])}
              onFocus={(event) => event.currentTarget.select()}
              onChange={(event) => onChange({ ...typed, [name]: typedDigits(event.target.value, countLength) })}
              hint={hint && t(hint)}
              error={missing.includes(name) ? t('receive.countMissing') : undefined}
              className="w-full"
            />
          );
        })}
      </div>
      {error && <FieldError>{error}</FieldError>}
    </div>
  );
}
