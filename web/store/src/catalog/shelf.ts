/**
 * Copies of the API's answers, kept on the store's server (ADR 0060's consequences, ADR 0061): the
 * catalog in each language, and each bag's page (ADR 0066). Every page reads its copy, and the API is
 * asked again only when the copy is a minute old, so a visit costs no trip to the API, which matters
 * if the store is served from abroad (11.2b).
 *
 * - A fresh copy is answered as it is.
 * - An old copy is answered at once and renewed behind it, so no visitor waits for the API.
 * - A copy much older than that, of a page nobody has opened for a while, is renewed first and the
 *   visitor waits for it, so the first visit of the morning does not show last week's bag.
 * - A copy whose renewal fails stays, until a renewal works: a short break in the API does not
 *   take the store down. The failure is reported, and the API is not asked again for a short
 *   while, so an API that is down is not asked once a visit, nor the log filled with a line a visit.
 *   Nobody waits for it either, until it answers again.
 * - With no copy yet, the visitor waits for the first; if it fails, the page fails (the error page).
 * - One request per copy at a time, however many visitors ask together.
 * - An answer of nothing (`null`: a bag taken off the store) is not kept, and takes the old copy with
 *   it, so a bag put back is not hidden behind a kept "not found" (ADR 0060 point 19).
 *
 * A copy is never thrown away, so what is asked for must be of a known number: the store's languages,
 * or the models its catalog has, never whatever an address names.
 *
 * Written here rather than left to Next.js's own data cache, whose behaviour changed in each major
 * version (14, 15, 16): this one's is tested below, with a clock the test moves.
 */
export interface ShelfOptions<K, T> {
  load: (key: K) => Promise<T>;
  /** Milliseconds since some fixed moment; the test's own clock, `Date.now` on the server. */
  now: () => number;
  maxAgeMs: number;
  /** From this age on, a visitor waits for the renewal rather than being answered the old copy. */
  waitAfterMs: number;
  /** After a renewal fails, how long the old copy is answered before the API is asked again. */
  retryAfterMs: number;
  onError: (key: K, error: unknown) => void;
}

interface Copy<T> {
  value: T;
  /** When the API is next asked. */
  renewAt: number;
  /** From when a visitor waits for its answer. */
  waitFrom: number;
}

export function createShelf<K extends string | number, T>(options: ShelfOptions<K, T>) {
  const { load, now, maxAgeMs, waitAfterMs, retryAfterMs, onError } = options;
  const copies = new Map<K, Copy<T>>();
  const pending = new Map<K, Promise<T>>();

  function renew(key: K): Promise<T> {
    let request = pending.get(key);
    if (!request) {
      request = load(key)
        .then((value) => {
          if (value === null) {
            copies.delete(key);
          } else {
            copies.set(key, { value, renewAt: now() + maxAgeMs, waitFrom: now() + waitAfterMs });
          }
          return value;
        })
        .finally(() => pending.delete(key));
      pending.set(key, request);
    }
    return request;
  }

  /** Renews a copy; when that fails, the copy stays and is what the visitor is answered. */
  function renewOrKeep(key: K, copy: Copy<T>): Promise<T> {
    const asked = pending.has(key);
    return renew(key).catch((error: unknown) => {
      // Once for each request, not for each visitor who waited for it.
      if (!asked) {
        copies.set(key, { value: copy.value, renewAt: now() + retryAfterMs, waitFrom: Infinity });
        onError(key, error);
      }
      return copy.value;
    });
  }

  /**
   * Asks the API at once, whatever the copy's age, for a visitor who was just told that what he saw is old (ADR 0100). A renewal
   * under way may have been asked before the change, so it is waited for and another asked. When it fails the copy stays.
   */
  async function renewNow(key: K): Promise<void> {
    await pending.get(key)?.catch(() => undefined);
    const copy = copies.get(key);
    await (copy ? renewOrKeep(key, copy) : renew(key));
  }

  async function read(key: K): Promise<T> {
    const copy = copies.get(key);
    if (!copy) {
      return renew(key);
    }
    if (now() < copy.renewAt) {
      return copy.value;
    }
    const renewed = renewOrKeep(key, copy);
    return now() < copy.waitFrom ? copy.value : renewed;
  }

  return Object.assign(read, { renewNow });
}
