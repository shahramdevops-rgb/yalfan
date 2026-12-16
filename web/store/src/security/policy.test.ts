import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { contentSecurityPolicy, newNonce } from './policy';

/** A policy as its directives, by name: `script-src 'self'` becomes script-src → 'self'. */
function directives(policy: string): Map<string, string> {
  return new Map(
    policy
      .split(';')
      .map((directive) => directive.trim())
      .filter(Boolean)
      .map((directive) => {
        const [name = '', ...sources] = directive.split(/\s+/);
        return [name, sources.join(' ')];
      }),
  );
}

// The panel's and the app's policy, as the proxy sets it (ADR 0008): written once there, in its
// `policy` snippet.
const caddyfile = readFileSync(new URL('../../../../deploy/proxy/Caddyfile', import.meta.url), 'utf8');
const panelPolicy = /\{args\[0\]\}Content-Security-Policy "([^"]+)"/.exec(caddyfile)?.[1] ?? '';

describe("the store's Content-Security-Policy", () => {
  it('found the panel’s in the Caddyfile', () => {
    expect(directives(panelPolicy).get('script-src')).toBe("'self'");
  });

  it('is the panel’s, with its scripts allowed by the nonce as well (ADR 0062)', () => {
    const store = directives(contentSecurityPolicy('bm9uY2U=', false));
    const panel = directives(panelPolicy);
    expect(store.get('script-src')).toBe("'self' 'nonce-bm9uY2U='");
    store.delete('script-src');
    panel.delete('script-src');
    expect(store).toEqual(panel);
  });

  it('allows no inline script without the nonce, and no eval outside development', () => {
    const production = contentSecurityPolicy('bm9uY2U=', false);
    expect(production).not.toContain('unsafe-inline');
    expect(production).not.toContain('unsafe-eval');
    expect(production).not.toContain('strict-dynamic');
    expect(directives(contentSecurityPolicy('bm9uY2U=', true)).get('script-src')).toBe(
      "'self' 'nonce-bm9uY2U=' 'unsafe-eval'",
    );
  });
});

describe('a nonce', () => {
  it('is 128 random bits in base64, new each time', () => {
    const nonces = new Set(Array.from({ length: 100 }, newNonce));
    expect(nonces.size).toBe(100);
    for (const nonce of nonces) {
      expect(nonce).toMatch(/^[A-Za-z0-9+/]{22}==$/);
    }
  });
});
