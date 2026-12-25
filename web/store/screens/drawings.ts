// The sample bags' photos (ADR 0068), drawn here and answered by the stand-in API (screens/serve.ts) at
// every width and in both formats as SVG: the screenshots look at how a page lays out a photo, which a
// drawing shows as well as a photo, and the files the API really makes are checked by its own tests and
// the stack's (ADR 0067). Drawings and never the workshop's photos, which show people (as the panel's
// sample, ADR 0067), in a public repository.

/** What a drawing shows: the bag's shape, its cloth, its colour and which of its photos it is. */
export interface Drawing {
  shape: 'tote' | 'shoulder' | 'backpack';
  cloth: 'linen' | 'suede' | 'kilim';
  colour: 'grey' | 'cream' | 'rust' | 'navy' | 'brown' | 'green' | 'mustard';
  /** The first is the bag whole on a pale ground, the second closer on a warmer one, the third on another. */
  place: number;
}

/**
 * A photo the workshop took itself for the first page (ADR 0087), on its side as a camera takes one: two bags on
 * a warm ground, edge to edge, so a picture shows what a frame cuts off.
 */
export interface WorkshopDrawing {
  bags: readonly [Omit<Drawing, 'place'>, Omit<Drawing, 'place'>];
}

const colours: Record<Drawing['colour'], { base: string; deep: string }> = {
  grey: { base: '#8d8f8a', deep: '#5f615c' },
  cream: { base: '#e3d7bf', deep: '#b9a989' },
  rust: { base: '#a5512f', deep: '#73351d' },
  navy: { base: '#33405e', deep: '#1f2840' },
  brown: { base: '#6b4a33', deep: '#46301f' },
  green: { base: '#56693f', deep: '#364428' },
  mustard: { base: '#c39a3a', deep: '#8c6c22' },
};

const grounds = ['#f1eee8', '#e9e1d4', '#dde2da'];

/** The cloth as an SVG pattern in the bag's colour: a weave, a plain nap, or a kilim's diamonds. */
function clothPattern({ cloth, colour }: Omit<Drawing, 'place'>): string {
  const { base, deep } = colours[colour];
  switch (cloth) {
    case 'linen':
      return `<pattern id="cloth" width="6" height="6" patternUnits="userSpaceOnUse"><rect width="6" height="6" fill="${base}"/><path d="M0 3h6M3 0v6" stroke="${deep}" stroke-opacity="0.35" stroke-width="0.8"/></pattern>`;
    case 'suede':
      return `<radialGradient id="cloth" cx="45%" cy="40%" r="75%"><stop offset="0" stop-color="${base}"/><stop offset="1" stop-color="${deep}"/></radialGradient>`;
    case 'kilim':
      return `<pattern id="cloth" width="40" height="40" patternUnits="userSpaceOnUse"><rect width="40" height="40" fill="${base}"/><path d="M20 2 38 20 20 38 2 20Z" fill="#efe4cf"/><path d="M20 9 31 20 20 31 9 20Z" fill="${deep}"/><path d="M20 15 25 20 20 25 15 20Z" fill="#c9a24a"/><path d="M0 0h40M0 40h40" stroke="#2b2a26" stroke-width="2"/></pattern>`;
  }
}

/** The bag's outline and its parts, drawn in a 400 by 500 frame, the cloth filling the body. */
function bag({ shape, colour }: Omit<Drawing, 'place'>): string {
  const strap = colours[colour].deep;
  const plain = '#3d3a33';
  switch (shape) {
    case 'tote':
      return `<path d="M150 190c0-70 100-70 100 0" fill="none" stroke="${plain}" stroke-width="10"/><path d="M120 200c0-95 160-95 160 0" fill="none" stroke="${plain}" stroke-width="10"/><path d="M95 190h210l20 220H75Z" fill="url(#cloth)"/><path d="M95 190h210v38H95Z" fill="${plain}"/><rect x="186" y="245" width="28" height="14" rx="2" fill="#efe4cf" stroke="#b09a62"/>`;
    case 'shoulder':
      return `<path d="M115 230C120 80 280 80 285 230" fill="none" stroke="${strap}" stroke-width="9"/><rect x="95" y="215" width="210" height="190" rx="22" fill="url(#cloth)"/><path d="M95 237a22 22 0 0 1 22-22h166a22 22 0 0 1 22 22v78H95Z" fill="${plain}" fill-opacity="0.9"/><rect x="186" y="300" width="28" height="14" rx="2" fill="#efe4cf" stroke="#b09a62"/>`;
    case 'backpack':
      return `<path d="M175 120c0-30 50-30 50 0" fill="none" stroke="${plain}" stroke-width="9"/><path d="M110 200c0-90 180-90 180 0v210a20 20 0 0 1-20 20H130a20 20 0 0 1-20-20Z" fill="url(#cloth)"/><rect x="140" y="300" width="120" height="100" rx="16" fill="${plain}" fill-opacity="0.85"/><rect x="186" y="320" width="28" height="14" rx="2" fill="#efe4cf" stroke="#b09a62"/>`;
  }
}

/** Where the bag stands in each photo: whole, closer, then whole again on another ground. */
const framings = ['', '<g transform="translate(-130 -170) scale(1.6)">', ''];

/** The workshop's photo as an SVG of 3:2, each bag in a frame of its own, as their cloths have one name. */
function workshopDrawing({ bags }: WorkshopDrawing): string {
  const framed = bags.map(
    (each, index) =>
      `<svg x="${index * 300}" y="0" width="300" height="400" viewBox="40 60 320 400"><defs>${clothPattern(each).replace('id="cloth"', `id="cloth-${index}"`)}</defs>${bag(each).replace('url(#cloth)', `url(#cloth-${index})`)}</svg>`,
  );
  return [
    `<svg xmlns="http://www.w3.org/2000/svg" width="600" height="400" viewBox="0 0 600 400">`,
    `<rect width="600" height="400" fill="#d9c7ab"/><rect y="330" width="600" height="70" fill="#b99f7a"/>`,
    ...framed,
    `</svg>`,
  ].join('');
}

/**
 * What a photo of the workshop's weighs in AVIF at each width, in bytes: the mean of the fourteen the developer had
 * on 1405/10/04, as the API makes them (ADR 0067). Between two widths, the wider one's.
 */
const weights = [
  [360, 9_400],
  [540, 17_400],
  [720, 26_800],
  [1080, 39_300],
  [1440, 58_000],
  [Infinity, 69_100],
] as const;

/**
 * The drawing as an SVG of the photos' 4:5, or of the workshop's own 3:2, as heavy as a photo of that width, by a
 * comment no one sees: the speed's tests (screens/speed.spec.ts) weigh what a visitor downloads.
 */
export function drawingOf(drawing: Drawing | WorkshopDrawing, width: number): string {
  const drawn = 'bags' in drawing ? workshopDrawing(drawing) : bagDrawing(drawing);
  const weight = weights.find(([upTo]) => width <= upTo)![1];
  const around = '<!---->'.length;
  return `${drawn}<!--${' '.repeat(Math.max(0, weight - drawn.length - around))}-->`;
}

/** A bag's photo as an SVG of 4:5. */
function bagDrawing(drawing: Drawing): string {
  const place = drawing.place % framings.length;
  const framing = framings[place];
  return [
    `<svg xmlns="http://www.w3.org/2000/svg" width="400" height="500" viewBox="0 0 400 500">`,
    `<defs>${clothPattern(drawing)}</defs>`,
    `<rect width="400" height="500" fill="${grounds[place]}"/>`,
    `<ellipse cx="200" cy="440" rx="150" ry="16" fill="#000" fill-opacity="0.08"/>`,
    framing,
    bag(drawing),
    framing ? '</g>' : '',
    `</svg>`,
  ].join('');
}
