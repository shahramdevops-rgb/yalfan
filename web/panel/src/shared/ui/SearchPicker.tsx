import { useContext, useEffect, useId, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';
import { t } from '../i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { EnterMovesOn } from '@yalfan/shared/ui/formKeys';

/** One thing to pick: what it is called, and a line under it that tells it apart. */
export interface PickerItem {
  id: string;
  title: string;
  detail?: string;
}

interface SearchPickerProps {
  label: string;
  /** What is typed in the box; the caller finds the items for it, on the server or in the page. */
  query: string;
  onQueryChange: (query: string) => void;
  items: readonly PickerItem[];
  /** The item picked, shown in place of the box, or null while nothing is. */
  chosen: PickerItem | null;
  /** Called with the item picked, or null when «عوض کردن» puts the box back. */
  onPick: (item: PickerItem | null) => void;
  /** The sentence when no item is found for what is typed. */
  emptyText: string;
  /** The items are not yet for what is typed: the list is dimmed and Enter picks nothing. */
  loading?: boolean;
  hint?: string;
  error?: string;
  autoFocus?: boolean;
}

/**
 * The shared searchable picker (task 2.1b; 2.0's chosen prototype): type a few letters, the arrows
 * move through what is found, Enter picks. The list stands open under the box, so what can be
 * picked is seen without a click. Once picked, the item shows in a box with «عوض کردن», so the
 * choice is seen at a glance.
 *
 * After a pick the focus goes to that box, never to «عوض کردن», where the next Enter, pressed to
 * move on (ADR 0031), would undo the pick; the page moves it on to its next field once that field
 * is there (the bags of the model picked load after the pick).
 *
 * A combobox with its listbox (WAI-ARIA): the focus stays in the box and the item under the arrows
 * is told by `aria-activedescendant`.
 */
export function SearchPicker({
  label,
  query,
  onQueryChange,
  items,
  chosen,
  onPick,
  emptyText,
  loading = false,
  hint,
  error,
  autoFocus,
}: SearchPickerProps) {
  const id = useId();
  const listId = `${id}-list`;
  const hintId = `${id}-hint`;
  const errorId = `${id}-error`;
  const optionId = (index: number) => `${id}-option-${index}`;
  const movesOn = useContext(EnterMovesOn);

  const [highlighted, setHighlighted] = useState(0);
  const box = useRef<HTMLInputElement>(null);
  const picked = useRef<HTMLDivElement>(null);
  /** Where the focus goes after this pick or «عوض کردن»: set only by the person's own step. */
  const focusNext = useRef<'picked' | 'box' | null>(null);

  // Other items (more was typed) start again from the first. Told by their ids, since the caller
  // may build the same list anew on every drawing; adjusted while drawing, so the highlight never
  // points past the list for a frame.
  const itemIds = items.map((item) => item.id).join(' ');
  const [idsSeen, setIdsSeen] = useState(itemIds);
  if (idsSeen !== itemIds) {
    setIdsSeen(itemIds);
    setHighlighted(0);
  }

  const current = Math.min(highlighted, items.length - 1);

  useLayoutEffect(() => {
    const target = focusNext.current === 'picked' ? picked.current : focusNext.current === 'box' ? box.current : null;
    if (target) {
      focusNext.current = null;
      target.focus();
    }
  }, [chosen]);

  useEffect(() => {
    if (current >= 0) {
      document.getElementById(`${id}-option-${current}`)?.scrollIntoView({ block: 'nearest' });
    }
  }, [id, current]);

  function pick(item: PickerItem) {
    focusNext.current = 'picked';
    onPick(item);
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        setHighlighted(Math.min(current + 1, items.length - 1));
        break;
      case 'ArrowUp':
        event.preventDefault();
        setHighlighted(Math.max(current - 1, 0));
        break;
      case 'Enter': {
        // Enter here picks; it never moves on with nothing picked (ADR 0031). While the list is
        // still for the letters typed before, it picks nothing: it would pick from the old list.
        event.preventDefault();
        const item = items[current];
        if (item && !loading && !event.nativeEvent.isComposing) {
          pick(item);
        }
        break;
      }
      case 'Escape':
        if (query !== '') {
          event.preventDefault();
          onQueryChange('');
        }
        break;
    }
  }

  if (chosen) {
    return (
      <div role="group" aria-labelledby={`${id}-label`} className="flex flex-col gap-1.5">
        <p id={`${id}-label`} className="text-sm font-medium text-label">
          {label}
        </p>
        <div
          ref={picked}
          tabIndex={-1}
          className="flex min-h-12 items-center gap-3 rounded-lg bg-brand-soft px-3 py-2 ring-1 ring-brand-line outline-none focus-visible:ring-2"
        >
          <div className="flex min-w-0 grow flex-col">
            <span className="truncate font-medium text-ink">{chosen.title}</span>
            {chosen.detail && <span className="truncate text-sm text-muted">{chosen.detail}</span>}
          </div>
          <Button
            variant="link"
            onClick={() => {
              focusNext.current = 'box';
              onPick(null);
            }}
          >
            {t('picker.change')}
          </Button>
        </div>
        {error && <FieldError id={errorId}>{error}</FieldError>}
      </div>
    );
  }

  const describedBy = [hint && hintId, error && errorId].filter(Boolean).join(' ') || undefined;

  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm font-medium text-label">
        {label}
      </label>
      <input
        ref={box}
        id={id}
        type="text"
        role="combobox"
        aria-expanded={items.length > 0}
        aria-controls={listId}
        aria-autocomplete="list"
        aria-activedescendant={current >= 0 ? optionId(current) : undefined}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy}
        enterKeyHint={movesOn ? 'next' : undefined}
        value={query}
        onChange={(event) => onQueryChange(event.target.value)}
        onKeyDown={onKeyDown}
        autoComplete="off"
        maxLength={100}
        // The page whose purpose is entry gives its first field the focus (ADR 0031).
        autoFocus={autoFocus}
        className={`h-12 rounded-lg border bg-surface px-3 text-lg text-ink transition-colors outline-none focus:border-brand-line focus:ring-2 focus:ring-brand-glow ${error ? 'border-danger-line' : 'border-line-strong'}`}
      />
      {hint && !error && (
        <p id={hintId} className="text-sm text-muted">
          {hint}
        </p>
      )}
      {error && <FieldError id={errorId}>{error}</FieldError>}
      <ul
        id={listId}
        role="listbox"
        aria-label={label}
        aria-busy={loading || undefined}
        className={`max-h-76 overflow-y-auto rounded-lg ring-1 ring-line ${items.length === 0 ? 'hidden' : ''} ${loading ? 'opacity-60' : ''}`}
      >
        {items.map((item, index) => (
          <li
            key={item.id}
            id={optionId(index)}
            role="option"
            aria-selected={index === current}
            // The focus stays in the box, where the typing goes on.
            onMouseDown={(event) => event.preventDefault()}
            onClick={() => pick(item)}
            className={`flex cursor-pointer flex-col border-t border-line-soft px-3 py-2.5 first:border-t-0 ${
              index === current ? 'bg-brand-soft' : 'bg-surface hover:bg-subtle'
            }`}
          >
            <span className={index === current ? 'text-brand-strong' : 'text-ink'}>{item.title}</span>
            {item.detail && <span className="text-sm text-muted">{item.detail}</span>}
          </li>
        ))}
      </ul>
      {items.length === 0 && (
        <p className="rounded-lg px-3 py-2.5 text-sm text-body ring-1 ring-line" aria-live="polite">
          {loading ? t('app.loading') : emptyText}
        </p>
      )}
    </div>
  );
}
