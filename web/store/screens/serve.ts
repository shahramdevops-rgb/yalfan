// What the store's screenshots look at (ADR 0063), started by playwright.config.ts after
// `npm run build`, inside the Playwright image, by Node itself (its own types stripped):
// - the store's own server, the one its image runs (.next/standalone, ADR 0062), twice from the one
//   build: one reading the stand-in API, one reading an API that is down, for the error page;
// - the stand-in API. The store reads the catalog from its own server, never from the browser, so
//   the way the panel's and the app's screenshots answer the API, in the browser (page.route), cannot
//   reach it; this answers the store's server as the real API's store door would (ADR 0060).
// The stand-in's door opens last, once both stores answer, and Playwright waits for it.
import { spawn, type ChildProcess } from 'node:child_process';
import { createServer, type Server } from 'node:http';
import { ports } from './ports.ts';
import { catalogs } from './sample.ts';

const catalogPath = /^\/store\/(fa|ar|en)\/catalog$/;

/** What the stand-in had no answer for; a test fails naming it (screens/open.ts). */
const unanswered: string[] = [];

const api = createServer((request, response) => {
  const path = new URL(request.url ?? '/', 'http://stand-in').pathname;
  const catalog = request.method === 'GET' ? catalogPath.exec(path) : null;
  if (catalog) {
    const locale = catalog[1] as keyof typeof catalogs;
    response.writeHead(200, { 'Content-Type': 'application/json', 'Cache-Control': 'public, max-age=60' });
    response.end(JSON.stringify(catalogs[locale]));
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
 * An API that is down: the store fails on any answer but the catalog as it does on none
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

function listen(server: Server, port: number) {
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
  await listen(api, ports.api);
} catch (error) {
  console.error(error);
  stop(1);
}
