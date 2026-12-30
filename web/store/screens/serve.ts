// What the store's screenshots look at (ADR 0063), started by playwright.config.ts after
// `npm run build`, inside the Playwright image, by Node itself (its own types stripped):
// - the store's own server, the one its image runs (.next/standalone, ADR 0062), twice from the one
//   build: one reading the stand-in API, one reading an API that is down, for the error page;
// - the stand-in API. The store reads the catalog, and a customer's login (screens/customers.ts), from its own server, never from the browser, so
//   the way the panel's and the app's screenshots answer the API, in the browser (page.route), cannot
//   reach it; this answers the store's server as the real API's store door would (ADR 0060), and the
//   bags' photos, which the store's server forwards to it (ADR 0068), as drawings;
// - the door in front of the first store (screens/door.ts), for the speed's tests (ADR 0089).
// The stand-in's door opens last, once both stores answer, and Playwright waits for it.
import { spawn, type ChildProcess } from 'node:child_process';
import { createServer, type Server } from 'node:http';
import { json } from 'node:stream/consumers';
import { customerAnswer } from './customers.ts';
import { doorOf } from './door.ts';
import { drawingOf } from './drawings.ts';
import { change, changed, type Change } from './orders.ts';
import { ports } from './ports.ts';
import { bagOf, catalogs, drawingFor } from './sample.ts';

const catalogPath = /^\/store\/(fa|ar|en)\/catalog$/;
const bagPath = /^\/store\/(fa|ar|en)\/bags\/(\d+)$/;
/** A bag's photo, which the store's server forwards here (src/proxy.ts, ADR 0068). */
const photoPath = /^\/photos\/([0-9a-f-]{36})\/(\d+)\.(?:avif|jpg)$/;

/** What the stand-in had no answer for; a test fails naming it (screens/open.ts). */
const unanswered: string[] = [];

const api = createServer((request, response) => {
  const path = new URL(request.url ?? '/', 'http://stand-in').pathname;
  if (path.startsWith('/customer/')) {
    void customerAnswer(request, path).then(({ status, body }) => {
      response.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
      response.end(body && JSON.stringify(body));
    });
    return;
  }
  const [, locale, number] = (request.method === 'GET' && (catalogPath.exec(path) ?? bagPath.exec(path))) || [];
  if (locale) {
    const language = locale as keyof typeof catalogs;
    // A bag the stand-in has not is an address it has no answer for: the store asks only for those its
    // catalog has (ADR 0066), so asking for another is a mistake the tests should name.
    const answer = number === undefined ? catalogs[language] : changed(bagOf(language, Number(number)));
    if (answer) {
      response.writeHead(200, { 'Content-Type': 'application/json', 'Cache-Control': 'public, max-age=60' });
      response.end(JSON.stringify(answer));
      return;
    }
  }
  // A sample photo, drawn, at whatever width and format is asked (screens/drawings.ts); kept as the
  // API's are. One no pattern has is asked by mistake.
  const [, photoId, width] = (request.method === 'GET' && photoPath.exec(path)) || [];
  const drawing = photoId === undefined ? undefined : drawingFor(photoId);
  if (drawing) {
    response.writeHead(200, {
      'Content-Type': 'image/svg+xml',
      'Cache-Control': 'public, max-age=31536000, immutable',
    });
    response.end(drawingOf(drawing, Number(width)));
    return;
  }
  // A test changes a bag's price or stock under an open page (screens/order.spec.ts).
  if (request.method === 'POST' && path === '/change') {
    void json(request).then((made) => {
      change(made as Change);
      response.writeHead(204).end();
    });
    return;
  }
  if (request.method === 'GET' && path === '/ready') {
    response.end('ready');
    return;
  }
  if (request.method === 'GET' && path === '/unanswered') {
    response.writeHead(200, { 'Content-Type': 'application/json' });
    response.end(JSON.stringify(unanswered));
    return;
  }
  unanswered.push(`${request.method} ${request.url}`);
  console.error(`The stand-in API has no answer for ${request.method} ${request.url}.`);
  response.writeHead(500, { 'Content-Type': 'application/json' });
  response.end(JSON.stringify({ code: 'screens.unanswered' }));
});

/**
 * An API that is down: the store fails on an answer of its failing as it does on none
 * (src/catalog/catalog.ts), and an answer comes at once where an address with no server could wait.
 */
const apiDown = createServer((_request, response) => {
  response.writeHead(503);
  response.end();
});

const stores: ChildProcess[] = [];

/**
 * The built store on a port of its own, reading the API at `apiPort`. The store whose API is down
 * says so in its log on every page, by design, so only the other's log is kept: a line there is
 * something to read.
 */
function startStore(port: number, apiPort: number, keepLog: boolean) {
  const store = spawn(process.execPath, ['.next/standalone/store/server.js'], {
    env: {
      ...process.env,
      PORT: String(port),
      HOSTNAME: '127.0.0.1',
      YALFAN_API_URL: `http://127.0.0.1:${apiPort}`,
    },
    stdio: ['ignore', 'ignore', keepLog ? 'inherit' : 'ignore'],
  });
  store.on('exit', (code) => {
    console.error(`The store on port ${port} stopped (${code}).`);
    stop(1);
  });
  stores.push(store);
}

async function answers(port: number) {
  const deadline = Date.now() + 60_000;
  while (Date.now() < deadline) {
    try {
      if ((await fetch(`http://127.0.0.1:${port}/health`)).ok) {
        return;
      }
    } catch {
      // Not listening yet.
    }
    await new Promise((resolve) => setTimeout(resolve, 100));
  }
  throw new Error(`The store on port ${port} did not answer within a minute.`);
}

function listen(server: Server | ReturnType<typeof doorOf>, port: number) {
  return new Promise<void>((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '127.0.0.1', resolve);
  });
}

function stop(code: number) {
  for (const store of stores) {
    store.removeAllListeners('exit');
    store.kill();
  }
  process.exit(code);
}

process.on('SIGTERM', () => stop(0));
process.on('SIGINT', () => stop(0));

startStore(ports.store, ports.api, true);
startStore(ports.storeApiDown, ports.apiDown, false);
try {
  await Promise.all([answers(ports.store), answers(ports.storeApiDown)]);
  await listen(apiDown, ports.apiDown);
  await listen(doorOf(ports.store), ports.door);
  await listen(api, ports.api);
} catch (error) {
  console.error(error);
  stop(1);
}
