// How the parts card splits a model's parts by side and puts them back together, kept apart from
// the component so it is tested without a browser. The API lists outside parts first, then
// inside ones (ADR 0033).

export interface SidedPart {
  id: string;
  place: 'outside' | 'inside';
  isActive: boolean;
  stage: { id: string; isActive: boolean } | null;
}

/** The parts of one side, in the order the API listed them. */
export const sideOf = <T extends SidedPart>(parts: readonly T[], side: SidedPart['place']): T[] =>
  parts.filter((part) => part.place === side);

/**
 * The whole list with one side replaced by `reordered`, outside first: what the order request
 * sends after a part was dragged within its side.
 */
export function withSide<T extends SidedPart>(
  parts: readonly T[],
  side: SidedPart['place'],
  reordered: readonly T[],
): T[] {
  const outside = side === 'outside' ? reordered : sideOf(parts, 'outside');
  const inside = side === 'inside' ? reordered : sideOf(parts, 'inside');
  return [...outside, ...inside];
}

/**
 * The kind of work a new outside part starts with, until one is picked: that of the model's last
 * active outside part, if its stage is still active. Nothing for a model's first outside part, so
 * the operator picks it once, rather than a stage guessed by its name.
 */
export function defaultStage(parts: readonly SidedPart[], activeStages: readonly { id: string }[]): string | undefined {
  const last = sideOf(parts, 'outside')
    .filter((part) => part.isActive && part.stage?.isActive)
    .at(-1);
  const id = last?.stage?.id;
  return id && activeStages.some((stage) => stage.id === id) ? id : undefined;
}
