import { t } from '../../shared/i18n/fa';
import { Chip } from '../../shared/ui/Chip';
import type { MoneyAccountKind } from './moneyApi';

const kinds: readonly MoneyAccountKind[] = ['bank', 'cash'];

/** An account at a bank, or the cash in the workshop; none chosen until one is pressed. */
export function KindChips({
  kind,
  onPick,
  disabled,
}: {
  kind: MoneyAccountKind | null;
  onPick: (kind: MoneyAccountKind) => void;
  disabled?: boolean;
}) {
  return (
    <div className="flex flex-wrap gap-2">
      {kinds.map((each) => (
        <Chip
          key={each}
          label={t(`moneyKind.${each}`)}
          on={each === kind}
          onToggle={() => onPick(each)}
          disabled={disabled}
        />
      ))}
    </div>
  );
}
