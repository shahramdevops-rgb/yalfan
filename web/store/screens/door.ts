import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync } from 'node:fs';
import { request as ask } from 'node:http';
import { createSecureServer } from 'node:http2';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { createZstdCompress } from 'node:zlib';

// The way a visitor reaches the store, for the speed's tests (screens/speed.spec.ts, ADR 0089): what Caddy does
// in front of it on the server (deploy/proxy/Caddyfile), HTTPS with HTTP/2 and zstd. Without it the store sends
// its pages whole (`compress: false` in next.config.ts) and a browser opens six connections, so a page would weigh
// three times what it does and its photo wait behind its scripts for a free one.

/** What Caddy compresses of the store's; a photo is compressed already. */
const compressed = /^(text\/|application\/(javascript|json|manifest\+json))/;

/** A key and a certificate for this run alone, made by the image's openssl and gone with its container. */
function ownCertificate() {
  const folder = mkdtempSync(join(tmpdir(), 'door-'));
  const [key, cert] = [join(folder, 'key.pem'), join(folder, 'cert.pem')];
  execFileSync(
    'openssl',
    // prettier-ignore
    ['req', '-x509', '-newkey', 'ec', '-pkeyopt', 'ec_paramgen_curve:prime256v1', '-nodes', '-days', '2', '-subj', '/CN=127.0.0.1', '-keyout', key, '-out', cert],
    { stdio: 'ignore' },
  );
  return { key: readFileSync(key), cert: readFileSync(cert) };
}

/** The door in front of the store that listens at `storePort`. */
export function doorOf(storePort: number) {
  return createSecureServer(ownCertificate(), (request, response) => {
    // HTTP/2's own headers (`:path`) are not HTTP/1.1's.
    const headers = Object.fromEntries(Object.entries(request.headers).filter(([name]) => !name.startsWith(':')));
    const asked = ask(
      { host: '127.0.0.1', port: storePort, method: request.method, path: request.url, headers },
      (answer) => {
        const kept = { ...answer.headers };
        // HTTP/1.1's own, which HTTP/2 refuses.
        for (const name of ['connection', 'keep-alive', 'transfer-encoding']) {
          delete kept[name];
        }
        const packs =
          compressed.test(answer.headers['content-type'] ?? '') &&
          String(request.headers['accept-encoding']).includes('zstd');
        if (packs) {
          delete kept['content-length'];
          kept['content-encoding'] = 'zstd';
        }
        response.writeHead(answer.statusCode ?? 502, kept);
        if (packs) {
          answer.pipe(createZstdCompress()).pipe(response);
        } else {
          answer.pipe(response);
        }
      },
    );
    asked.on('error', (error) => {
      // The browser then counts it as not arrived, and the test names it.
      console.error(`The store did not answer ${request.url}: ${error.message}`);
      response.destroy();
    });
    request.pipe(asked);
  });
}
