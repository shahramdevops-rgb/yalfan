import { describe, expect, it } from 'vitest';
import type { Locale } from '../i18n/locales';
import { createShelf } from './shelf';

/** A shelf over a fake API whose answers the test hands out, with a clock the test moves. */
function setup() {
  let time = 0;
  const requests: { locale: Locale; resolve: (value: string | null) => void; reject: (error: Error) => void }[] = [];
  const errors: unknown[] = [];
  const read = createShelf<Locale, string | null>({
    load: (locale) => new Promise((resolve, reject) => requests.push({ locale, resolve, reject })),
    now: () => time,
    maxAgeMs: 60_000,
    waitAfterMs: 600_000,
    retryAfterMs: 10_000,
    onError: (_, error) => errors.push(error),
  });
  return {
    read,
    requests,
    errors,
    advance: (ms: number) => (time += ms),
    /** Lets the promises settle, as the server would between two visits. */
    settle: () => new Promise((resolve) => setTimeout(resolve, 0)),
  };
}

describe('the catalog’s copy on the store’s server', () => {
  it('asks the API once for the first visitors of a language, and keeps the answer', async () => {
    const { read, requests, settle } = setup();

    const first = read('fa');
    const second = read('fa');
    expect(requests).toHaveLength(1);
    requests[0]!.resolve('fa 1');

    expect(await Promise.all([first, second])).toEqual(['fa 1', 'fa 1']);
    await settle();
    expect(await read('fa')).toBe('fa 1');
    expect(requests).toHaveLength(1);
  });

  it('keeps a copy per language', async () => {
    const { read, requests } = setup();

    const fa = read('fa');
    const en = read('en');

    expect(requests.map((request) => request.locale)).toEqual(['fa', 'en']);
    requests[0]!.resolve('fa 1');
    requests[1]!.resolve('en 1');
    expect([await fa, await en]).toEqual(['fa 1', 'en 1']);
  });

  it('answers a copy a minute old at once and renews it behind, once', async () => {
    const { read, requests, advance, settle } = setup();
    const first = read('fa');
    requests[0]!.resolve('fa 1');
    await first;

    advance(59_999);
    expect(await read('fa')).toBe('fa 1');
    expect(requests).toHaveLength(1);

    advance(1);
    expect(await read('fa')).toBe('fa 1');
    expect(await read('fa')).toBe('fa 1');
    expect(requests).toHaveLength(2);

    requests[1]!.resolve('fa 2');
    await settle();
    expect(await read('fa')).toBe('fa 2');
  });

  it('keeps the last copy while the API fails, says so, waits before asking again, and takes the next answer', async () => {
    const { read, requests, errors, advance, settle } = setup();
    const first = read('ar');
    requests[0]!.resolve('ar 1');
    await first;

    advance(60_000);
    expect(await read('ar')).toBe('ar 1');
    requests[1]!.reject(new Error('API down'));
    await settle();
    expect(errors).toHaveLength(1);

    // Not asked again on every visit while it is down: the old copy for ten seconds.
    advance(9_999);
    expect(await read('ar')).toBe('ar 1');
    expect(requests).toHaveLength(2);

    advance(1);
    expect(await read('ar')).toBe('ar 1');
    expect(requests).toHaveLength(3);
    requests[2]!.reject(new Error('API still down'));
    await settle();
    expect(errors).toHaveLength(2);

    advance(10_000);
    expect(await read('ar')).toBe('ar 1');
    expect(requests).toHaveLength(4);
    requests[3]!.resolve('ar 2');
    await settle();
    expect(await read('ar')).toBe('ar 2');
    expect(errors).toHaveLength(2);

    // And a minute from the answer that came, not from the failures.
    advance(59_999);
    expect(await read('ar')).toBe('ar 2');
    expect(requests).toHaveLength(4);
  });

  it('renews a copy nobody has asked for in ten minutes before it answers, once for all who wait', async () => {
    const { read, requests, advance } = setup();
    const first = read('fa');
    requests[0]!.resolve('fa 1');
    await first;

    advance(599_999);
    expect(await read('fa')).toBe('fa 1');
    expect(requests).toHaveLength(2);

    advance(1);
    const waiting = [read('fa'), read('fa')];
    expect(requests).toHaveLength(2);
    requests[1]!.resolve('fa 2');
    expect(await Promise.all(waiting)).toEqual(['fa 2', 'fa 2']);
  });

  it('answers a very old copy when the API fails, says so once, and nobody waits again until it is back', async () => {
    const { read, requests, errors, advance, settle } = setup();
    const first = read('fa');
    requests[0]!.resolve('fa 1');
    await first;

    advance(3_600_000);
    const waiting = [read('fa'), read('fa')];
    requests[1]!.reject(new Error('API down'));
    expect(await Promise.all(waiting)).toEqual(['fa 1', 'fa 1']);
    expect(errors).toHaveLength(1);

    advance(3_600_000);
    // Asked again behind it: this visitor is answered with the request still open.
    expect(await read('fa')).toBe('fa 1');
    expect(requests).toHaveLength(3);
    requests[2]!.resolve('fa 2');
    await settle();
    expect(await read('fa')).toBe('fa 2');

    // And from then on a very old copy is waited for again.
    advance(600_000);
    const next = read('fa');
    requests[3]!.resolve('fa 3');
    expect(await next).toBe('fa 3');
  });

  it('does not keep an answer of nothing, and forgets the copy it replaces', async () => {
    const { read, requests, advance, settle } = setup();
    const first = read('fa');
    requests[0]!.resolve('fa 1');
    await first;

    advance(60_000);
    expect(await read('fa')).toBe('fa 1');
    requests[1]!.resolve(null);
    await settle();

    // Gone, and asked for again on each visit, so it is there the moment it is back.
    const gone = read('fa');
    requests[2]!.resolve(null);
    expect(await gone).toBeNull();
    const back = read('fa');
    requests[3]!.resolve('fa 2');
    expect(await back).toBe('fa 2');
    expect(await read('fa')).toBe('fa 2');
    expect(requests).toHaveLength(4);
  });

  it('fails the page when there is no copy yet, and asks again on the next visit', async () => {
    const { read, requests } = setup();

    const first = read('en');
    requests[0]!.reject(new Error('API down'));
    await expect(first).rejects.toThrow('API down');

    const second = read('en');
    expect(requests).toHaveLength(2);
    requests[1]!.resolve('en 1');
    expect(await second).toBe('en 1');
  });

  it('is read again at once when asked to be, after a request already on its way, and stays when that fails', async () => {
    const { read, requests, errors, settle } = setup();
    const first = read('fa');
    const renewed = read.renewNow('fa');
    await settle();
    // The first may have been answered before the change: another is asked once it is back.
    expect(requests).toHaveLength(1);
    requests[0]!.resolve('fa 1');
    await first;
    await settle();
    expect(requests).toHaveLength(2);
    requests[1]!.resolve('fa 2');
    await renewed;
    expect(await read('fa')).toBe('fa 2');
    expect(requests).toHaveLength(2);

    const failed = read.renewNow('fa');
    await settle();
    requests[2]!.reject(new Error('down'));
    await failed;
    expect(await read('fa')).toBe('fa 2');
    expect(errors).toHaveLength(1);
  });
});
