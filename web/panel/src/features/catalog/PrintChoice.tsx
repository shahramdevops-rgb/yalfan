import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { refusalMessage } from '../../shared/api/refusal';
import type { Write } from '../../shared/api/serialWrites';
import { byPersianName } from '../../shared/format/persianOrder';
import { t } from '../../shared/i18n/fa';
import { Chip } from '../../shared/ui/Chip';
import { catalogListKey, type CatalogListItem } from './catalogListsApi';
import { NewListName } from './NewListName';
import { patternsApi, patternsKey, type Pattern } from './patternsApi';
import { mostPrints, withOne } from './photos';

interface PrintChoiceProps {
  productId: string;
  pattern: Pattern;
  /** The bag's name, «کیف ۲», for the choice's own name. */
  name: string;
  prints: readonly CatalogListItem[];
  write: Write<Pattern[]>;
}

/**
 * The prints a buyer finds the bag by in the store, «پلنگی», «گلیم» (task 11.5d, ADR 0085), or none: any of the
 * list, three at most, pressed again to take one off, and one not on it yet added here. Saved at each press and
 * shown before the answer, as the colours are, so a second press reads the first. Switched-off prints are left
 * out, unless the bag already has one (ADR 0022).
 */
export function PrintChoice({ productId, pattern, name, prints, write }: PrintChoiceProps) {
  const queryClient = useQueryClient();
  const [error, setError] = useState<string>();
  const key = patternsKey(productId);
  const chosen = new Set(pattern.printIds);
  const shown = byPersianName(prints.filter((print) => print.isActive || chosen.has(print.id)));
  const full = chosen.size >= mostPrints;

  async function tap(printId: string) {
    await queryClient.cancelQueries({ queryKey: key });
    const of = (patterns?: readonly Pattern[]) =>
      patterns?.find((each) => each.id === pattern.id)?.printIds ?? pattern.printIds;
    // On or off as the page has it now, the last press included, though its answer may not be back.
    const on = !of(queryClient.getQueryData<Pattern[]>(key)).includes(printId);
    queryClient.setQueryData<Pattern[]>(
      key,
      (patterns) =>
        patterns &&
        patterns.map((each) =>
          each.id === pattern.id ? { ...each, printIds: withOne(each.printIds, printId, on) } : each,
        ),
    );
    setError(undefined);

    try {
      // Put on what the save before it left: an answer that came between two presses shows the bag without the
      // later one, and a list made from the page then would drop it.
      await write((saved) => patternsApi.setPrints(productId, pattern.id, withOne(of(saved), printId, on)));
    } catch (refusal) {
      setError(refusalMessage(refusal));
      await queryClient.invalidateQueries({ queryKey: key });
    }
  }

  async function added(print: CatalogListItem) {
    await queryClient.invalidateQueries({ queryKey: catalogListKey('prints') });
    await tap(print.id);
  }

  return (
    <div className="flex flex-col gap-2">
      <div role="group" aria-label={t('patterns.printsLabel', { name })} className="flex flex-wrap items-center gap-2">
        <span aria-hidden="true" className="text-sm font-medium text-label">
          {t('patterns.prints')}
        </span>
        {shown.map((print) => (
          <Chip
            key={print.id}
            label={print.name}
            on={chosen.has(print.id)}
            faded={full && !chosen.has(print.id)}
            note={print.isActive ? undefined : t('list.inactive')}
            onToggle={() => void tap(print.id)}
          />
        ))}
        {!full && (
          <NewListName
            kind="prints"
            button={t('patterns.addPrint')}
            label={t('patterns.newPrintLabel')}
            onAdded={(print) => void added(print)}
          />
        )}
      </div>
      {full && <p className="text-sm text-muted">{t('patterns.printsFull')}</p>}
      {error && <FieldError>{error}</FieldError>}
    </div>
  );
}
