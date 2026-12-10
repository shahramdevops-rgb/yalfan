import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { inflateSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';

// Each app installs on a phone from its manifest (ADR 0052). What Chrome needs to offer it: a name,
// a 192 and a 512 pixel icon, the start page and a display of its own; a launcher that cuts its own
// shape takes the maskable icon, the iPhone its apple-touch-icon. Nothing in the browser says when a
// file is missing or the size is wrong; the phone just installs a blank icon or none. The colours
// are the theme's, since a manifest cannot name a role: web/scripts/icons.mjs draws the icons from
// the logo on its page colour, and this test fails when either drifts from web/shared/src/theme.css.

const web = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const theme = readFileSync(join(web, 'shared', 'src', 'theme.css'), 'utf8');

function themeColour(role: string): string {
  const value = new RegExp(`--color-${role}:\\s*([^;\\s]+)\\s*;`).exec(theme)?.[1];
  if (!value) throw new Error(`theme.css has no --color-${role}`);
  return value;
}

interface Icon {
  src: string;
  sizes: string;
  type: string;
  purpose?: string;
}

interface Manifest {
  id: string;
  name: string;
  short_name: string;
  lang: string;
  dir: string;
  start_url: string;
  scope: string;
  display: string;
  theme_color: string;
  background_color: string;
  icons: Icon[];
  prefer_related_applications?: boolean;
}

/** A PNG's width and height, from its IHDR chunk, which always comes first. */
function pngSize(file: string): { width: number; height: number } {
  const bytes = readFileSync(file);
  expect(bytes.subarray(0, 8).toString('hex'), `${file} is not a PNG`).toBe('89504e470d0a1a0a');
  expect(bytes.subarray(12, 16).toString('ascii')).toBe('IHDR');
  return { width: bytes.readUInt32BE(16), height: bytes.readUInt32BE(20) };
}

/**
 * A PNG's top-left pixel as #rrggbb. A row's first pixel is stored as it is whatever the row's
 * filter, since the filters add what lies to its left and above, and the first row's first pixel has
 * neither; so only the first row is unpacked, not the picture.
 */
function pngCorner(file: string): string {
  const bytes = readFileSync(file);
  expect(bytes[24], `${file} is not 8 bits a channel`).toBe(8);
  const channels = { 2: 3, 6: 4 }[bytes[25] ?? 0];
  expect(channels, `${file} is neither RGB nor RGBA`).toBeDefined();
  const data: Buffer[] = [];
  for (let offset = 8; offset < bytes.length;) {
    const length = bytes.readUInt32BE(offset);
    if (bytes.subarray(offset + 4, offset + 8).toString('ascii') === 'IDAT') {
      data.push(bytes.subarray(offset + 8, offset + 8 + length));
    }
    offset += length + 12;
  }
  const pixel = inflateSync(Buffer.concat(data)).subarray(1, 1 + (channels ?? 3));
  if (channels === 4) expect(pixel[3], `${file}'s corner is not opaque`).toBe(255);
  return `#${[...pixel.subarray(0, 3)].map((value) => value.toString(16).padStart(2, '0')).join('')}`;
}

/** A theme's hex colour written in full: #fff as #ffffff. */
function fullHex(colour: string): string {
  return colour.length === 4 ? `#${[...colour.slice(1)].map((digit) => digit + digit).join('')}` : colour.toLowerCase();
}

/** The API's prefixes: a path under either is forwarded to the API by its door, never served. */
const apiPrefixes = ['/panel/', '/app/'];

const apps = [
  { name: 'panel', title: 'پنل یلفان' },
  { name: 'contractor', title: 'یلفان' },
];

describe.each(apps)('the $name app installs', ({ name, title }) => {
  const publicDir = join(web, name, 'public');
  const manifest = JSON.parse(readFileSync(join(publicDir, 'manifest.webmanifest'), 'utf8')) as Manifest;
  const html = readFileSync(join(web, name, 'index.html'), 'utf8');

  it('as a Persian app of its own, opened at its home', () => {
    expect(manifest.name).toBe(title);
    expect(manifest.short_name).toBe(title);
    expect(manifest.lang).toBe('fa');
    expect(manifest.dir).toBe('rtl');
    expect(manifest.id).toBe('/');
    expect(manifest.start_url).toBe('/');
    expect(manifest.scope).toBe('/');
    expect(manifest.display).toBe('standalone');
    expect(manifest.prefer_related_applications).toBeUndefined();
  });

  it("in the theme's colours: the header's above the page, the page's behind the splash", () => {
    expect(manifest.theme_color).toBe(themeColour('surface'));
    expect(manifest.background_color).toBe(themeColour('page'));
    expect(html).toContain(`<meta name="theme-color" content="${manifest.theme_color}" />`);
  });

  it('named by its page, with the tab its icon and the iPhone its icon and name', () => {
    expect(html).toContain('<link rel="icon" type="image/png" href="/favicon.png" />');
    expect(pngSize(join(publicDir, 'favicon.png'))).toEqual({ width: 64, height: 64 });
    expect(html).toContain('<link rel="manifest" href="/manifest.webmanifest" />');
    expect(html).toContain('<link rel="apple-touch-icon" href="/apple-touch-icon.png" />');
    expect(html).toContain(`<meta name="apple-mobile-web-app-title" content="${title}" />`);
    expect(pngSize(join(publicDir, 'apple-touch-icon.png'))).toEqual({ width: 180, height: 180 });
  });

  it('with a 192 and a 512 pixel icon, and a maskable one, each the size it says', () => {
    const plain = manifest.icons.filter((icon) => (icon.purpose ?? 'any').split(' ').includes('any'));
    const maskable = manifest.icons.filter((icon) => icon.purpose?.split(' ').includes('maskable'));
    expect(plain.map((icon) => icon.sizes).sort()).toEqual(['192x192', '512x512']);
    expect(maskable.map((icon) => icon.sizes)).toEqual(['512x512']);
    for (const icon of manifest.icons) {
      expect(icon.type).toBe('image/png');
      const file = join(publicDir, icon.src);
      expect(existsSync(file), `${icon.src} is missing`).toBe(true);
      const { width, height } = pngSize(file);
      expect(`${width}x${height}`, icon.src).toBe(icon.sizes);
    }
  });

  it("with no file under the API's prefixes, which its door forwards to the API", () => {
    const paths = [manifest.id, manifest.start_url, manifest.scope, ...manifest.icons.map((icon) => icon.src)];
    for (const path of [...paths, ...readdirSync(publicDir).map((file) => `/${file}`)]) {
      expect(path.startsWith('/'), path).toBe(true);
      for (const prefix of apiPrefixes) expect(path.startsWith(prefix), path).toBe(false);
    }
  });

  it("with icons on the theme's page colour, as the start-up screen behind them", () => {
    // The icons that fill their square: the maskable one and the iPhone's. The others are rounded
    // squares on a clear corner, drawn on the same ground by the same run of icons.mjs.
    for (const file of ['icon-maskable-512.png', 'apple-touch-icon.png']) {
      expect(pngCorner(join(publicDir, file)), file).toBe(fullHex(themeColour('page')));
    }
    expect(fullHex(manifest.background_color)).toBe(fullHex(themeColour('page')));
  });
});
