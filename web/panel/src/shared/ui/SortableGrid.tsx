import { useLayoutEffect, useRef, useState, type KeyboardEvent, type PointerEvent, type ReactNode } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../i18n/fa';
import { GripIcon } from './icons';
import { dropPlace, moveItem, type Point } from './sortable';

interface Drag {
  from: number;
  to: number;
  pointerId: number;
  /** The tiles' middles when the drag started. */
  middles: Point[];
}

interface SortableGridProps<T> {
  items: readonly T[];
  getId: (item: T) => string;
  /** The tile's name for screen readers, such as «عکس ۲ برزنت مشکی». */
  getName: (item: T) => string;
  /** A tile was dropped at a new place, or moved with the arrow keys. */
  onMove: (from: number, to: number) => void;
  /** While true, a drag or a key press does nothing (the last move is still being saved). */
  locked?: boolean;
  /** `place` is where the tile stands now, also while one is being dragged. */
  renderItem: (item: T, place: number) => ReactNode;
  /** What stands after the tiles, such as the one that adds more. */
  children?: ReactNode;
}

/** The page reads from the right, so the next place is on the left. */
const steps: Record<string, number> = { ArrowLeft: 1, ArrowDown: 1, ArrowRight: -1, ArrowUp: -1 };

/**
 * Tiles put in order by dragging, as `SortableList` does for rows (ADR 0067): photos stand beside each
 * other, where a row's «up» and «down» mean nothing. A mouse drags a tile from anywhere on it; a finger
 * and the keyboard by its handle, since a finger on the photo scrolls the page. While one is dragged
 * the others make room at once, by CSS `order`: the elements stay where they are in the page, so the
 * dragged one keeps the pointer.
 */
export function SortableGrid<T>({
  items,
  getId,
  getName,
  onMove,
  locked = false,
  renderItem,
  children,
}: SortableGridProps<T>) {
  const listRef = useRef<HTMLUListElement>(null);
  // Read by the handlers, for the reason in SortableList: a quick flick ends before React has drawn it.
  const dragRef = useRef<Drag | null>(null);
  const [drag, setDragState] = useState<Drag | null>(null);
  const setDrag = (next: Drag | null) => {
    dragRef.current = next;
    setDragState(next);
  };
  const [announcement, setAnnouncement] = useState('');
  // A tile moved with the keyboard loses the focus when React moves its element.
  const refocus = useRef<string | null>(null);

  useLayoutEffect(() => {
    if (refocus.current === null) {
      return;
    }

    listRef.current?.querySelector<HTMLElement>(`[data-handle="${CSS.escape(refocus.current)}"]`)?.focus();
    refocus.current = null;
  }, [items]);

  function start(event: PointerEvent<HTMLLIElement>, index: number) {
    const target = event.target as Element;
    const onHandle = target.closest('[data-handle]') !== null;
    // The tile's own buttons are pressed, not dragged.
    const draggable = onHandle || (event.pointerType === 'mouse' && target.closest('button') === null);
    if (locked || !draggable || items.length < 2 || !event.isPrimary || event.button !== 0 || !listRef.current) {
      return;
    }

    const tiles = Array.from(listRef.current.querySelectorAll<HTMLElement>(':scope > [data-tile]'));
    event.currentTarget.setPointerCapture(event.pointerId);
    setDrag({
      from: index,
      to: index,
      pointerId: event.pointerId,
      middles: tiles.map((tile) => {
        const box = tile.getBoundingClientRect();
        return { x: box.left + box.width / 2, y: box.top + box.height / 2 };
      }),
    });
  }

  function move(event: PointerEvent) {
    const current = dragRef.current;
    if (!current || event.pointerId !== current.pointerId) {
      return;
    }

    const to = dropPlace(current.middles, { x: event.clientX, y: event.clientY });
    if (to !== current.to) {
      setDrag({ ...current, to });
    }
  }

  function end(event: PointerEvent, dropped: boolean) {
    const current = dragRef.current;
    if (!current || event.pointerId !== current.pointerId) {
      return;
    }

    setDrag(null);
    if (dropped && current.to !== current.from) {
      finish(current.from, current.to);
    }
  }

  function onKeyDown(event: KeyboardEvent, index: number) {
    const step = steps[event.key];
    if (step === undefined) {
      return;
    }

    event.preventDefault();
    const to = index + step;
    if (locked || to < 0 || to >= items.length) {
      return;
    }

    refocus.current = getId(items[index]!);
    finish(index, to);
  }

  function finish(from: number, to: number) {
    setAnnouncement(t('sortable.moved', { name: getName(items[from]!), place: toPersianDigits(String(to + 1)) }));
    onMove(from, to);
  }

  const indexes = items.map((_, index) => index);
  const shown = drag ? moveItem(indexes, drag.from, drag.to) : indexes;
  const movable = items.length > 1;

  return (
    <>
      <ul ref={listRef} className={`flex flex-wrap gap-3 ${drag ? 'select-none' : ''}`}>
        {items.map((item, index) => {
          const id = getId(item);
          const place = shown.indexOf(index);
          const dragged = drag?.from === index;
          return (
            <li
              key={id}
              data-tile
              style={{ order: place }}
              onPointerDown={(event) => start(event, index)}
              onPointerMove={move}
              onPointerUp={(event) => end(event, true)}
              onPointerCancel={(event) => end(event, false)}
              className={`relative w-36 rounded-lg ${dragged ? 'opacity-60 shadow-lg ring-2 ring-brand' : ''} ${
                drag ? 'cursor-grabbing' : movable && !locked ? 'cursor-grab' : ''
              }`}
            >
              {renderItem(item, place)}
              {movable && (
                <button
                  type="button"
                  data-handle={id}
                  aria-label={t('sortable.gridHandle', { name: getName(item) })}
                  aria-disabled={locked || undefined}
                  onKeyDown={(event) => onKeyDown(event, index)}
                  className={`absolute start-1 bottom-1 touch-none rounded-md bg-surface p-1.5 text-body shadow-sm ring-1 ring-line focus-visible:outline-2 focus-visible:outline-brand ${
                    locked ? 'cursor-wait opacity-60' : 'cursor-[inherit] hover:bg-fill'
                  }`}
                >
                  <GripIcon className="size-4" />
                </button>
              )}
            </li>
          );
        })}
        {children}
      </ul>
      <p aria-live="polite" className="sr-only">
        {announcement}
      </p>
    </>
  );
}
