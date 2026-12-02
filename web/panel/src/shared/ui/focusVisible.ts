/**
 * Moves the focus to the first element in `container` matching `selector` that is drawn. A
 * `DataTable`'s rows are in the page twice (the table and the cards, one of them hidden by the
 * width), so the first match is not always the one on screen. Used where a step of a page puts the
 * focus on what its keyboard picks next (issuing work, 2.9).
 */
export function focusVisible(container: HTMLElement | null, selector: string) {
  const target = Array.from(container?.querySelectorAll<HTMLElement>(selector) ?? []).find(
    (element) => element.getClientRects().length > 0,
  );
  target?.focus();
}
