import { Chip } from '../../shared/ui/Chip';
import { materialUnits, unitWord } from './amounts';

interface UnitChipsProps {
  /** The unit chosen, or null before one is. */
  unit: string | null;
  onPick: (unit: string) => void;
  disabled?: boolean;
}

/** What a material is counted in: one of the six, picked by pressing it. */
export function UnitChips({ unit, onPick, disabled }: UnitChipsProps) {
  return (
    <div className="flex flex-wrap gap-2">
      {materialUnits.map((each) => (
        <Chip key={each} label={unitWord(each)} on={unit === each} onToggle={() => onPick(each)} disabled={disabled} />
      ))}
    </div>
  );
}
