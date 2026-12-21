// Puts a store prototype (its page, photos and fonts) into one file that opens offline on a
// phone, for sending in a messenger, not committed. Run from the repository root:
// node docs/design/prototypes/store-bundle.mjs        store.html, to artifacts/store-prototype.html
// node docs/design/prototypes/store-bundle.mjs look   store-look.html, to artifacts/store-look.html
import { readFileSync, writeFileSync, mkdirSync, readdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const look = process.argv[2] === 'look';
const out = join(here, '../../../artifacts', look ? 'store-look.html' : 'store-prototype.html');
const data = (path, type) => `data:${type};base64,${readFileSync(join(here, path)).toString('base64')}`;

let html = readFileSync(join(here, look ? 'store-look.html' : 'store.html'), 'utf8');
html = html.replace(/url\((store\/fonts\/[\w-]+\.woff2)\)/g, (_, p) => `url(${data(p, 'font/woff2')})`);
const photos = Object.fromEntries(
  readdirSync(join(here, 'store/img'))
    // Each page's own photos: the second look's names start with one of these (store-look-photos.mjs).
    .filter((f) => f.endsWith('.webp') && look === /^(bag|cloth|more|scene|group|work)-/.test(f))
    .map((f) => [f.replace(/\.webp$/, ''), data(`store/img/${f}`, 'image/webp')]),
);
const from = 'const SRC = (name) => `store/img/${name}.webp`;';
if (!html.includes(from)) throw new Error('store.html no longer names its photos the way this script expects');
html = html.replace(from, () => `const PHOTOS = ${JSON.stringify(photos)};\nconst SRC = (name) => PHOTOS[name];`);
if (/store\/(img|fonts)\//.test(html.replace(/<!--[\s\S]*?-->/g, ''))) throw new Error('a photo or font was left outside the file');

mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, html);
console.log(`${out} (${(Buffer.byteLength(html) / 1048576).toFixed(1)} MB)`);
