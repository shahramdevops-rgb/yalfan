import type { components } from '../src/shared/api/schema';
import { addressOf } from '../src/shell/links.ts';
import type { Drawing, WorkshopDrawing } from './drawings.ts';

// The catalog the stand-in API answers with (ADR 0063), typed by the store's contract, so a change of
// the API it no longer fits fails the store's build. Made up, as the drawing's is
// (docs/design/store.md): never a model, a fabric or a name of the workshop's. Enough bags that the
// first page cannot show them all and the list has a second page.

type StoreCatalog = components['schemas']['StoreCatalog'];
type StoreBag = components['schemas']['StoreBag'];
type Locale = components['schemas']['Locale'];
type StoreText = components['schemas']['StoreText'];
type StorePhoto = components['schemas']['StorePhoto'];
type StoreMeasures = components['schemas']['MeasuresDetails'];
type ColourFamily = components['schemas']['ColourFamily'];

/** A name in Persian, and in Arabic and English where the workshop has typed them. */
type Names = { fa: string; ar?: string; en?: string };

/** A text in the language asked, or in Persian where the workshop has not typed that language yet. */
function text(locale: Locale, names: Names): StoreText {
  const translated = names[locale];
  return translated === undefined ? { text: names.fa, lang: 'fa' } : { text: translated, lang: locale };
}

/** A group or a print: its number, and its word in an address, made by the API from its English name (ADR 0090). */
type Tags = Record<string, readonly [number: number, word: string | null, names: Names]>;

const groups = {
  hand: [1, 'handbags', { fa: 'کیف دستی', ar: 'حقائب اليد', en: 'Handbags' }],
  shoulder: [2, 'shoulder-bags', { fa: 'کیف دوشی', ar: 'حقائب الكتف', en: 'Shoulder bags' }],
  // No English yet: the English pages show it in Persian, marked as Persian (ADR 0060 point 13), and its address is
  // its number alone.
  backpack: [3, null, { fa: 'کوله‌پشتی', ar: 'حقائب الظهر' }],
} as const satisfies Tags;

const fabrics = {
  suede: ['3e6a4f4b-7d5c-4f6b-8e4d-5c9a1b3f0d44', { fa: 'جیر', ar: 'شمواه', en: 'suede' }],
  linen: ['4f5b3a5c-8e6d-4a7c-9f5e-6d0b2c4a1e55', { fa: 'کتان', ar: 'كتان', en: 'linen' }],
  kilim: ['5a4c2b6d-9f7e-4b8d-8a6f-7e1c3d5b2f66', { fa: 'گلیم', ar: 'كليم', en: 'kilim' }],
} as const satisfies Record<string, readonly [id: string, names: Names]>;

/** What the workshop says is drawn on a cloth (ADR 0085): no Arabic for one, neither for another. */
const prints = {
  kilim: [1, 'kilim', { fa: 'گلیم', ar: 'كليم', en: 'Kilim' }],
  leopard: [2, 'leopard', { fa: 'پلنگی', ar: 'نقشة الفهد', en: 'Leopard' }],
  floral: [3, 'floral', { fa: 'گل‌دار', en: 'Floral' }],
  paisley: [4, null, { fa: 'بته‌جقه' }],
} as const satisfies Tags;

/**
 * The cloths' own colours, as the drawings paint them, and the families the API would guess from such a
 * photo (ADR 0069): a kilim's cream diamonds are guessed too, after its ground.
 */
const colours = {
  grey: 'grey',
  cream: 'cream',
  rust: 'red',
  navy: 'navy',
  brown: 'brown',
  green: 'green',
  mustard: 'yellow',
} as const satisfies Record<string, ColourFamily>;

/** The thirteen in their own order, the API's (ADR 0069). */
const families: readonly ColourFamily[] = [
  'black',
  'white',
  'grey',
  'cream',
  'brown',
  'red',
  'orange',
  'yellow',
  'green',
  'blue',
  'navy',
  'pink',
  'purple',
];

const sizes = {
  small: ['dc6e4f2d-7b5a-4d6f-8c4b-5a9e1f3d0b44', { fa: 'کوچک', ar: 'صغير', en: 'Small' }],
  large: ['ed5f3a1c-8c6b-4e7a-9d5c-6b0f2a4e1c55', { fa: 'بزرگ', ar: 'كبير', en: 'Large' }],
} as const satisfies Record<string, readonly [id: string, names: Names]>;

type Fabric = keyof typeof fabrics;
type Colour = keyof typeof colours;

/** A made-up model, and its bags in the store, by fabric and the cloth's colour (task 11.4i). */
interface Model {
  names: Names;
  group: keyof typeof groups | null;
  made: Partial<Record<Fabric, readonly Colour[]>>;
  /** What the workshop wrote about it, on the model's own page. */
  about?: Names;
  /** What the store sells it for, in Rial; none for one the workshop has not priced yet (ADR 0079). */
  price?: number;
  /** Made in a small and a large size, every bag in each, and how large a bag of each is. */
  sized?: Record<keyof typeof sizes, StoreMeasures>;
  /** How large a bag of a model without sizes is; none for one nobody has measured (ADR 0081). */
  measures?: StoreMeasures;
  /** Its bags' fabric not said by the workshop yet: the store names none. */
  unsaid?: true;
  /** Those of its bags the workshop has said are sold out, by their numbers in the model (ADR 0098). */
  soldOut?: readonly number[];
}

// Newest first, as the API answers.
const models: readonly Model[] = [
  {
    names: { fa: 'الوند', ar: 'ألوند', en: 'Alvand' },
    group: 'hand',
    // Two of its kilims alike in words: the bag's page tells them by their numbers.
    made: { linen: ['grey', 'cream', 'rust', 'navy'], kilim: ['rust', 'mustard', 'rust'] },
    // In two lines, as the workshop may type it.
    about: {
      fa: 'ساکی جادار برای هر روز.\nبالای کیف و دسته‌ها از پارچهٔ ساده، با برچسب یلفان.',
      ar: 'حقيبة واسعة لكل يوم.\nأعلى الحقيبة والمقابض من قماش سادة، مع ملصق يلفان.',
      en: 'A roomy everyday tote.\nA plain top and handles, with the Yalfan label.',
    },
    price: 38_000_000,
    sized: {
      small: { width: 28, height: 24, depth: 10, strap: null },
      large: { width: 40, height: 32, depth: 12, strap: 110 },
    },
  },
  {
    names: { fa: 'گنجنامه', ar: 'كنجنامه', en: 'Ganjnameh' },
    group: 'shoulder',
    price: 29_000_000,
    soldOut: [3],
    measures: { width: 26, height: 20, depth: 8, strap: 120 },
    made: { suede: ['green', 'brown', 'navy', 'grey'], kilim: ['rust', 'brown', 'green'] },
  },
  // A long name, with no Arabic or English yet, and no price.
  {
    names: { fa: 'کولهٔ دانش‌آموزی بزرگ سه‌جیبه' },
    group: 'backpack',
    made: { linen: ['navy', 'grey'] },
    about: { fa: 'کوله‌ای با سه جیب (دو جیب کنار، یک جیب جلو)، برای مدرسه.' },
  },
  {
    names: { fa: 'سیمین', ar: 'سيمين', en: 'Simin' },
    group: 'shoulder',
    price: 19_500_000,
    made: { linen: ['navy', 'cream', 'green'] },
  },
  {
    names: { fa: 'بوعلی', ar: 'بو علي', en: 'Bu Ali' },
    group: 'backpack',
    price: 34_000_000,
    made: { linen: ['cream', 'navy', 'green', 'grey'], suede: ['brown', 'navy'] },
  },
  {
    names: { fa: 'اکباتان', ar: 'إكباتان', en: 'Ekbatan' },
    group: 'shoulder',
    // The same as another's: the newer comes first.
    price: 29_000_000,
    made: { suede: ['brown', 'navy', 'green', 'grey', 'rust'], linen: ['cream', 'grey'] },
  },
  // In no group: only among every bag. Its fabric not said: its cards name none.
  {
    names: { fa: 'علیصدر', ar: 'علي صدر', en: 'Alisadr' },
    group: null,
    price: 32_000_000,
    made: { kilim: ['mustard', 'rust'] },
    unsaid: true,
  },
  {
    names: { fa: 'لالجین', ar: 'لالجين', en: 'Lalejin' },
    group: 'shoulder',
    price: 24_500_000,
    made: { linen: ['cream', 'grey', 'mustard'], suede: ['brown', 'green'] },
  },
  {
    names: { fa: 'هگمتانه', ar: 'هكمتانه', en: 'Hegmataneh' },
    group: 'hand',
    // The largest a price is likely to be, for the room it takes on a phone's card.
    price: 124_500_000,
    made: { suede: ['navy', 'brown', 'grey'], kilim: ['rust', 'mustard'], linen: ['cream'] },
  },
];

const newest = 100 + models.length;

/** A bag's prints by its cloth: every kilim, one or two on a few others, none said of the rest. */
function printsOf(fabric: Fabric, colour: Colour): (keyof typeof prints)[] {
  if (fabric === 'kilim') {
    return ['kilim'];
  }
  return fabric === 'suede' && colour === 'brown'
    ? ['leopard']
    : fabric === 'linen' && colour === 'green'
      ? ['floral', 'paisley']
      : [];
}

interface Pattern {
  key: number;
  fabric: Fabric;
  colour: Colour;
  /** Guessed from its main photo, most first. */
  guessed: ColourFamily[];
}

/** A model's bags in their order, each by its number in the model (task 11.4i). */
function patternsOf(model: Model): Pattern[] {
  return (Object.entries(model.made) as [Fabric, readonly Colour[]][])
    .flatMap(([fabric, made]) => made.map((colour) => ({ fabric, colour })))
    .map(({ fabric, colour }, index) => ({
      key: index + 1,
      fabric,
      colour,
      guessed: fabric === 'kilim' && colour !== 'cream' ? [colours[colour], 'cream'] : [colours[colour]],
    }));
}

/** A drawing's shape by the model's group; one in no group is a shoulder bag. */
const shapes = { hand: 'tote', shoulder: 'shoulder', backpack: 'backpack' } as const;

/**
 * How many photos each bag has, going round by the model and the bag: one at least, since a bag is made
 * by its first photo (task 11.4i), and a few several, so the pages show a bag of one photo and of several.
 */
const photoCounts = [2, 1, 3, 1, 2, 1];

/** Every sample photo by its id, with what it shows (screens/drawings.ts). */
const drawings = new Map<string, Drawing | WorkshopDrawing>();

/** A pattern's photos in their order, as the API answers them: drawn 1600 by 2000, so in every width. */
function photosOf(index: number, model: Model, key: number, fabric: Fabric, colour: Colour): StorePhoto[] {
  const count = photoCounts[(index * 2 + key) % photoCounts.length] ?? 0;
  return Array.from({ length: count }, (_, place) => {
    const serial = (newest - index) * 10_000 + key * 100 + place;
    const id = `00000000-0000-4000-8000-${serial.toString(16).padStart(12, '0')}`;
    drawings.set(id, { shape: model.group ? shapes[model.group] : 'shoulder', cloth: fabric, colour, place });
    return { id, width: 1600, height: 2000, widths: [360, 540, 720, 1080, 1440, 1600] };
  });
}

/** Each model's bags with their photos, by the model's place in the list. */
const photoLists = models.map((model, index) =>
  patternsOf(model).map(({ key, fabric, colour }) => photosOf(index, model, key, fabric, colour)),
);

/** The colours a buyer can choose among: those of every bag, in the thirteen's order, as the API lists them. */
const coloursUsed = families.filter((family) =>
  models.some((model) => patternsOf(model).some((pattern) => pattern.guessed.includes(family))),
);

/** The photos of a model's pattern, by their places. */
function photos(index: number, place: number): StorePhoto[] {
  return photoLists[index]?.[place] ?? [];
}

/** What a sample photo shows, or nothing when no pattern has it. */
export function drawingFor(id: string): Drawing | WorkshopDrawing | undefined {
  return drawings.get(id);
}

/** A photo the workshop took for a place of the first page, on its side, 1800 by 1200. */
function workshopPhoto(serial: number, bags: WorkshopDrawing['bags']): StorePhoto {
  const id = `00000000-0000-4000-9000-${serial.toString(16).padStart(12, '0')}`;
  drawings.set(id, { bags });
  return { id, width: 1800, height: 1200, widths: [360, 540, 720, 1080, 1440, 1800] };
}

/**
 * The workshop's own photos on the first page (ADR 0087), on its English pages alone, so the pictures show the
 * page both ways: in Persian and Arabic each place filled from the bags, in English the top, a group and two of
 * the three steps the workshop's. The real API's answer has the same photos in every language.
 */
const own = {
  page: {
    top: workshopPhoto(1, [
      { shape: 'shoulder', cloth: 'kilim', colour: 'rust' },
      { shape: 'tote', cloth: 'linen', colour: 'navy' },
    ]),
    cutting: workshopPhoto(2, [
      { shape: 'tote', cloth: 'kilim', colour: 'green' },
      { shape: 'tote', cloth: 'suede', colour: 'brown' },
    ]),
    sewing: workshopPhoto(3, [
      { shape: 'backpack', cloth: 'linen', colour: 'grey' },
      { shape: 'shoulder', cloth: 'suede', colour: 'green' },
    ]),
    checking: null,
  },
  shoulder: workshopPhoto(4, [
    { shape: 'shoulder', cloth: 'suede', colour: 'navy' },
    { shape: 'shoulder', cloth: 'kilim', colour: 'mustard' },
  ]),
};

/**
 * The workshop's texts on every bag's page (ADR 0095), as it may leave them: all in Persian and Arabic, and on the
 * English pages the last still in Persian, as the API then answers it.
 */
const notes: Record<'care' | 'delivery' | 'returns', { fa: string; ar: string; en?: string }> = {
  care: {
    fa: 'کیف را می‌توانید در ماشین لباسشویی بشویید.\nدر سایه و هوای آزاد خشک کنید، نه در خشک‌کن.',
    ar: 'يمكن غسل الحقيبة في الغسالة.\nجفّفها في الظل والهواء الطلق، لا في المجفّف.',
    en: 'The bag can go in the washing machine.\nDry it in the shade and open air, not in a tumble dryer.',
  },
  delivery: {
    fa: 'کیف تا سه روز کاری پس از خرید بسته‌بندی و به پست، تیپاکس یا باربری وطن سپرده می‌شود.\nهزینهٔ تیپاکس و باربری وطن را هنگام تحویل گرفتن می‌پردازید.',
    ar: 'تُغلَّف الحقيبة وتُسلَّم إلى البريد الإيراني أو تيباكس أو شركة وطن للشحن خلال ثلاثة أيام عمل من الشراء.\nتدفع أجرة الشحن عند الاستلام في الطرق الثلاث.',
    en: 'Your bag is packed and handed to Iran Post, Tipax or Vatan freight within three working days of buying it.\nWith all three, you pay for shipping when the bag reaches you.',
  },
  returns: {
    fa: 'اگر از کیفیت کیف راضی نبودید، پسش می‌گیریم.',
    ar: 'إذا لم ترضك جودة الحقيبة، نستردّها منك.',
  },
};

/** A model's price as the API sends it: on Persian pages alone (ADR 0060 point 15). */
const priceIn = (locale: Locale, model: Model) => (locale === 'fa' ? (model.price ?? null) : null);

function catalogIn(locale: Locale): StoreCatalog {
  const options = (list: Record<string, readonly [id: string, names: Names]>) =>
    Object.values(list).map(([id, names]) => ({ id, name: text(locale, names) }));
  const tags = (list: Tags) =>
    Object.values(list).map(([number, word, names]) => ({ number, word, name: text(locale, names) }));
  return {
    page: locale === 'en' ? own.page : { top: null, cutting: null, sewing: null, checking: null },
    notes: {
      care: text(locale, notes.care),
      delivery: text(locale, notes.delivery),
      returns: text(locale, notes.returns),
    },
    // On the pages that sell alone, as a price is (ADR 0100).
    post: locale === 'fa' ? { price: 2_000_000, freeFrom: 60_000_000 } : null,
    groups: tags(groups).map((group) => ({
      ...group,
      photo: locale === 'en' && group.number === groups.shoulder[0] ? own.shoulder : null,
    })),
    fabrics: options(fabrics),
    prints: tags(prints),
    colours: [...coloursUsed],
    bags: models.map((model, index) => ({
      number: newest - index,
      name: text(locale, model.names),
      groupNumber: model.group === null ? null : groups[model.group][0],
      price: priceIn(locale, model),
      patterns: patternsOf(model).map(({ key, fabric, colour, guessed }, place) => ({
        key,
        fabricId: model.unsaid ? null : fabrics[fabric][0],
        printNumbers: printsOf(fabric, colour).map((print) => prints[print][0]),
        colours: guessed,
        isSoldOut: model.soldOut?.includes(key) ?? false,
        // The card's two, as the API sends them.
        photos: photos(index, place).slice(0, 2),
      })),
    })),
  };
}

/** A model's own page, by its number, or nothing when the store has no such model. */
export function bagOf(locale: Locale, number: number): StoreBag | null {
  const index = newest - number;
  const model = models[index];
  if (!model) {
    return null;
  }
  const option = ([id, names]: readonly [id: string, names: Names]) => ({ id, name: text(locale, names) });
  const tag = ([number, word, names]: Tags[string]) => ({ number, word, name: text(locale, names) });
  return {
    number,
    name: text(locale, model.names),
    description: model.about ? text(locale, model.about) : null,
    group: model.group === null ? null : tag(groups[model.group]),
    price: priceIn(locale, model),
    measures: model.measures ?? null,
    sizes: model.sized
      ? [
          { ...option(sizes.small), measures: model.sized.small },
          { ...option(sizes.large), measures: model.sized.large },
        ]
      : [],
    patterns: patternsOf(model).map(({ key, fabric, guessed }, place) => ({
      key,
      fabric: model.unsaid ? null : option(fabrics[fabric]),
      colours: guessed,
      isSoldOut: model.soldOut?.includes(key) ?? false,
      photos: photos(index, place),
    })),
  };
}

/** The catalog of each of the store's languages. */
export const catalogs: Record<Locale, StoreCatalog> = {
  fa: catalogIn('fa'),
  ar: catalogIn('ar'),
  en: catalogIn('en'),
};

/** A group and a print as an address names them (ADR 0090), by the names above. */
export const named = {
  group: (name: keyof typeof groups) => addressOf({ number: groups[name][0], word: groups[name][1] }),
  print: (name: keyof typeof prints) => addressOf({ number: prints[name][0], word: prints[name][1] }),
};

/** How many cards the store has of these bags, one per bag of a model. */
export const cardCount = catalogs.fa.bags.reduce((sum, bag) => sum + bag.patterns.length, 0);
