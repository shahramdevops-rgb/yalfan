// Makes the store prototype's photos (store/img) from the developer's originals in
// artifacts/photos, which are not committed: each photo re-encoded as WebP (its metadata dropped),
// single bags cut out of the group photos, one photo widened to 4:5 by stretching its plain top
// and bottom rows. Drawn in the installed Chrome through the workspace's Playwright, so it needs
// no image library. Prints each file's size and average colour, the colour store.html shows until
// a photo arrives (its IMG table). Run from the repository root:
// node docs/design/prototypes/store-photos.mjs
import { createRequire } from 'node:module';
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const require = createRequire(join(here, '../../../web/package.json'));
const { chromium } = require('@playwright/test');

const src = join(here, '../../../artifacts/photos/photo_');
const out = join(here, 'store/img/');
mkdirSync(out, { recursive: true });

// name, source id, crop [x, y, w, h] (whole photo when absent), extend: rows stretched above and below
const specs = [
  ['tote-blossom-walk', '10095582289'],
  ['tote-blossom-hand', '10095583312'],
  ['tote-leopard-stairs', '10095911843'],
  ['tote-leopard-hand', '10096021230'],
  ['tote-kilim-scarf', '10096145300'],
  ['round-night-garden', '11985199659'],
  ['flap-paisley-hands', '12140707625'],
  ['flap-suede-trio', '12140708437'],
  ['flap-suede-spring', '12140708437', [40, 725, 440, 550]],
  ['flap-suede-carpet', '12140708437', [485, 770, 400, 500]],
  ['flap-linen-zoo', '12170277366', [160, 0, 1200, 1280], 110],
  ['flap-linen-trio', '12170277499', [26, 94, 1460, 1090]],
  ['flap-green-trio', '12316330260'],
  ['flap-green-tile', '12316330260', [30, 120, 544, 680]],
  ['flap-green-shamseh', '12316330260', [25, 800, 480, 480], 60],
  ['flap-green-girih', '12316330260', [555, 740, 400, 500]],
  ['flap-mustard-kilim', '12348348693'],
  ['backpack-garden', '12621321838'],
  ['backpack-blossom-front', '12661626992'],
  ['backpack-blossom-back', '12661627976'],
];

const browser = await chromium.launch({ channel: 'chrome' });
const page = await browser.newPage();
const manifest = {};
for (const [name, id, crop, extend = 0] of specs) {
  const url = 'data:image/jpeg;base64,' + readFileSync(`${src}${id}_y.jpg`).toString('base64');
  const r = await page.evaluate(
    async ({ u, crop, extend, q }) => {
      const img = new Image();
      img.src = u;
      await img.decode();
      const [x, y, w, h] = crop ?? [0, 0, img.naturalWidth, img.naturalHeight];
      const c = document.createElement('canvas');
      c.width = w;
      c.height = h + 2 * extend;
      const g = c.getContext('2d');
      g.imageSmoothingQuality = 'high';
      g.drawImage(img, x, y, w, h, 0, extend, w, h);
      if (extend) {
        g.drawImage(img, x, y, w, 1, 0, 0, w, extend);
        g.drawImage(img, x, y + h - 12, w, 1, 0, extend + h - 11, w, extend + 11);
      }
      const n = 24;
      const one = document.createElement('canvas');
      one.width = one.height = n;
      const o = one.getContext('2d');
      o.imageSmoothingQuality = 'high';
      o.drawImage(c, 0, 0, n, n);
      const px = o.getImageData(0, 0, n, n).data;
      let rr = 0, gg = 0, bb = 0;
      for (let i = 0; i < px.length; i += 4) { rr += px[i]; gg += px[i + 1]; bb += px[i + 2]; }
      [rr, gg, bb] = [rr, gg, bb].map((v) => Math.round(v / (n * n)));
      return {
        data: c.toDataURL('image/webp', q),
        w: c.width,
        h: c.height,
        avg: '#' + [rr, gg, bb].map((v) => v.toString(16).padStart(2, '0')).join(''),
      };
    },
    // The backpacks' dense prints make large files, so they are kept a little lighter.
    { u: url, crop, extend, q: name.startsWith('backpack') ? 0.7 : 0.82 },
  );
  const bytes = Buffer.from(r.data.split(',')[1], 'base64');
  writeFileSync(join(out, `${name}.webp`), bytes);
  manifest[name] = [r.w, r.h, r.avg];
  console.log(name.padEnd(24), `${r.w}x${r.h}`.padEnd(10), String(Math.round(bytes.length / 1024)).padStart(4), 'KB', r.avg);
}
console.log(JSON.stringify(manifest));
await browser.close();
