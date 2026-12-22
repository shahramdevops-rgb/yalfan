import type { components } from '../src/shared/api/schema';
import type { Drawing } from './drawings.ts';

// The catalog the stand-in API answers with (ADR 0063), typed by the store's contract, so a change of
// the API it no longer fits fails the store's build. Made up, as the drawing's is
// (docs/design/store.md): never a model, a fabric or a name of the workshop's. Enough bags that the
// first page cannot show them all and the list has a second page.

type StoreCatalog = components['schemas']['StoreCatalog'];
type StoreBag = components['schemas']['StoreBag'];
type Locale = components['schemas']['Locale'];
type StoreText = components['schemas']['StoreText'];
type StorePhoto = components['schemas']['StorePhoto'];

/** A name in Persian, and in Arabic and English where the workshop has typed them. */
type Names = { fa: string; ar?: string; en?: string };

/** A text in the language asked, or in Persian where the workshop has not typed that language yet. */
function text(locale: Locale, names: Names): StoreText {
  const translated = names[locale];
  return translated === undefined ? { text: names.fa, lang: 'fa' } : { text: translated, lang: locale };
}

const groups = {
  hand: ['0b9d5c1e-4a2f-4c3e-9b1a-2f6d8e0c7a11', { fa: 'کیف دستی', ar: 'حقائب اليد', en: 'Handbags' }],
  shoulder: ['1c8e6d2f-5b3a-4d4f-8c2b-3a7e9f1d8b22', { fa: 'کیف دوشی', ar: 'حقائب الكتف', en: 'Shoulder bags' }],
  // No English yet: the English pages show it in Persian, marked as Persian (ADR 0060 point 13).
  backpack: ['2d7f5e3a-6c4b-4e5a-9d3c-4b8f0a2e9c33', { fa: 'کوله‌پشتی', ar: 'حقائب الظهر' }],
} as const satisfies Record<string, readonly [id: string, names: Names]>;

const fabrics = {
  suede: ['3e6a4f4b-7d5c-4f6b-8e4d-5c9a1b3f0d44', { fa: 'جیر', ar: 'شمواه', en: 'suede' }],
  linen: ['4f5b3a5c-8e6d-4a7c-9f5e-6d0b2c4a1e55', { fa: 'کتان', ar: 'كتان', en: 'linen' }],
  kilim: ['5a4c2b6d-9f7e-4b8d-8a6f-7e1c3d5b2f66', { fa: 'گلیم', ar: 'كليم', en: 'kilim' }],
} as const satisfies Record<string, readonly [id: string, names: Names]>;

const colours = {
  grey: ['6b3d1c7e-0a8f-4c9e-9b7a-8f2d4e6c3a77', { fa: 'طوسی', ar: 'رمادي', en: 'Grey' }],
  cream: ['7c2e0d8f-1b9a-4d0f-8c8b-9a3e5f7d4b88', { fa: 'کرم', ar: 'كريمي', en: 'Cream' }],
  rust: ['8d1f9e9a-2c0b-4e1a-9d9c-0b4f6a8e5c99', { fa: 'آجری', ar: 'آجري', en: 'Rust' }],
  navy: ['9e0a8f0b-3d1c-4f2b-8e0d-1c5a7b9f6d00', { fa: 'سرمه‌ای', ar: 'كحلي', en: 'Navy' }],
  brown: ['af9b7a1c-4e2d-4a3c-9f1e-2d6b8c0a7e11', { fa: 'قهوه‌ای', ar: 'بني', en: 'Brown' }],
  green: ['ba8c6b2d-5f3e-4b4d-8a2f-3e7c9d1b8f22', { fa: 'سبز', ar: 'أخضر', en: 'Green' }],
  mustard: ['cb7d5c3e-6a4f-4c5e-9b3a-4f8d0e2c9a33', { fa: 'خردلی', ar: 'خردلي', en: 'Mustard' }],
} as const satisfies Record<string, readonly [id: string, names: Names]>;

const sizes = {
  small: ['dc6e4f2d-7b5a-4d6f-8c4b-5a9e1f3d0b44', { fa: 'کوچک', ar: 'صغير', en: 'Small' }],
  large: ['ed5f3a1c-8c6b-4e7a-9d5c-6b0f2a4e1c55', { fa: 'بزرگ', ar: 'كبير', en: 'Large' }],
} as const satisfies Record<string, readonly [id: string, names: Names]>;

type Fabric = keyof typeof fabrics;
type Colour = keyof typeof colours;

/** A made-up model, and the colours it is sewn in, by fabric. */
interface Model {
  names: Names;
  group: keyof typeof groups | null;
  made: Partial<Record<Fabric, readonly Colour[]>>;
  /** What the workshop wrote about it, on the model's own page. */
  about?: Names;
  /** Made in a small and a large size; the patterns by these numbers in one of them only. */
  sized?: { onlySmall: readonly number[]; onlyLarge: readonly number[] };
}

// Newest first, as the API answers.
const models: readonly Model[] = [
  {
    names: { fa: 'الوند', ar: 'ألوند', en: 'Alvand' },
    group: 'hand',
    made: { linen: ['grey', 'cream', 'rust', 'navy'], kilim: ['rust', 'mustard'] },
    // In two lines, as the workshop may type it.
    about: {
      fa: 'ساکی جادار برای هر روز.\nبالای کیف و دسته‌ها از پارچهٔ ساده، با برچسب یلفان.',
      ar: 'حقيبة واسعة لكل يوم.\nأعلى الحقيبة والمقابض من قماش سادة، مع ملصق يلفان.',
      en: 'A roomy everyday tote.\nA plain top and handles, with the Yalfan label.',
    },
    sized: { onlySmall: [5], onlyLarge: [6] },
  },
  {
    names: { fa: 'گنجنامه', ar: 'كنجنامه', en: 'Ganjnameh' },
    group: 'shoulder',
    made: { suede: ['green', 'brown', 'navy', 'grey'], kilim: ['rust', 'brown', 'green'] },
  },
  // A long name, with no Arabic or English yet.
  {
    names: { fa: 'کولهٔ دانش‌آموزی بزرگ سه‌جیبه' },
    group: 'backpack',
    made: { linen: ['navy', 'grey'] },
    about: { fa: 'کوله‌ای با سه جیب (دو جیب کنار، یک جیب جلو)، برای مدرسه.' },
  },
  { names: { fa: 'سیمین', ar: 'سيمين', en: 'Simin' }, group: 'shoulder', made: { linen: ['navy', 'cream', 'green'] } },
  {
    names: { fa: 'بوعلی', ar: 'بو علي', en: 'Bu Ali' },
    group: 'backpack',
    made: { linen: ['cream', 'navy', 'green', 'grey'], suede: ['brown', 'navy'] },
  },
  {
    names: { fa: 'اکباتان', ar: 'إكباتان', en: 'Ekbatan' },
    group: 'shoulder',
    made: { suede: ['brown', 'navy', 'green', 'grey', 'rust'], linen: ['cream', 'grey'] },
  },
  // In no group: only among every bag.
  { names: { fa: 'علیصدر', ar: 'علي صدر', en: 'Alisadr' }, group: null, made: { kilim: ['mustard', 'rust'] } },
  {
    names: { fa: 'لالجین', ar: 'لالجين', en: 'Lalejin' },
    group: 'shoulder',
    made: { linen: ['cream', 'grey', 'mustard'], suede: ['brown', 'green'] },
  },
  {
    names: { fa: 'هگمتانه', ar: 'هكمتانه', en: 'Hegmataneh' },
    group: 'hand',
    made: { suede: ['navy', 'brown', 'grey'], kilim: ['rust', 'mustard'], linen: ['cream'] },
  },
];

const newest = 100 + models.length;

/** A model's patterns in their order, each with its key (ADR 0060 point 11). */
function patternsOf(model: Model): { key: number; fabric: Fabric; colour: Colour }[] {
  return (Object.entries(model.made) as [Fabric, readonly Colour[]][])
    .flatMap(([fabric, made]) => made.map((colour) => ({ fabric, colour })))
    .map((pattern, index) => ({ key: index + 1, ...pattern }));
}

/** A drawing's shape by the model's group; one in no group is a shoulder bag. */
const shapes = { hand: 'tote', shoulder: 'shoulder', backpack: 'backpack' } as const;

/**
 * How many photos each pattern has, going round by the model and the pattern: most have some, a few
 * several, and some none yet, so the pages show a bag of one photo, of several and of none.
 */
const photoCounts = [2, 1, 3, 0, 2, 1];

/** Every sample photo by its id, with what it shows (screens/drawings.ts). */
const drawings = new Map<string, Drawing>();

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

/** Each model's patterns with their photos, by the model's place in the list. */
const photoLists = models.map((model, index) =>
  patternsOf(model).map(({ key, fabric, colour }) => photosOf(index, model, key, fabric, colour)),
);

/** The photos of a model's pattern, by their places. */
function photos(index: number, place: number): StorePhoto[] {
  return photoLists[index]?.[place] ?? [];
}

/** What a sample photo shows, or nothing when no pattern has it. */
export function drawingFor(id: string): Drawing | undefined {
  return drawings.get(id);
}

function catalogIn(locale: Locale): StoreCatalog {
  const options = (list: Record<string, readonly [id: string, names: Names]>) =>
    Object.values(list).map(([id, names]) => ({ id, name: text(locale, names) }));
  return {
    groups: options(groups),
    fabrics: options(fabrics),
    colours: options(colours),
    bags: models.map((model, index) => ({
      number: newest - index,
      name: text(locale, model.names),
      groupId: model.group === null ? null : groups[model.group][0],
      patterns: patternsOf(model).map(({ key, fabric, colour }, place) => ({
        key,
        fabricId: fabrics[fabric][0],
        colourId: colours[colour][0],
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
  const patterns = patternsOf(model);
  return {
    number,
    name: text(locale, model.names),
    description: model.about ? text(locale, model.about) : null,
    group: model.group === null ? null : option(groups[model.group]),
    sizes: model.sized ? [option(sizes.small), option(sizes.large)] : [],
    patterns: patterns.map(({ key, fabric, colour }, place) => ({
      key,
      fabric: option(fabrics[fabric]),
      colour: option(colours[colour]),
      photos: photos(index, place),
      // The large size was added later, so its bags come after every small one, in the same order.
      sizes: model.sized
        ? [
            { sizeId: sizes.small[0], key },
            { sizeId: sizes.large[0], key: patterns.length + key },
          ].filter(
            ({ sizeId }) =>
              !(sizeId === sizes.small[0] ? model.sized!.onlyLarge : model.sized!.onlySmall).includes(key),
          )
        : [],
    })),
  };
}

/** The catalog of each of the store's languages. */
export const catalogs: Record<Locale, StoreCatalog> = {
  fa: catalogIn('fa'),
  ar: catalogIn('ar'),
  en: catalogIn('en'),
};

/** The ids a test writes into an address, by the names above. */
export const ids = {
  group: (name: keyof typeof groups) => groups[name][0],
  colour: (name: Colour) => colours[name][0],
};

/** How many cards the store has of these bags, one per pattern. */
export const cardCount = catalogs.fa.bags.reduce((sum, bag) => sum + bag.patterns.length, 0);
