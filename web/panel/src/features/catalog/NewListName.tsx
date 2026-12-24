import { useLayoutEffect, useRef, useState } from 'react';
import { Button } from '@yalfan/shared/ui/Button';
import { attempt } from '../../shared/api/refusal';
import { t } from '../../shared/i18n/fa';
import { AddNameForm } from '../../shared/ui/AddNameForm';
import { PlusIcon } from '../../shared/ui/icons';
import { catalogLists, type CatalogKind, type CatalogListItem } from './catalogListsApi';

interface NewListNameProps {
  kind: CatalogKind;
  /** What the button says, «پارچهٔ تازه». */
  button: string;
  /** The field's label once it is open. */
  label: string;
  onAdded: (item: CatalogListItem) => void;
}

/**
 * The way to a name not on the list yet, among the choices of one of a model's bags: typed once, added for every
 * bag and handed back to be chosen for this one. The lists' own field (AddNameForm), opened by its button and
 * closed by Escape or by adding.
 */
export function NewListName({ kind, button, label, onAdded }: NewListNameProps) {
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);

  // Opened by its own button, to be typed in at once.
  useLayoutEffect(() => {
    if (open) {
      box.current?.querySelector('input')?.focus();
    }
  }, [open]);

  if (!open) {
    return (
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="inline-flex h-10 items-center gap-1.5 rounded-full border border-dashed border-line-strong px-3.5 text-sm text-brand-strong hover:bg-subtle focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand"
      >
        <PlusIcon className="size-4" />
        {button}
      </button>
    );
  }

  return (
    <div
      ref={box}
      onKeyDown={(event) => {
        if (event.key === 'Escape') {
          setOpen(false);
        }
      }}
      // A line of its own under the choices, whatever room is left beside them.
      className="flex basis-full flex-col items-start gap-1"
    >
      <AddNameForm
        label={label}
        maxLength={50}
        onAdd={(name) =>
          attempt(
            () => catalogLists[kind].create(name),
            (item) => {
              setOpen(false);
              onAdded(item);
            },
          )
        }
      />
      <Button variant="link" onClick={() => setOpen(false)}>
        {t('dialog.cancel')}
      </Button>
    </div>
  );
}
