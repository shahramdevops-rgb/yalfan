export interface LimitOptions {
  /** Milliseconds since some fixed moment; the test's own clock, `Date.now` on the server. */
  now: () => number;
  /** How many pages one visitor may open at once. */
  atOnce: number;
  /** How many more he gets each second after that, up to `atOnce` again. */
  perSecond: number;
  /** How many visitors are remembered; past it, the one seen longest ago is forgotten. */
  most: number;
}

/**
 * Counts the pages each visitor opens and says when he must wait (ADR 0097): so many at once, then so many a second,
 * so a person never meets it and a program that opens every address in a loop does. Kept in memory alone and never
 * written down (the privacy page says so), and never more of it than `most` visitors take. Answers the seconds to
 * wait, or 0 when the page may be drawn.
 */
export function createLimit({ now, atOnce, perSecond, most }: LimitOptions) {
  // The one seen longest ago stands first, since each visit puts its visitor last.
  const visitors = new Map<string, { left: number; at: number }>();

  return function wait(visitor: string): number {
    const time = now();
    const seen = visitors.get(visitor);
    const left = seen ? Math.min(atOnce, seen.left + ((time - seen.at) / 1000) * perSecond) : atOnce;
    const allowed = left >= 1;
    visitors.delete(visitor);
    visitors.set(visitor, { left: allowed ? left - 1 : left, at: time });
    if (visitors.size > most) {
      visitors.delete(visitors.keys().next().value!);
    }
    return allowed ? 0 : Math.ceil((1 - left) / perSecond);
  };
}
