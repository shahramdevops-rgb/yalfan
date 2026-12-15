// Makes each app's icons from the workshop's logo (web/shared/brand/logo.png; ADR 0052): the browser
// tab's favicon.png, and the PNGs a phone installs the app with, named by both manifests. Run from
// web/ when the logo or the theme's page colour changes, then look at the pictures and commit them:
//   npm run icons
// Only the bag and its leaves are used: the wordmark and «FABRIC BAGS» under them cannot be read at
// an icon's size, and the phone writes the app's name under its icon anyway. They are lifted off the
// picture's paper and set on the theme's page colour (web/shared/src/theme.css), so an icon, the
// start-up screen behind it (the manifests' background_color) and the app's own page are one cream.
// Why committed and not made by the build: the PNGs are drawn by Chrome, which the proxy's image does
// not have; web/checks/manifests.test.ts fails when an icon's ground drifts from the theme.
// Uses the installed Chrome, as stack-browser.mjs does, so it downloads no browser.
// The function given to tab.evaluate runs in the page, where these exist.
/* global document, Image */
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from '@playwright/test';

const web = resolve(dirname(fileURLToPath(import.meta.url)), '..');

/** A colour of a theme, which must be written as hex, since the canvas and the manifests take it. */
function themeColour(theme, role) {
  const match = new RegExp(`--color-${role}:\\s*(#[0-9a-fA-F]{3,8})\\s*;`).exec(theme);
  if (!match) throw new Error(`theme.css has no hex --color-${role}`);
  return match[1];
}

const ground = themeColour(readFileSync(join(web, 'shared', 'src', 'theme.css'), 'utf8'), 'page');
const logo = `data:image/png;base64,${readFileSync(join(web, 'shared', 'brand', 'logo.png')).toString('base64')}`;

// Where the bag and its leaves are in the logo's picture (772 × 701, received 1405/09/19): measured by
// its dark pixels, the ring around the logo outside it and the wordmark, from y 452, below it.
const mark = { x: 190, y: 0, width: 500, height: 451 };

// Each picture: its file, its size, whether the ground is a rounded square on a clear corner (a tab,
// a launcher that shows the icon as it is) or fills the square (a launcher that cuts its own shape),
// and how much of the width the mark takes. Android may cut a maskable icon to the circle of 80% of
// its width, so its mark stays inside it; the iPhone rounds the corners only.
const pictures = [
  { file: 'favicon.png', size: 64, rounded: true, share: 0.86 },
  { file: 'icon-192.png', size: 192, rounded: true, share: 0.8 },
  { file: 'icon-512.png', size: 512, rounded: true, share: 0.8 },
  { file: 'icon-maskable-512.png', size: 512, rounded: false, share: 0.62 },
  { file: 'apple-touch-icon.png', size: 180, rounded: false, share: 0.74 },
];

/**
 * Runs in the page: lifts the mark off its paper and draws each picture, returned as PNG data URLs.
 * A pixel's opacity is how far its colour is from the paper's (the median of the crop's side edges,
 * which hold only paper), and its colour is what it would be without the paper showing through, so
 * the edges sit on the new ground with no halo of the old one.
 */
async function draw({ logo, mark, ground, pictures }) {
  const image = new Image();
  image.src = logo;
  await image.decode();
  const lifted = document.createElement('canvas');
  lifted.width = mark.width;
  lifted.height = mark.height;
  const context = lifted.getContext('2d');
  context.drawImage(image, mark.x, mark.y, mark.width, mark.height, 0, 0, mark.width, mark.height);
  const pixels = context.getImageData(0, 0, mark.width, mark.height);
  const data = pixels.data;

  const edge = [];
  for (let y = 0; y < mark.height; y++) {
    for (const x of [0, mark.width - 1]) edge.push((y * mark.width + x) * 4);
  }
  const paper = [0, 1, 2].map((channel) => {
    const values = edge.map((index) => data[index + channel]).sort((a, b) => a - b);
    return values[values.length >> 1];
  });

  const near = 22;
  const far = 110;
  let left = mark.width;
  let top = mark.height;
  let right = 0;
  let bottom = 0;
  for (let index = 0; index < data.length; index += 4) {
    const distance = Math.hypot(data[index] - paper[0], data[index + 1] - paper[1], data[index + 2] - paper[2]);
    const alpha = Math.min(1, Math.max(0, (distance - near) / (far - near)));
    for (let channel = 0; channel < 3; channel++) {
      const own = alpha > 0 ? (data[index + channel] - (1 - alpha) * paper[channel]) / alpha : 0;
      data[index + channel] = Math.min(255, Math.max(0, Math.round(own)));
    }
    data[index + 3] = Math.round(alpha * 255);
    // The mark's own box, for centring it: its solid pixels, not the paper's faint shadow.
    if (alpha > 0.5) {
      const x = (index / 4) % mark.width;
      const y = Math.floor(index / 4 / mark.width);
      left = Math.min(left, x);
      right = Math.max(right, x);
      top = Math.min(top, y);
      bottom = Math.max(bottom, y);
    }
  }
  context.putImageData(pixels, 0, 0);
  const width = right - left + 1;
  const height = bottom - top + 1;

  return pictures.map(({ size, rounded, share }) => {
    const canvas = document.createElement('canvas');
    canvas.width = size;
    canvas.height = size;
    const picture = canvas.getContext('2d');
    picture.fillStyle = ground;
    picture.beginPath();
    picture.roundRect(0, 0, size, size, rounded ? size / 4 : 0);
    picture.fill();
    picture.imageSmoothingQuality = 'high';
    const scale = (size * share) / Math.max(width, height);
    picture.drawImage(
      lifted,
      left,
      top,
      width,
      height,
      (size - width * scale) / 2,
      (size - height * scale) / 2,
      width * scale,
      height * scale,
    );
    return canvas.toDataURL('image/png');
  });
}

// The store (ADR 0061) installs nothing; it needs only its tab's icon and the one an iPhone keeps for a
// page added to its home screen, on its own cream (web/store/src/app/globals.css), named as Next.js
// finds them in its app folder.
const storeGround = themeColour(readFileSync(join(web, 'store', 'src', 'app', 'globals.css'), 'utf8'), 'canvas');
const storePictures = [
  { file: 'icon.png', size: 64, rounded: true, share: 0.86 },
  { file: 'apple-icon.png', size: 180, rounded: false, share: 0.74 },
];

/** Writes each drawn picture, a PNG data URL, to its file in a folder. */
function save(folder, list, drawn) {
  list.forEach((picture, index) => {
    writeFileSync(join(folder, picture.file), Buffer.from(drawn[index].slice(drawn[index].indexOf(',') + 1), 'base64'));
  });
  console.log(`${folder}: ${list.map((picture) => picture.file).join(', ')}`);
}

const browser = await chromium.launch({ channel: 'chrome' });
try {
  const tab = await browser.newPage();
  const drawn = await tab.evaluate(draw, { logo, mark, ground, pictures });
  for (const app of ['contractor', 'panel']) {
    save(join(web, app, 'public'), pictures, drawn);
  }
  const store = await tab.evaluate(draw, { logo, mark, ground: storeGround, pictures: storePictures });
  save(join(web, 'store', 'src', 'app'), storePictures, store);
} finally {
  await browser.close();
}
