// Makes the photos of the store's second look (store-look.html, task 11.0c) in store/img, not
// committed: each bag alone and its cloth from close up, cut from the workshop's own photos, the
// developer's (artifacts/photos) and the workshop's Instagram page (artifacts/instagram, both not
// committed). Where a photo shows a child, only the bag is cut out. Drawn in the installed Chrome,
// which drops each photo's metadata. Run from the repository root:
// node docs/design/prototypes/store-look-photos.mjs
import { createRequire } from 'node:module';
import { existsSync, mkdirSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const require = createRequire(join(here, '../../../web/package.json'));
const { chromium } = require('@playwright/test');
const root = join(here, '../../../artifacts');
const out = join(here, 'store/img');
mkdirSync(out, { recursive: true });

const own = (id) => join(root, `photos/photo_${id}_y.jpg`);
// The page's photos are in one folder named after it.
const folder = join(root, 'instagram', readdirSync(join(root, 'instagram'))[0]);
const page_ = (name) => join(folder, name);
const trio = page_('2024-06-30_09-21-41_UTC.webp');
const seated = page_('2024-06-18_10-08-55_UTC.webp');
const purple = page_('2024-07-02_08-17-10_UTC.webp');
const pair = page_('2024-07-14_09-24-32_UTC.webp');
const two = page_('2024-07-19_17-05-17_UTC.webp');
const totes = page_('2024-12-16_08-32-48_UTC_2.jpg');
const suede = own('12140708437');
const clip = page_('2024-08-04_13-16-20_UTC.mp4');
const sewing = page_('2024-06-06_09-28-00_UTC.mp4');
const round = page_('2024-06-10_10-11-40_UTC.mp4');

// name: [bag's file, crop [x, y, w, h], cloth's file, crop]; a video's file is followed by the
// moment taken from it, in parts of its length.
const bags = {
  sunflower: [page_('2024-07-17_10-41-38_UTC.webp'), [250, 900, 700, 860], page_('2024-07-17_10-41-38_UTC.webp'), [380, 1150, 480, 540]],
  panda: [page_('2024-07-22_11-03-22_UTC.webp'), [460, 500, 640, 800], page_('2024-07-22_11-03-22_UTC.webp'), [600, 780, 380, 420]],
  meadow: [two, [540, 700, 860, 1075], two, [660, 1180, 520, 460]],
  quilt: [two, [0, 130, 920, 980], two, [260, 460, 420, 420]],
  autumn: [pair, [30, 40, 710, 888], pair, [230, 330, 400, 380]],
  ditsy: [pair, [735, 40, 690, 862], pair, [810, 330, 400, 380]],
  kilim: [own('12348348693'), [80, 0, 1024, 1280], own('12348348693'), [420, 780, 490, 340]],
  tile: [trio, [40, 150, 810, 1012], trio, [350, 790, 440, 310]],
  girih: [clip, [0, 240, 720, 860], clip, [120, 420, 380, 430], 0.94, 0.94],
  shamseh: [trio, [30, 1170, 760, 600], trio, [290, 1330, 240, 180]],
  magnolia: [purple, [90, 220, 655, 819], purple, [390, 730, 230, 200]],
  gabbeh: [purple, [700, 10, 690, 862], purple, [800, 530, 390, 240]],
  crimson: [totes, [40, 190, 712, 890], totes, [200, 740, 500, 240]],
  rose: [totes, [745, 190, 695, 869], totes, [800, 740, 470, 240]],
  tribal: [page_('2024-08-28_12-09-59_UTC_2.jpg'), [180, 0, 820, 900], page_('2024-08-28_12-09-59_UTC_2.jpg'), [400, 600, 300, 230]],
  mosaic: [seated, [680, 700, 560, 560], seated, [815, 935, 300, 180]],
  velvet: [seated, [110, 1360, 500, 420], seated, [250, 1465, 260, 180]],
  confetti: [seated, [530, 1220, 520, 540], seated, [680, 1390, 210, 210]],
  paisley: [own('12140707625'), null, own('12140707625'), [250, 700, 330, 260]],
  carpet: [suede, [485, 770, 400, 500], suede, [520, 850, 240, 350]],
  spring: [suede, [40, 725, 440, 550], suede, [120, 770, 300, 220]],
  zoo: [page_('2024-06-23_09-26-46_UTC_1.webp'), [110, 60, 1230, 1090], page_('2024-06-23_09-26-46_UTC_1.webp'), [470, 420, 420, 360]],
  night: [own('11985199659'), [130, 300, 760, 950], own('11985199659'), [330, 880, 300, 260]],
  leopard: [own('10096021230'), [560, 90, 950, 1130], own('10096021230'), [880, 780, 480, 240]],
  blossom: [own('12661626992'), null, own('12661626992'), [330, 380, 420, 560]],
  garden: [own('12621321838'), null, own('12621321838'), [320, 640, 440, 460]],
  dawn: [own('10095583312'), [230, 200, 860, 1000], own('10095583312'), [420, 830, 460, 220]],
  stripes: [round, [60, 230, 640, 640], round, [220, 330, 330, 330], 0.94, 0.45],
};
// The rest: people carrying the bags, the bags' other photos, and the work itself.
const scenes = {
  'scene-stairs': [own('10095911843'), null],
  'scene-seated': [seated, [380, 60, 1060, 1400]],
  // The three groups, each a photo of two bags as the workshop took it.
  'group-shoulder': [purple, null],
  'group-hand': [totes, null],
  'group-backpack': [pair, null],
  // A bag's other photos, for its page: its strap, and its back.
  'more-kilim-strap': [own('12348348693'), [400, 40, 600, 600]],
  'more-blossom-back': [own('12661627976'), null],
  'work-cut': [clip, [0, 150, 720, 960], 0.44],
  'work-sew': [sewing, [0, 0, 720, 980], 0.94],
  'work-done': [clip, [0, 240, 720, 860], 0.94],
};

const jobs = [];
for (const [name, [file, crop, cloth, clothCrop, at, clothAt]] of Object.entries(bags)) {
  jobs.push([`bag-${name}`, file, crop, at, 900], [`cloth-${name}`, cloth, clothCrop, clothAt, 640]);
}
for (const [name, [file, crop, at]] of Object.entries(scenes)) jobs.push([name, file, crop, at, 1300]);
for (const [, file] of jobs) if (!existsSync(file)) throw new Error(`missing: ${file}`);

const browser = await chromium.launch({ channel: 'chrome', args: ['--allow-file-access-from-files'] });
const page = await browser.newPage();
await page.goto(pathToFileURL(join(here, 'store-look-photos.mjs')).href);
const averages = {};
let total = 0;
for (const [name, file, crop, at, most] of jobs) {
  const r = await page.evaluate(
    async ({ u, crop, at, most }) => {
      let src, sw, sh;
      if (at === undefined) {
        src = new Image();
        src.src = u;
        await src.decode();
        [sw, sh] = [src.naturalWidth, src.naturalHeight];
      } else {
        src = document.createElement('video');
        src.muted = true;
        src.preload = 'auto';
        src.src = u;
        await new Promise((done) => (src.onloadeddata = done));
        src.currentTime = src.duration * at;
        await new Promise((done) => (src.onseeked = done));
        [sw, sh] = [src.videoWidth, src.videoHeight];
      }
      const [x, y, w, h] = crop ?? [0, 0, sw, sh];
      const [cw, ch] = [Math.min(w, sw - x), Math.min(h, sh - y)];
      const k = Math.min(1, most / cw);
      const c = document.createElement('canvas');
      c.width = Math.round(cw * k);
      c.height = Math.round(ch * k);
      const g = c.getContext('2d');
      g.imageSmoothingQuality = 'high';
      g.drawImage(src, x, y, cw, ch, 0, 0, c.width, c.height);
      const n = 24;
      const one = document.createElement('canvas');
      one.width = one.height = n;
      const o = one.getContext('2d');
      o.imageSmoothingQuality = 'high';
      o.drawImage(c, 0, 0, n, n);
      const all = o.getImageData(0, 0, n, n).data;
      const px = [0, 1, 2].map((k) => {
        let sum = 0;
        for (let i = k; i < all.length; i += 4) sum += all[i];
        return Math.round(sum / (n * n));
      });
      return { data: c.toDataURL('image/webp', 0.8), avg: '#' + px.map((v) => v.toString(16).padStart(2, '0')).join('') };
    },
    { u: pathToFileURL(file).href, crop, at, most },
  );
  const bytes = Buffer.from(r.data.split(',')[1], 'base64');
  total += bytes.length;
  writeFileSync(join(out, `${name}.webp`), bytes);
  averages[name] = r.avg;
}
await browser.close();
console.log(`${jobs.length} photos, ${(total / 1048576).toFixed(1)} MB`);
console.log(JSON.stringify(averages));
