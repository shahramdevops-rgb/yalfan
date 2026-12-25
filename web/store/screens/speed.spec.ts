import { expect, test, type PlaywrightWorkerArgs } from '@playwright/test';
import { links } from '../src/shell/links';
import { ports } from './ports';

// How much the store's three busiest pages send and how soon their photo shows (task 11.6b, ADR 0089): on a phone, at
// its first visit, on a slow line, through the door a visitor comes by (screens/door.ts), the photos as heavy as the
// workshop's. Run alone, after every other test (playwright.config.ts), since a busy machine is a slow store.

/** What a page besides its photos may send, in kilobytes as they travel: itself, its styles, scripts and faces. */
const codeLimit = 260;

/**
 * Each page's photos, in kilobytes, those in view and just under it; and how soon the large one in view shows, in
 * milliseconds. A little over what each was on 1405/10/04, so that a change which makes one worse is noticed. A
 * change that must send more raises its number here, and says why in ADR 0089.
 */
const pages = {
  home: { path: links.home('fa'), photosLimit: 250, shownLimit: 2400 },
  list: { path: links.bags('fa'), photosLimit: 250, shownLimit: 1500 },
  // A bag of three photos: its second comes once the page has loaded, before anyone asks for it.
  bag: { path: links.bag('fa', 109, 2), photosLimit: 320, shownLimit: 3200 },
};

/** Lighthouse's slow 4G, without its slowed processor, which would make the time the machine's and not the page's. */
const slow4G = { offline: false, latency: 150, downloadThroughput: 1.6e6 / 8, uploadThroughput: 750e3 / 8 };

/** As sharp as today's phones, which ask for a photo three times as wide as they show it. */
const phone = { viewport: { width: 390, height: 844 }, deviceScaleFactor: 3, isMobile: true, hasTouch: true };

const kilobytes = (downloads: readonly { bytes: number }[]) =>
  Math.round(downloads.reduce((sum, { bytes }) => sum + bytes, 0) / 1024);

/**
 * One first visit: everything the page downloads until it rests, the heaviest first, and the largest thing in view.
 * In a browser of its own: Chrome's later visits on a slow line show the photo in half the time, and a first
 * visitor's browser has had none (ADR 0089 point 12).
 */
async function visit({ chromium }: PlaywrightWorkerArgs['playwright'], path: string) {
  const browser = await chromium.launch();
  try {
    const context = await browser.newContext({
      ...phone,
      baseURL: `https://127.0.0.1:${ports.door}`,
      ignoreHTTPSErrors: true,
    });
    const page = await context.newPage();
    const network = await context.newCDPSession(page);
    const addresses = new Map<string, URL>();
    const downloads: { address: string; bytes: number }[] = [];
    const missing: string[] = [];
    network.on('Network.requestWillBeSent', ({ requestId, request }) => addresses.set(requestId, new URL(request.url)));
    network.on('Network.loadingFinished', ({ requestId, encodedDataLength: bytes }) => {
      const address = addresses.get(requestId);
      if (address?.protocol === 'https:') {
        downloads.push({ address: address.pathname + address.search, bytes });
      }
    });
    // What does not arrive weighs nothing, and a broken page would pass as a light one.
    network.on('Network.loadingFailed', ({ requestId, errorText, canceled }) => {
      if (!canceled) {
        missing.push(`${errorText} ${addresses.get(requestId)?.pathname}`);
      }
    });
    network.on('Network.responseReceived', ({ response }) => {
      if (response.status >= 400) {
        missing.push(`${response.status} ${new URL(response.url).pathname}`);
      }
    });
    await network.send('Network.enable');
    await network.send('Network.emulateNetworkConditions', slow4G);

    await page.goto(path);
    await page.waitForLoadState('networkidle');
    const largest = await page.evaluate(
      () =>
        new Promise<{ at: number; address: string }>((resolve) => {
          new PerformanceObserver((list) => {
            const last = list.getEntries().at(-1) as LargestContentfulPaint;
            resolve({ at: Math.round(last.startTime), address: last.url });
          }).observe({ type: 'largest-contentful-paint', buffered: true });
        }),
    );
    expect(missing, `what ${path} asked for and did not get`).toEqual([]);
    return { downloads: downloads.sort((a, b) => b.bytes - a.bytes), largest };
  } finally {
    await browser.close();
  }
}

for (const [name, { path, photosLimit, shownLimit }] of Object.entries(pages)) {
  test(`${name} stays light, and its photo shows as soon as it did`, async ({ playwright }) => {
    // The first also warms the store, whose first page after a start is slower than any other: the middle one counts.
    const visits = [await visit(playwright, path), await visit(playwright, path), await visit(playwright, path)];
    const times = visits.map(({ largest }) => largest.at).sort((a, b) => a - b);
    const shown = times[1]!;

    const { downloads } = visits[1]!;
    const isPhoto = ({ address }: { address: string }) => address.startsWith('/photos/');
    const code = kilobytes(downloads.filter((each) => !isPhoto(each)));
    const photos = kilobytes(downloads.filter(isPhoto));
    const all = downloads.map((each) => `${String(kilobytes([each])).padStart(5)} KB  ${each.address}`).join('\n');
    // For the log, so a page that grows is seen before it is over.
    console.log(`${name}: ${code} KB and ${photos} KB of photos, the large one after ${times.join(', ')} ms`);

    // Soft, so the log of one run names everything that is over; check.ps1 shows the first line of the first alone, so
    // the numbers are in it.
    expect
      .soft(code, `${code} KB besides its photos, at most ${codeLimit}; all it downloaded:\n${all}\n`)
      .toBeLessThanOrEqual(codeLimit);
    expect
      .soft(photos, `${photos} KB of photos, at most ${photosLimit}; all it downloaded:\n${all}\n`)
      .toBeLessThanOrEqual(photosLimit);
    for (const { largest } of visits) {
      expect.soft(largest.address, 'the largest thing in view is a photo').toContain('/photos/');
    }
    expect
      .soft(shown, `the large photo after ${shown} ms on a slow 4G, at most ${shownLimit} (${times.join(', ')})`)
      .toBeLessThanOrEqual(shownLimit);
  });
}
