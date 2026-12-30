// The sample data the screenshots are taken with (ADR 0028). Made up, like the workshop's own
// words but no real person: the names are common ones and every mobile is 0912 000 0xxx. Typed by
// the contract, so a change to the API that these answers no longer fit fails the type check.
import type { components } from '../src/shared/api/schema';

type Schemas = components['schemas'];

/** A fixed id per sample record, so the addresses in the tests stay the same. */
const id = (n: number) => `00000000-0000-4000-8000-${String(n).padStart(12, '0')}`;

/** The frozen moment of every screenshot: Wednesday 1405/09/04, ten in the morning in Tehran. */
export const now = new Date('2026-11-25T06:30:00Z');
export const today = '2026-11-25';

const option = (item: Schemas['CatalogListItem']): Schemas['CatalogOptionSummary'] => ({
  id: item.id,
  name: item.name,
});

export const owner: Schemas['UserSummary'] = { id: id(1), fullName: 'رضا محمدی', role: 'owner' };

export const session: Schemas['SessionResponse'] = {
  accessToken: 'screens-sample-token',
  accessTokenExpiresAt: '2026-11-25T06:40:00Z',
  user: owner,
};

// Stages in the order of the work (ADR 0018); one switched off.
const cutting = { id: id(201), name: 'برش', isActive: true };
const sewing = { id: id(202), name: 'دوخت', isActive: true };
const fitting = { id: id(203), name: 'یراق‌کاری', isActive: true };
const packing = { id: id(204), name: 'بسته‌بندی', isActive: true };
const printing = { id: id(205), name: 'چاپ', isActive: false };
export const stages: Schemas['StageSummary'][] = [cutting, sewing, fitting, printing, packing];

/** Nothing typed for the store's Arabic and English pages (ADR 0084). */
const untranslated: Schemas['NameTranslations'] = { ar: null, en: null };

const canvas = { id: id(301), name: 'برزنت', isActive: true, translations: { ar: 'قماش مشمّع', en: 'Canvas' } };
const cotton = { id: id(302), name: 'کتان', isActive: true, translations: untranslated };
const leatherette = { id: id(303), name: 'چرم مصنوعی', isActive: true, translations: { ar: null, en: 'Faux leather' } };
const denim = { id: id(304), name: 'جین', isActive: true, translations: { ar: 'جينز', en: 'Denim' } };
const velvet = { id: id(305), name: 'مخمل', isActive: false, translations: untranslated };
export const fabrics: Schemas['CatalogListItem'][] = [canvas, denim, leatherette, cotton, velvet];

// What a buyer finds a bag by in the store (ADR 0085); one switched off.
const leopard = { id: id(311), name: 'پلنگی', isActive: true, translations: { ar: 'نقشة الفهد', en: 'Leopard' } };
const kilim = { id: id(312), name: 'گلیم', isActive: true, translations: { ar: null, en: 'Kilim' } };
const floral = { id: id(313), name: 'گل‌دار', isActive: true, translations: untranslated };
const tile = { id: id(314), name: 'کاشی', isActive: true, translations: untranslated };
const striped = { id: id(315), name: 'راه‌راه', isActive: false, translations: untranslated };
export const prints: Schemas['CatalogListItem'][] = [leopard, kilim, floral, tile, striped];

const backpacks = { id: id(501), name: 'کوله‌پشتی', isActive: true, translations: untranslated };
const handbags = { id: id(502), name: 'کیف دستی', isActive: true, translations: untranslated };
const schoolBags = { id: id(503), name: 'کیف مدرسه', isActive: true, translations: untranslated };
const laptopBags = { id: id(504), name: 'کیف لپ‌تاپ', isActive: true, translations: untranslated };
export const categories: Schemas['CatalogListItem'][] = [backpacks, handbags, schoolBags, laptopBags];

const small = { id: id(601), name: 'کوچک' };
const large = { id: id(602), name: 'بزرگ' };

/** A model or a size nobody has measured (ADR 0081). */
export const unmeasured: Schemas['MeasuresDetails'] = { width: null, height: null, depth: null, strap: null };

/** Model 101 with two sizes and two bags in the store: the page with the most on it. */
export const model: Schemas['ProductDetails'] = {
  id: id(101),
  number: 101,
  name: 'کوله شهری',
  description: 'کوله سبک با جیب لپ‌تاپ و بند قابل تنظیم',
  // Its name in English, its description and one size not yet; nothing in Arabic (ADR 0084).
  translations: { ar: null, en: { name: 'City Backpack', description: null } },
  category: backpacks,
  isActive: true,
  isInStore: true,
  price: 38_000_000,
  measures: unmeasured,
  // One measured, the other not yet.
  sizes: [
    { ...small, translations: { ar: null, en: 'Small' }, measures: { width: 28, height: 40, depth: 14, strap: 90 } },
    { ...large, translations: untranslated, measures: unmeasured },
  ],
};

/** What the sizes of other models are already called in English (ADR 0084). */
export const sizeOffers: Schemas['SizeTranslationOffer'][] = [
  { name: 'بزرگ', translation: 'Large' },
  { name: 'کوچک', translation: 'Mini' },
];

const photo = (n: number): Schemas['PhotoDetails'] => ({
  id: id(7100 + n),
  width: 960,
  height: 1280,
  widths: [360, 540, 720, 960],
});

/**
 * Its bags in the store (task 11.4i), each made by its photos: the first of canvas with three, its colours its
 * first photo's guess, found by one print; the second with one, no fabric or print said and its colour put
 * right by the operator (11.4j).
 */
export const patterns: Schemas['PatternDetails'][] = [
  {
    id: id(7301),
    number: 1,
    fabricId: canvas.id,
    printIds: [kilim.id],
    colours: ['navy', 'pink'],
    coloursChosen: false,
    isSoldOut: false,
    photos: [photo(1), photo(2), photo(3)],
  },
  {
    id: id(7302),
    number: 2,
    fabricId: null,
    printIds: [],
    colours: ['cream'],
    coloursChosen: true,
    isSoldOut: true,
    photos: [photo(4)],
  },
];

/** Every photo of the model, bag after bag. */
const photos = patterns.flatMap((pattern) => pattern.photos);

/** A photo as the API makes one, for a file the page sends. */
export const newPhoto = (n: number): Schemas['PhotoDetails'] => ({ ...photo(1), id: id(7200 + n) });

/**
 * The store's first page (task 11.4h, ADR 0087) in each of its states: a photo of the workshop's own at the top,
 * on a group and on a step; a group with none; one the store has no bag of yet; and one switched off that still
 * has its photo.
 */
export const storePage: Schemas['StorePageDetails'] = {
  top: newPhoto(90),
  groups: [
    { categoryId: backpacks.id, name: backpacks.name, isActive: true, isShown: true, photo: newPhoto(91) },
    { categoryId: handbags.id, name: handbags.name, isActive: true, isShown: true, photo: null },
    { categoryId: schoolBags.id, name: schoolBags.name, isActive: true, isShown: false, photo: null },
    { categoryId: laptopBags.id, name: laptopBags.name, isActive: false, isShown: false, photo: newPhoto(92) },
  ],
  cutting: newPhoto(93),
  sewing: null,
  checking: null,
  // The workshop's texts on every bag's page (ADR 0095): whole, without its English, and not written.
  notes: {
    care: {
      fa: 'کیف را می‌توانید در ماشین لباسشویی بشویید.\nدر سایه و هوای آزاد خشک کنید، نه در خشک‌کن.',
      ar: 'يمكن غسل الحقيبة في الغسالة.\nجفّفها في الظل والهواء الطلق، لا في المجفّف.',
      en: 'The bag can go in the washing machine.\nDry it in the shade and open air, not in a tumble dryer.',
    },
    delivery: {
      fa: 'کیف تا سه روز کاری پس از خرید بسته‌بندی و به پست، تیپاکس یا باربری وطن سپرده می‌شود.\nهزینهٔ تیپاکس و باربری وطن را هنگام تحویل گرفتن می‌پردازید.',
      ar: 'تُغلَّف الحقيبة وتُسلَّم إلى البريد الإيراني أو تيباكس أو شركة وطن للشحن خلال ثلاثة أيام عمل من الشراء.\nتدفع أجرة الشحن عند الاستلام في الطرق الثلاث.',
      en: null,
    },
    returns: { fa: null, ar: null, en: null },
  },
  post: { price: 2_000_000, freeFrom: 60_000_000, revision: 1 },
};

/** A fabric as the API adds one to the list, from the store's card of a model. */
export const newFabric = (name: string): Schemas['CatalogListItem'] => ({
  id: id(390),
  name,
  isActive: true,
  translations: untranslated,
});

/** A print as the API adds one, the same way. */
export const newPrint = (name: string): Schemas['CatalogListItem'] => ({ ...newFabric(name), id: id(391) });

/** A bag of the store as the API makes one, by its first photo. */
export const newPattern = (n: number, first: Schemas['PhotoDetails']): Schemas['PatternDetails'] => ({
  id: id(7310 + n),
  number: n,
  fabricId: null,
  printIds: [],
  colours: ['grey'],
  coloursChosen: false,
  isSoldOut: false,
  photos: [first],
});

/**
 * The picture at a photo's address: a drawing of a bag, never a photo of the workshop's, since those
 * show people and this repository is public. Its cloth is the photo's colour, and the dots under it
 * its number, so one photo is told from another in a picture.
 */
export function photoDrawing(photoId: string): string | undefined {
  const at = photos.findIndex((each) => each.id === photoId);
  if (at < 0 && !photoId.startsWith(id(7200).slice(0, -2))) {
    return undefined;
  }

  const cloth = at >= 0 && at < 3 ? '#3b3734' : at === 3 ? '#2f3f63' : '#8a8580';
  const dots = Array.from(
    { length: at < 0 ? 5 : at + 1 },
    (_, dot) => `<circle cx="${380 + dot * 60}" cy="1090" r="18"/>`,
  );
  return `<svg xmlns="http://www.w3.org/2000/svg" width="960" height="1280" viewBox="0 0 960 1280">
    <rect width="960" height="1280" fill="#e9e1d6"/>
    <path d="M370 330c0-150 220-150 220 0" fill="none" stroke="${cloth}" stroke-width="34"/>
    <rect x="240" y="310" width="480" height="640" rx="110" fill="${cloth}"/>
    <rect x="310" y="620" width="340" height="250" rx="40" fill="none" stroke="#e9e1d6" stroke-width="10"/>
    <g fill="${cloth}">${dots.join('')}</g>
  </svg>`;
}

const listedModel = (
  number: number,
  name: string,
  category: Schemas['CatalogListItem'] | null,
  isActive = true,
): Schemas['ProductListItem'] => ({
  id: id(number),
  number,
  name,
  category: category && option(category),
  isActive,
});

/**
 * The models list: 26, so it has a second page and its pager is in the picture (1.7e); the API
 * sample hands them out twenty at a time, as the API does.
 */
export const modelList: Schemas['ProductListItem'][] = [
  listedModel(101, model.name, backpacks),
  listedModel(102, 'کیف مدرسه‌ای دو زیپ', schoolBags),
  listedModel(103, 'کیف لپ‌تاپ اداری', laptopBags),
  listedModel(104, 'کیف دستی زنانه', handbags),
  listedModel(105, 'ساک ورزشی', null),
  listedModel(106, 'کوله کوهنوردی', backpacks, false),
  listedModel(107, 'کیف پول مردانه', null),
  listedModel(108, 'کیف آرایشی', handbags),
  listedModel(109, 'کوله مدرسه دخترانه', schoolBags),
  listedModel(110, 'کیف کمری', null),
  listedModel(111, 'ساک دستی سفری', null),
  listedModel(112, 'کیف دوشی چرمی', handbags),
  listedModel(113, 'کیف مدارک', laptopBags),
  listedModel(114, 'کوله لپ‌تاپ', laptopBags),
  listedModel(115, 'کیف دستی مجلسی', handbags),
  listedModel(116, 'ساک خرید', null),
  listedModel(117, 'کیف کودک', schoolBags),
  listedModel(118, 'کوله ورزشی', backpacks),
  listedModel(119, 'کیف پاسپورتی', null, false),
  listedModel(120, 'کیف دوربین', null),
  listedModel(121, 'کیف ابزار', null),
  listedModel(122, 'جامدادی زیپی', schoolBags),
  listedModel(123, 'کیف ناهار', null),
  listedModel(124, 'کوله سفری بزرگ', backpacks),
  listedModel(125, 'کیف رودوشی کتان', handbags),
  listedModel(126, 'کیف لپ‌تاپ باریک', laptopBags),
];

const orderModel = (listed: Schemas['ProductListItem']): Schemas['OrderModel'] => ({
  id: listed.id,
  number: listed.number,
  name: listed.name,
  isActive: listed.isActive,
});

const listedOrder = (
  number: number,
  listed: Schemas['ProductListItem'],
  totalQuantity: number,
  status: Schemas['ProductionOrderStatus'] = 'open',
): Schemas['ProductionOrderListItem'] => ({
  id: id(9000 + number),
  number,
  product: orderModel(listed),
  totalQuantity,
  status,
});

/**
 * The production orders as the API lists them (ADR 0034): the open ones first, then two closed ones,
 * each newest first.
 */
export const orderList: Schemas['ProductionOrderListItem'][] = [
  listedOrder(14, modelList[0]!, 250),
  listedOrder(13, modelList[1]!, 120),
  listedOrder(12, modelList[3]!, 60),
  listedOrder(11, modelList[0]!, 300, 'closed'),
  listedOrder(10, modelList[4]!, 40, 'closed'),
];

// The model's own parts (ADR 0033): outside first, each with its kind of work, one with no rate
// yet and one switched off; then the three inside parts every model starts with.
const part = (
  n: number,
  name: string,
  stage: Schemas['StageSummary'] | null,
  isActive = true,
): Schemas['PartSummary'] => ({
  id: id(700 + n),
  name,
  place: stage ? 'outside' : 'inside',
  stage,
  isActive,
});
const body = part(1, 'تنه', sewing);
const handle = part(2, 'دسته', sewing);
const frontPocket = part(7, 'جیب جلو', sewing);
const backPocket = part(3, 'جیب عقب', sewing, false);
export const modelParts: Schemas['PartSummary'][] = [
  body,
  handle,
  frontPocket,
  backPocket,
  part(4, 'اتوکاری', null),
  part(5, 'یراق‌آلات و نصب', null),
  part(6, 'بسته‌بندی', null),
];

/** An outside part's numbers on an order (ADR 0042): always given = accepted + rejected + out. */
const partProgress = (
  outside: Schemas['PartSummary'],
  {
    given,
    left,
    out = 0,
    rework = 0,
    late = 0,
    rejected = 0,
  }: Partial<Schemas['PartProgressDetails']> & {
    given: number;
    left: number;
  },
): Schemas['PartProgressDetails'] => ({
  part: outside,
  given,
  left,
  out,
  rework,
  late,
  accepted: given - out - rejected,
  rejected,
});

/**
 * Order 14, open, of model 101: both its sizes, saved once since it was opened, and under way: cut, part of it given out and back.
 */
export const order: Schemas['ProductionOrderDetails'] = {
  id: orderList[0]!.id,
  number: 14,
  revision: 2,
  status: 'open',
  isStarted: true,
  product: orderModel(modelList[0]!),
  openedAt: '2026-11-22T07:00:00Z',
  closedAt: null,
  totalQuantity: 250,
  lines: [
    { size: small, quantity: 150 },
    { size: large, quantity: 100 },
  ],
  // "Sewn" is the fewest good pieces over the outside parts switched on: the front pocket's 120. The
  // body has pieces back for rework, the handle's are late, the front pocket is not all given out,
  // and the back pocket, switched off since, keeps its numbers but no longer holds "sewn" back.
  progress: {
    ordered: 250,
    cut: 250,
    sewn: 120,
    ready: 100,
    parts: [
      partProgress(body, { given: 250, left: 0, out: 40, rework: 10, rejected: 10 }),
      partProgress(handle, { given: 250, left: 0, out: 25, late: 25 }),
      partProgress(frontPocket, { given: 150, left: 100, out: 30, rework: 5 }),
      partProgress(backPocket, { given: 60, left: 190, rejected: 2 }),
    ],
  },
};

// The rates of the outside parts (ADR 0033): the body with a raise already entered for next
// month, the handle with a corrected entry, the front pocket with none yet, and the switched-off
// back pocket with its old rate. The inside parts take none.
export const rateCard: Schemas['RateCardDetails'] = {
  productId: model.id,
  productNumber: model.number,
  productName: model.name,
  on: today,
  parts: [
    { part: body, amount: 420_000, startsOn: '2026-11-15' },
    { part: handle, amount: 85_500, startsOn: '2026-11-01' },
    { part: frontPocket, amount: null, startsOn: null },
    { part: backPocket, amount: 150_000, startsOn: '2026-11-01' },
  ],
};

/** The rates of the models with one part, the body: 104's, on order 12, and 105's, on order 16. */
const bodyOf104 = part(21, 'تنه', sewing);
const bodyOf105 = part(24, 'تنه', sewing);
const bodyRate = (listed: Schemas['ProductListItem'], outside: Schemas['PartSummary']): Schemas['RateCardDetails'] => ({
  productId: listed.id,
  productNumber: listed.number,
  productName: listed.name,
  on: today,
  parts: [{ part: outside, amount: 420_000, startsOn: '2026-11-15' }],
});
export const rateCards = [rateCard, bodyRate(modelList[3]!, bodyOf104), bodyRate(modelList[4]!, bodyOf105)];

export const rateHistory: Schemas['PieceRateEntry'][] = [
  {
    id: id(800),
    partId: body.id,
    amount: 450_000,
    startsOn: '2026-12-22',
    enteredAt: '2026-11-20T07:00:00Z',
    isReplaced: false,
  },
  {
    id: id(801),
    partId: body.id,
    amount: 420_000,
    startsOn: '2026-11-15',
    enteredAt: '2026-11-14T07:10:00Z',
    isReplaced: false,
  },
  {
    id: id(802),
    partId: body.id,
    amount: 380_000,
    startsOn: '2026-11-01',
    enteredAt: '2026-10-30T08:00:00Z',
    isReplaced: false,
  },
  {
    id: id(804),
    partId: handle.id,
    amount: 85_500,
    startsOn: '2026-11-01',
    enteredAt: '2026-10-30T08:05:00Z',
    isReplaced: false,
  },
  {
    id: id(805),
    partId: handle.id,
    amount: 58_500,
    startsOn: '2026-11-01',
    enteredAt: '2026-10-30T08:04:00Z',
    isReplaced: true,
  },
  {
    id: id(803),
    partId: backPocket.id,
    amount: 150_000,
    startsOn: '2026-11-01',
    enteredAt: '2026-10-30T08:02:00Z',
    isReplaced: false,
  },
];

const maskedIban = (last: string) => `IR** **** **** **** **** **${last.slice(0, 2)} ${last.slice(2)}`;

type ContractorItem = Schemas['ContractorListItem'];
const contractor = (
  n: number,
  fullName: string,
  stageList: Schemas['StageSummary'][],
  iban: string | null,
  isActive = true,
): ContractorItem => ({
  id: id(900 + n),
  fullName,
  mobileNumber: `09120000${String(100 + n)}`,
  stages: stageList,
  maskedIban: iban && maskedIban(iban),
  isActive,
});

export const contractorList: ContractorItem[] = [
  contractor(1, 'زهرا حسینی', [sewing], '1001'),
  contractor(2, 'علی رضایی', [sewing, fitting], '2002'),
  contractor(3, 'فاطمه کریمی', [cutting], null),
  contractor(4, 'محمد جعفری', [fitting, printing], '4004'),
  contractor(5, 'مهدی نوری', [sewing], null, false),
];

export const contractorDetails: Schemas['ContractorDetails'] = {
  ...contractorList[1]!,
  notes: 'فقط کوله و کیف مدرسه می‌دوزد؛ چرخ خودش را دارد.',
  createdAt: '2026-11-20T09:15:00Z',
};

type WorkerItem = Schemas['WorkerListItem'];
const worker = (
  n: number,
  fullName: string,
  stageList: Schemas['StageSummary'][],
  startDate: string,
  iban: string | null,
  isActive = true,
): WorkerItem => ({
  id: id(950 + n),
  fullName,
  mobileNumber: `09120000${String(150 + n)}`,
  stages: stageList,
  startDate,
  maskedIban: iban && maskedIban(iban),
  isActive,
});

export const workerList: WorkerItem[] = [
  worker(1, 'حسن مرادی', [cutting], '2019-03-21', '5005'),
  worker(2, 'مریم احمدی', [sewing, packing], '2022-09-23', '6006'),
  worker(3, 'سعید امینی', [packing], '2025-06-22', null),
  worker(4, 'نرگس صادقی', [cutting, sewing], '2018-01-10', '7007', false),
];

export const workerDetails: Schemas['WorkerDetails'] = {
  ...workerList[1]!,
  notes: null,
  createdAt: '2026-11-21T10:00:00Z',
};

const material = (
  n: number,
  name: string,
  unit: string,
  lowLevel: number | null,
  onHand: number | null,
  countedOn: string | null,
  isActive = true,
): Schemas['MaterialInStock'] => ({ id: id(6100 + n), name, unit, lowLevel, isActive, onHand, countedOn });

/**
 * What the workshop buys (6.1), as the API orders it: one of each unit, with and without a low level, counted and
 * not (6.2b); the lining and the thread are running out.
 */
export const materialList: Schemas['MaterialInStock'][] = [
  material(1, 'آرم چرمی یلفان', 'piece', 200, 1450, '2026-11-21'),
  material(2, 'آستر ساتن کرم', 'metre', 12.5, 11.5, '2026-11-21'),
  material(3, 'پارچهٔ برزنت', 'roll', 0.5, 3.5, '2026-11-14'),
  material(4, 'زیپ نمرهٔ ۵', 'metre', 1500, null, null),
  material(5, 'سر زیپ فلزی', 'piece', 300, 300, '2026-11-21'),
  material(6, 'سوزن چرخ', 'pack', null, 0, '2026-11-14'),
  material(7, 'گل‌میخ', 'kilogram', 0.75, null, null),
  material(8, 'نخ دوخت', 'spool', 6, 4, '2026-11-14'),
  material(9, 'یراق طرح قدیم', 'piece', null, null, null, false),
];

/** «رو به اتمام» on the home page: in use, counted, and below its low level. */
export const lowMaterials = [materialList[1]!, materialList[7]!];

const movement = (
  n: number,
  kind: Schemas['StockMovementDetails']['kind'],
  amount: number,
  occurredOn: string,
  more: Partial<Schemas['StockMovementDetails']> = {},
): Schemas['StockMovementDetails'] => ({
  id: id(6200 + n),
  kind,
  amount,
  unit: 'metre',
  occurredOn,
  recordedAt: `${occurredOn}T08:00:00Z`,
  onShelfAtCount: null,
  used: null,
  onHandWithout: null,
  reverses: null,
  reversedBy: null,
  reason: null,
  ...more,
});

/**
 * The lining's stock (6.2b, ADR 0004), a row of each kind: more counted than there should be, a purchase taken back
 * and written again a day late, what was used until a count, and one of a count's own day that came after it.
 */
export const stock: Schemas['MaterialStockDetails'] = {
  materialId: materialList[1]!.id,
  unit: 'metre',
  onHand: 11.5,
  countedOn: '2026-11-21',
  boughtSince: 2.5,
  revision: 7,
  movements: [
    movement(1, 'count', 60, '2026-10-10', { onHandWithout: 11.5 }),
    movement(2, 'count', 80, '2026-10-24', { used: -20, onHandWithout: 11.5 }),
    movement(3, 'purchase', 500, '2026-11-07', { reversedBy: id(6204) }),
    movement(4, 'purchase', 500, '2026-11-07', {
      recordedAt: '2026-11-08T08:00:00Z',
      reverses: id(6203),
      reason: 'یک صفر زیادی زدم',
    }),
    movement(5, 'purchase', 50, '2026-11-07', { recordedAt: '2026-11-08T08:05:00Z', onHandWithout: 11.5 }),
    movement(6, 'count', 9, '2026-11-21', { used: 121, onHandWithout: 132.5 }),
    movement(7, 'purchase', 2.5, '2026-11-21', { onShelfAtCount: false, onHandWithout: 9 }),
  ],
};

/** A material nothing was written for yet. */
export const emptyStock = (materialId: string, unit: string): Schemas['MaterialStockDetails'] => ({
  materialId,
  unit,
  onHand: null,
  countedOn: null,
  boughtSince: 0,
  revision: 0,
  movements: [],
});

/** The stock once a purchase or a count is written, as the API answers it: enough for the page to show it. */
export function withMovement(
  before: Schemas['MaterialStockDetails'],
  row: { kind: 'purchase' | 'count'; amount: number; receivedOn?: string; onShelfAtCount?: boolean | null },
): Schemas['MaterialStockDetails'] {
  const n = before.revision + 1;
  const isCount = row.kind === 'count';
  const day = row.receivedOn ?? today;
  const inCount = before.countedOn !== null && (day < before.countedOn || row.onShelfAtCount === true);
  const bought = isCount ? 0 : before.boughtSince + (inCount ? 0 : row.amount);
  const counted = isCount ? row.amount : before.onHand === null ? null : before.onHand - before.boughtSince;
  const written = movement(50 + n, row.kind, row.amount, day, {
    unit: before.unit,
    recordedAt: now.toISOString(),
    onShelfAtCount: row.onShelfAtCount ?? null,
    used: isCount && before.onHand !== null ? before.onHand - row.amount : null,
    onHandWithout: before.onHand,
  });
  return {
    ...before,
    onHand: counted === null ? null : counted + bought,
    countedOn: isCount ? today : before.countedOn,
    boughtSince: bought,
    revision: n,
    movements: [...before.movements, written],
  };
}

/** The stock once a row is taken back: what the row itself said there would be. */
export function withTakenBack(
  before: Schemas['MaterialStockDetails'],
  movementId: string,
  reason: string,
): Schemas['MaterialStockDetails'] {
  const row = before.movements.find((each) => each.id === movementId)!;
  const back = movement(60 + before.revision, row.kind, row.amount, row.occurredOn, {
    unit: row.unit,
    recordedAt: now.toISOString(),
    reverses: row.id,
    reason,
  });
  return {
    ...before,
    onHand: row.onHandWithout,
    boughtSince: row.kind === 'purchase' ? 0 : before.boughtSince,
    revision: before.revision + 1,
    movements: [
      ...before.movements.map((each) => {
        if (each.id === row.id) {
          return { ...each, reversedBy: back.id, used: null };
        }

        // What was answered of a count is not said once it is taken back.
        return row.kind === 'count' && each.occurredOn === row.occurredOn ? { ...each, onShelfAtCount: null } : each;
      }),
      back,
    ],
  };
}

const number = (n: number, isActive = true): Schemas['LoginNumberDetails'] => ({
  id: id(1100 + n),
  mobileNumber: `09120000${String(n).padStart(3, '0')}`,
  isActive,
});

export const users: Schemas['StaffUserDetails'][] = [
  {
    id: owner.id,
    fullName: owner.fullName,
    role: 'owner',
    isActive: true,
    isOwnerAccount: true,
    loginNumbers: [number(1), number(2)],
    createdAt: '2026-11-15T05:00:00Z',
  },
  {
    id: id(2),
    fullName: 'پشتیبان سامانه',
    role: 'owner',
    isActive: true,
    isOwnerAccount: true,
    loginNumbers: [number(3)],
    createdAt: '2026-11-15T05:00:00Z',
  },
  {
    id: id(3),
    fullName: 'امیر کاظمی',
    role: 'manager',
    isActive: true,
    isOwnerAccount: false,
    loginNumbers: [number(4)],
    createdAt: '2026-11-16T06:00:00Z',
  },
  {
    id: id(4),
    fullName: 'لیلا رحیمی',
    role: 'operator',
    isActive: true,
    isOwnerAccount: false,
    loginNumbers: [number(5)],
    createdAt: '2026-11-16T06:05:00Z',
  },
  {
    id: id(5),
    fullName: 'کاوه شریفی',
    role: 'operator',
    isActive: false,
    isOwnerAccount: false,
    loginNumbers: [number(6, false)],
    createdAt: '2026-11-16T06:10:00Z',
  },
];

/** What the API answers to the new user the behaviour tests add (overlays.spec.ts). */
export const newUser: Schemas['StaffUserDetails'] = {
  id: id(6),
  fullName: 'نسرین اکبری',
  role: 'operator',
  isActive: true,
  isOwnerAccount: false,
  loginNumbers: [number(7)],
  createdAt: '2026-11-25T06:30:00Z',
};

/** The change history of contractor 2: made, corrected, an IBAN set and replaced, a stage ticked. */
export const contractorHistory: Schemas['HistoryPage'] = {
  saves: [
    {
      at: '2026-11-24T11:20:00Z',
      by: owner.fullName,
      changes: [
        { part: 'contractor', action: 'updated', label: null, fields: [{ name: 'iban', old: 'true', new: 'true' }] },
      ],
    },
    {
      at: '2026-11-22T08:45:00Z',
      by: 'لیلا رحیمی',
      changes: [
        { part: 'stage', action: 'created', label: fitting.name, fields: [] },
        {
          part: 'contractor',
          action: 'updated',
          label: null,
          fields: [{ name: 'mobileNumber', old: '09120000199', new: contractorDetails.mobileNumber }],
        },
      ],
    },
    {
      at: '2026-11-20T09:15:00Z',
      by: 'لیلا رحیمی',
      changes: [
        {
          part: 'contractor',
          action: 'created',
          label: null,
          fields: [
            { name: 'fullName', old: null, new: contractorDetails.fullName },
            { name: 'mobileNumber', old: null, new: '09120000199' },
            { name: 'iban', old: 'false', new: 'true' },
          ],
        },
        { part: 'stage', action: 'created', label: sewing.name, fields: [] },
      ],
    },
  ],
  before: null,
};

/**
 * Order 15, open, of model 101, not yet started: no work order issued from it, so its pieces are still
 * typed on its page (ADR 0003 point 11). Not on the orders list: the tests open it by its address.
 */
export const unstartedOrder: Schemas['ProductionOrderDetails'] = {
  ...order,
  id: id(9015),
  number: 15,
  isStarted: false,
  progress: {
    ordered: 250,
    cut: 250,
    sewn: 0,
    ready: null,
    parts: [body, handle, frontPocket].map((outside) => partProgress(outside, { given: 0, left: 250 })),
  },
};

/** Model 105, with no sizes and nothing more than its name: ordered as one number (ADR 0080). */
export const plainModel: Schemas['ProductDetails'] = {
  ...model,
  id: id(105),
  number: 105,
  name: 'ساک ورزشی',
  description: null,
  category: null,
  isInStore: false,
  sizes: [],
};

/** Order 16, open, of model 105, not yet started: one number, not a row per size. */
export const plainOrder: Schemas['ProductionOrderDetails'] = {
  ...unstartedOrder,
  id: id(9016),
  number: 16,
  revision: 1,
  product: orderModel(modelList[4]!),
  totalQuantity: 300,
  lines: [{ size: null, quantity: 300 }],
  progress: {
    ordered: 300,
    cut: null,
    sewn: 0,
    ready: null,
    parts: [partProgress(bodyOf105, { given: 0, left: 300 })],
  },
};

/** Order 12, open, of model 104, nothing of it given yet: the job contractor 2 is given (`jobs`). */
export const orderToGive: Schemas['ProductionOrderDetails'] = {
  ...unstartedOrder,
  id: orderList[2]!.id,
  number: orderList[2]!.number,
  product: orderModel(modelList[3]!),
  totalQuantity: 60,
  lines: [{ size: null, quantity: 60 }],
  progress: { ordered: 60, cut: null, sewn: 0, ready: null, parts: [partProgress(bodyOf104, { given: 0, left: 60 })] },
};

/** The detailed orders the sample API answers, by id. */
export const orders: Schemas['ProductionOrderDetails'][] = [order, unstartedOrder, plainOrder, orderToGive];

// Issuing work (task 2.9), to contractor 2, «علی رضایی», who sews and fits. The orders and parts
// agree with the list and with order 14: its body and handle are all given out, its front pocket
// has no rate yet (the rate card above), and his two work orders hold its body's rework and its
// handle's late pieces.
const orderOf = (listed: Schemas['ProductionOrderListItem']): Schemas['JobOrder'] => ({
  id: listed.id,
  number: listed.number,
});
const bodyOf102 = part(22, 'تنه', sewing);
const strapOf102 = part(23, 'بند', sewing);

export const jobs: Schemas['ContractorJobs'] = {
  contractor: { id: contractorDetails.id, fullName: contractorDetails.fullName, isActive: true },
  jobs: [
    {
      order: orderOf(orderList[2]!),
      product: orderModel(modelList[3]!),
      part: bodyOf104,
      piecesLeft: 60,
      hasRate: true,
    },
    {
      order: orderOf(orderList[1]!),
      product: orderModel(modelList[1]!),
      part: bodyOf102,
      piecesLeft: 120,
      hasRate: true,
    },
    {
      order: orderOf(orderList[1]!),
      product: orderModel(modelList[1]!),
      part: strapOf102,
      piecesLeft: 120,
      hasRate: false,
    },
    {
      order: orderOf(orderList[0]!),
      product: orderModel(modelList[0]!),
      part: frontPocket,
      piecesLeft: 100,
      hasRate: false,
    },
  ],
};

const workOrderContractor = (listed: ContractorItem): Schemas['WorkOrderContractor'] => ({
  id: listed.id,
  fullName: listed.fullName,
  isActive: listed.isActive,
});

const openWorkOrder = (
  number: number,
  outside: Schemas['PartSummary'],
  quantity: number,
  outstanding: number,
  dueOn: string,
  { reworkOutstanding = 0, isLate = false } = {},
): Schemas['OpenWorkOrder'] => ({
  id: id(3000 + number),
  number,
  productionOrder: { id: order.id, number: order.number, isClosed: false },
  product: order.product,
  part: outside,
  quantity,
  outstanding,
  reworkOutstanding,
  dueOn,
  isLate,
});

/** His work still out, the one due first at the top: the late handle, then the body with rework. */
export const openWorkOrders: Schemas['OpenWorkOrders'] = {
  contractor: jobs.contractor,
  workOrders: [
    openWorkOrder(28, handle, 120, 25, '2026-11-20', { isLate: true }),
    openWorkOrder(31, body, 100, 40, '2026-11-30', { reworkOutstanding: 10 }),
  ],
  finished: [openWorkOrder(24, body, 60, 0, '2026-11-18')],
};

/** Who has work (2.9b): contractor 2 with the three above, one all back, one switched off with work. */
const openWorkNumber = (number: number, outstanding: number, isLate = false): Schemas['OpenWorkNumber'] => ({
  id: id(3000 + number),
  number,
  outstanding,
  isLate,
});

export const openWork: Schemas['ContractorOpenWork'][] = [
  {
    contractor: workOrderContractor(contractorList[0]!),
    outstanding: 0,
    reworkOutstanding: 0,
    workOrders: [openWorkNumber(25, 0)],
  },
  {
    contractor: workOrderContractor(contractorList[1]!),
    outstanding: 65,
    reworkOutstanding: 10,
    workOrders: [openWorkNumber(24, 0), openWorkNumber(28, 25, true), openWorkNumber(31, 40)],
  },
  {
    contractor: workOrderContractor(contractorList[4]!),
    outstanding: 30,
    reworkOutstanding: 0,
    workOrders: [openWorkNumber(30, 30)],
  },
];

/** What the rate step shows for the body of order 12: the model's rate, his last rate, another's. */
export const issuing: Schemas['IssuingDetails'] = {
  piecesLeft: 60,
  modelRate: { amount: 420_000, startsOn: '2026-11-15' },
  lastToContractor: {
    contractor: workOrderContractor(contractorList[1]!),
    workOrderId: id(3022),
    workOrderNumber: 22,
    rate: 450_000,
    issuedAt: '2026-11-10T08:00:00Z',
  },
  lastToOthers: [
    {
      contractor: workOrderContractor(contractorList[0]!),
      workOrderId: id(3025),
      workOrderNumber: 25,
      rate: 420_000,
      issuedAt: '2026-11-18T09:30:00Z',
    },
  ],
};

/** The work order the issuing tests issue: 60 pieces of order 12's body, due in seven days. */
export const issuedWorkOrder: Schemas['WorkOrderDetails'] = {
  id: id(3032),
  number: 32,
  revision: 1,
  productionOrder: { id: orderList[2]!.id, number: orderList[2]!.number, isClosed: false },
  product: orderModel(modelList[3]!),
  part: bodyOf104,
  contractor: workOrderContractor(contractorList[1]!),
  quantity: 60,
  rate: 420_000,
  modelRate: 420_000,
  issuedAt: now.toISOString(),
  dueOn: '2026-12-02',
  isLate: false,
  accepted: 0,
  rejected: 0,
  outstanding: 60,
  reworkOutstanding: 0,
  takenBack: 0,
  isCancelled: false,
  settlement: null,
  movedFrom: null,
  deliveries: [],
};

type WorkOrderRow = Schemas['WorkOrderDeliveryDetails'];
const workOrderRow = (number: number, kind: WorkOrderRow['kind'], row: Partial<WorkOrderRow>): WorkOrderRow => ({
  id: id(3100 + number),
  number,
  kind,
  accepted: 0,
  rework: 0,
  rejected: 0,
  takenBack: 0,
  recordedAt: `2026-11-2${String(number)}T08:30:00Z`,
  reverses: null,
  reversedBy: null,
  movedTo: null,
  reason: null,
  ...row,
});

/**
 * Work order 31 (2.9b), as the open work lists it: 100 bodies at another rate than the model's, a
 * check typed wrong and corrected, ten pieces moved to someone else, 40 still with him, 10 of them
 * back for rework.
 */
export const workOrder: Schemas['WorkOrderDetails'] = {
  ...issuedWorkOrder,
  id: id(3031),
  number: 31,
  revision: 4,
  productionOrder: { id: order.id, number: order.number, isClosed: false },
  product: order.product,
  part: body,
  quantity: 100,
  rate: 450_000,
  modelRate: 420_000,
  issuedAt: '2026-11-18T08:00:00Z',
  dueOn: '2026-11-30',
  accepted: 45,
  rejected: 5,
  outstanding: 40,
  reworkOutstanding: 10,
  takenBack: 10,
  deliveries: [
    workOrderRow(1, 'check', { accepted: 50, rework: 10, reversedBy: 2 }),
    workOrderRow(2, 'reversal', {
      accepted: 50,
      rework: 10,
      reverses: 1,
      reason: 'پنج تا خراب را سالم زده بودیم.',
    }),
    workOrderRow(3, 'check', { accepted: 45, rework: 10, rejected: 5, recordedAt: '2026-11-22T08:30:00Z' }),
    workOrderRow(4, 'move', {
      takenBack: 10,
      movedTo: { id: id(3032), number: 32, contractor: workOrderContractor(contractorList[0]!) },
    }),
  ],
};

/** A delivery recorded on it, as the API answers it: one more row, its counts, the next revision. */
export function delivered(
  from: Schemas['WorkOrderDetails'],
  counts: { accepted: number; rework: number; rejected: number },
): Schemas['WorkOrderDetails'] {
  const brought = counts.accepted + counts.rework + counts.rejected;
  return {
    ...from,
    revision: from.revision + 1,
    accepted: from.accepted + counts.accepted,
    rejected: from.rejected + counts.rejected,
    outstanding: from.outstanding - counts.accepted - counts.rejected,
    reworkOutstanding: from.reworkOutstanding - Math.min(from.reworkOutstanding, brought) + counts.rework,
    deliveries: [
      ...from.deliveries,
      workOrderRow(from.deliveries.length + 1, 'check', { ...counts, recordedAt: now.toISOString() }),
    ],
  };
}

/** A check of it corrected, as the API answers it: its reversal, and the right counts when there are any. */
export function corrected(
  from: Schemas['WorkOrderDetails'],
  deliveryId: string,
  reason: string,
  counts: { accepted: number; rework: number; rejected: number },
): Schemas['WorkOrderDetails'] {
  const wrong = from.deliveries.find((row) => row.id === deliveryId)!;
  const at = from.deliveries.length + 1;
  const reversal = workOrderRow(at, 'reversal', {
    accepted: wrong.accepted,
    rework: wrong.rework,
    rejected: wrong.rejected,
    reverses: wrong.number,
    reason,
    recordedAt: now.toISOString(),
  });
  const takenBack: Schemas['WorkOrderDetails'] = {
    ...from,
    accepted: from.accepted - wrong.accepted,
    rejected: from.rejected - wrong.rejected,
    outstanding: from.outstanding + wrong.accepted + wrong.rejected,
    reworkOutstanding: 0,
    deliveries: [...from.deliveries.map((row) => (row.id === deliveryId ? { ...row, reversedBy: at } : row)), reversal],
  };
  const none = counts.accepted + counts.rework + counts.rejected === 0;
  return none ? { ...takenBack, revision: from.revision + 1 } : delivered(takenBack, counts);
}

/**
 * What the rate question shows for the body of order 14 when work order 31's pieces are moved to
 * contractor 1: the model's rate, her last rate, and his own.
 */
export const movingRates: Schemas['IssuingDetails'] = {
  piecesLeft: 0,
  modelRate: { amount: 420_000, startsOn: '2026-11-15' },
  lastToContractor: issuing.lastToOthers[0]!,
  lastToOthers: [
    {
      contractor: workOrder.contractor,
      workOrderId: workOrder.id,
      workOrderNumber: workOrder.number,
      rate: workOrder.rate,
      issuedAt: workOrder.issuedAt,
    },
  ],
};

/** Pieces of it moved to contractor 1, as the API answers it: the untouched ones first (ADR 0036). */
export function moved(from: Schemas['WorkOrderDetails'], quantity: number): Schemas['WorkOrderDetails'] {
  const outstanding = from.outstanding - quantity;
  return {
    ...from,
    revision: from.revision + 1,
    takenBack: from.takenBack + quantity,
    outstanding,
    reworkOutstanding: Math.min(from.reworkOutstanding, outstanding),
    deliveries: [
      ...from.deliveries,
      workOrderRow(from.deliveries.length + 1, 'move', {
        takenBack: quantity,
        movedTo: { id: id(3033), number: 33, contractor: workOrderContractor(contractorList[0]!) },
        recordedAt: now.toISOString(),
      }),
    ],
  };
}

/** It cancelled, as the API answers it: every piece still out taken back, with the reason. */
export function cancelled(from: Schemas['WorkOrderDetails'], reason: string): Schemas['WorkOrderDetails'] {
  return {
    ...from,
    revision: from.revision + 1,
    takenBack: from.takenBack + from.outstanding,
    outstanding: 0,
    reworkOutstanding: 0,
    isCancelled: true,
    deliveries: [
      ...from.deliveries,
      workOrderRow(from.deliveries.length + 1, 'cancellation', {
        takenBack: from.outstanding,
        reason,
        recordedAt: now.toISOString(),
      }),
    ],
  };
}

type Entry = Schemas['LedgerEntryDetails'];
const accountEntry = (n: number, kind: Entry['kind'], amount: number, entry: Partial<Entry> = {}): Entry => ({
  id: id(4000 + n),
  kind,
  amount,
  recordedAt: `2026-11-2${String(n)}T09:00:00Z`,
  reverses: null,
  reversedBy: null,
  reason: null,
  payLine: null,
  transfer: null,
  workOrder: null,
  ...entry,
});

const credited = (of: Schemas['WorkOrderDetails']): Entry['workOrder'] => ({ id: of.id, number: of.number });

/** The workshop's bank account its payments leave (7.1c). */
const melat = { id: id(7001), name: 'ملت کارگاه' };

/** A transfer to his IBAN; one recorded before 7.1c says no account of the workshop's. */
const sentTo = (
  paidOn: string,
  bankReference: string | null,
  fromAccount: Schemas['PaymentAccount'] | null = null,
): Entry['transfer'] => ({
  paidOn,
  maskedIban: contractorDetails.maskedIban ?? '',
  bankReference,
  fromAccount,
});

type Unsettled = Schemas['UnsettledWorkOrder'];

/** What a work order sews, as the account names it (task 2.10b). */
const jobOf = (listed: Schemas['ProductListItem'], of: Schemas['PartSummary']) => ({
  product: { id: listed.id, number: listed.number, name: listed.name },
  part: { id: of.id, name: of.name },
});

/** Work order 31 in his list of unsettled ones: 40 pieces still with him, 10 of them out for rework. */
const unsettled31: Unsettled = {
  id: workOrder.id,
  number: workOrder.number,
  ...jobOf(modelList[0]!, body),
  revision: workOrder.revision,
  accepted: workOrder.accepted,
  rejected: workOrder.rejected,
  rate: workOrder.rate,
  work: workOrder.accepted * workOrder.rate,
  outstanding: workOrder.outstanding,
  reworkOutstanding: workOrder.reworkOutstanding,
  isSettleable: false,
};

/**
 * Contractor 2's account: an advance typed with a zero too many and taken back, the right one; the pay of
 * work order 31's check, a credit of it taken back, the right one in its place, and another work
 * order's credit, which its page leaves out; a deduction, and a payment with the bank's number. Work
 * order 31 is his one unsettled work order, and it cannot be settled yet.
 */
export const account: Schemas['ContractorAccount'] = {
  contractor: {
    id: contractorDetails.id,
    fullName: contractorDetails.fullName,
    isActive: true,
    maskedIban: contractorDetails.maskedIban,
  },
  balance: 5_000_000,
  revision: 9,
  reworkOutstanding: 10,
  entries: [
    accountEntry(51, 'advance', -50_000_000, {
      recordedAt: '2026-11-18T09:00:00Z',
      transfer: sentTo('2026-11-18', null),
      reversedBy: id(4052),
    }),
    accountEntry(52, 'advance', 50_000_000, {
      recordedAt: '2026-11-18T09:20:00Z',
      reason: 'یک صفر اضافه بود',
      reverses: id(4051),
    }),
    accountEntry(53, 'advance', -5_000_000, {
      recordedAt: '2026-11-18T09:25:00Z',
      transfer: sentTo('2026-11-18', null),
    }),
    accountEntry(1, 'work', 20_250_000, {
      payLine: {
        workOrderId: workOrder.id,
        workOrderNumber: workOrder.number,
        deliveryNumber: 3,
        pieces: workOrder.accepted,
        rate: workOrder.rate,
      },
    }),
    accountEntry(2, 'credit', 13_500_000, {
      reason: 'نرخ را کم نوشته بودیم',
      workOrder: credited(workOrder),
      reversedBy: id(4003),
    }),
    accountEntry(3, 'credit', -13_500_000, { reason: 'یک صفر اضافه بود', reverses: id(4002) }),
    accountEntry(4, 'credit', 1_350_000, { reason: 'نرخ را کم نوشته بودیم', workOrder: credited(workOrder) }),
    accountEntry(5, 'credit', 800_000, {
      recordedAt: '2026-11-24T11:00:00Z',
      reason: 'دو تکه سالم را خراب زده بودیم',
      workOrder: { id: id(3024), number: 24 },
    }),
    accountEntry(54, 'deduction', -400_000, {
      recordedAt: '2026-11-25T05:40:00Z',
      reason: '۲ تکهٔ خراب برگهٔ کار ۱۹',
    }),
    accountEntry(55, 'payment', -12_000_000, {
      recordedAt: '2026-11-25T06:10:00Z',
      transfer: sentTo('2026-11-24', '140509031200457', melat),
    }),
  ],
  unsettledWorkOrders: [unsettled31],
  settlements: [],
};

/** An entry typed in it, as the API answers it: the account with one entry more, on the next revision. */
export function withEntry(
  from: Schemas['ContractorAccount'],
  kind: Entry['kind'],
  amount: number,
  entry: Partial<Entry> = {},
): Schemas['ContractorAccount'] {
  const added = accountEntry(100 + from.entries.length, kind, amount, { recordedAt: now.toISOString(), ...entry });
  return {
    ...from,
    balance: from.balance + amount,
    revision: from.revision + 1,
    entries: [
      ...from.entries.map((each) => (each.id === added.reverses ? { ...each, reversedBy: added.id } : each)),
      added,
    ],
  };
}

/** A credit recorded in it (ADR 0041). */
export const withCredit = (
  from: Schemas['ContractorAccount'],
  credit: { workOrderId: string; amount: number; reason: string },
) =>
  withEntry(from, 'credit', credit.amount, {
    reason: credit.reason,
    workOrder: { id: credit.workOrderId, number: workOrder.number },
  });

/** A check's pay in the account (ADR 0038), of a work order the samples do not open. */
const workEntry = (n: number, workOrderNumber: number, pieces: number, rate: number, recordedAt: string): Entry =>
  accountEntry(n, 'work', pieces * rate, {
    recordedAt,
    payLine: { workOrderId: id(3000 + workOrderNumber), workOrderNumber, deliveryNumber: 1, pieces, rate },
  });

/** A work order of his all back and checked, ready to be settled. */
const finished = (
  number: number,
  job: ReturnType<typeof jobOf>,
  counts: { revision: number; accepted: number; rejected: number; rate: number },
): Unsettled => ({
  id: id(3000 + number),
  number,
  ...job,
  ...counts,
  work: counts.accepted * counts.rate,
  outstanding: 0,
  reworkOutstanding: 0,
  isSettleable: true,
});

const settlingEntries = [
  ...account.entries,
  workEntry(60, 29, 60, 120_000, '2026-11-19T10:00:00Z'),
  workEntry(61, 33, 30, 100_000, '2026-11-23T12:00:00Z'),
  workEntry(62, 35, 18, 150_000, '2026-11-25T06:20:00Z'),
].sort((a, b) => a.recordedAt.localeCompare(b.recordedAt));

const balanceUpTo = (moment: string) =>
  settlingEntries.filter((entry) => entry.recordedAt <= moment).reduce((sum, entry) => sum + entry.amount, 0);

/**
 * His account once settling has started (task 2.10b, ADR 0040): work order 29 settled on 28 Aban, the
 * pay of 33 and 35 come since, both all back and checked, and 31 still with pieces out.
 */
export const settling: Schemas['ContractorAccount'] = {
  ...account,
  balance: balanceUpTo(now.toISOString()),
  entries: settlingEntries,
  unsettledWorkOrders: [
    unsettled31,
    finished(33, jobOf(modelList[1]!, bodyOf102), { revision: 2, accepted: 30, rejected: 0, rate: 100_000 }),
    finished(35, jobOf(modelList[3]!, bodyOf104), { revision: 3, accepted: 18, rejected: 2, rate: 150_000 }),
  ],
  settlements: [
    {
      id: id(5007),
      number: 7,
      recordedAt: '2026-11-19T12:00:00Z',
      work: 7_200_000,
      balance: balanceUpTo('2026-11-19T12:00:00Z'),
      workOrders: [
        { id: id(3029), number: 29, ...jobOf(modelList[0]!, handle), pieces: 60, rate: 120_000, work: 7_200_000 },
      ],
    },
  ],
};

/** The longest reason the API takes (200 characters), with places to break. */
export const longestReason = 'دو تکهٔ خراب برگهٔ کار ۱۹ که دیر رسید و دوباره بریده شد؛ '.repeat(5).slice(0, 200);

const busyEntries = [
  ...settlingEntries,
  workEntry(63, 36, 40, 90_000, '2026-11-20T07:00:00Z'),
  workEntry(64, 37, 25, 110_000, '2026-11-20T11:30:00Z'),
  accountEntry(65, 'advance', -3_000_000, {
    recordedAt: '2026-11-21T06:00:00Z',
    transfer: sentTo('2026-11-21', '140508301100982'),
  }),
  workEntry(66, 36, 35, 90_000, '2026-11-22T07:15:00Z'),
  workEntry(67, 38, 50, 75_000, '2026-11-22T13:00:00Z'),
  accountEntry(68, 'deduction', -250_000, { recordedAt: '2026-11-23T08:00:00Z', reason: longestReason }),
  workEntry(69, 37, 20, 110_000, '2026-11-24T07:00:00Z'),
  workEntry(70, 38, 45, 75_000, '2026-11-24T12:30:00Z'),
  accountEntry(71, 'payment', -8_000_000, {
    recordedAt: '2026-11-24T14:00:00Z',
    transfer: sentTo('2026-11-24', '140509031400126'),
  }),
].sort((a, b) => a.recordedAt.localeCompare(b.recordedAt));

/**
 * His account in a busy month (task 2.10c): settling's, with nine entries more since settlement 7, eighteen
 * in all, among them a deduction with the longest reason, an entry taken back and its reversal, and two
 * transfers with the bank's number. Its statement takes two pages.
 */
export const busyMonth: Schemas['ContractorAccount'] = {
  ...settling,
  balance: busyEntries.reduce((sum, entry) => sum + entry.amount, 0),
  entries: busyEntries,
};

const settledOn = settling.settlements[0]!.recordedAt;
const onePageEntries = [
  ...busyEntries.filter((entry) => entry.recordedAt <= settledOn),
  ...busyEntries.filter((entry) => entry.recordedAt > settledOn).slice(0, 10),
];

/**
 * The same month cut at ten entries since settlement 7, the longest reason and the entry taken back with its
 * reversal among them: what a statement on one page holds (the roadmap's check of 2.10c, ADR 0040 point 37).
 */
export const onePage: Schemas['ContractorAccount'] = {
  ...settling,
  balance: onePageEntries.reduce((sum, entry) => sum + entry.amount, 0),
  entries: onePageEntries,
};

/**
 * A settlement of the work orders given, as the API answers it: they leave the unsettled list and make
 * the next settlement, its work theirs and its balance the account's; nothing is written to the account.
 */
export function settled(from: Schemas['ContractorAccount'], ids: readonly string[]): Schemas['ContractorAccount'] {
  const closing = from.unsettledWorkOrders.filter((each) => ids.includes(each.id));
  const number = Math.max(0, ...from.settlements.map((each) => each.number)) + 1;
  return {
    ...from,
    unsettledWorkOrders: from.unsettledWorkOrders.filter((each) => !ids.includes(each.id)),
    settlements: [
      ...from.settlements,
      {
        id: id(5000 + number),
        number,
        recordedAt: now.toISOString(),
        work: closing.reduce((sum, each) => sum + each.work, 0),
        balance: from.balance,
        workOrders: closing.map((each) => ({
          id: each.id,
          number: each.number,
          product: each.product,
          part: each.part,
          pieces: each.accepted,
          rate: each.rate,
          work: each.work,
        })),
      },
    ],
  };
}

// The contractors' reports (2.11b, ADR 0043), as the API answers them on the frozen day (2026-11-25).

const reportContractor = (listed: ContractorItem): Schemas['ReportContractor'] => ({
  id: listed.id,
  fullName: listed.fullName,
  isActive: listed.isActive,
});

const workOrderOut = (
  number: number,
  holder: ContractorItem,
  outside: Schemas['PartSummary'],
  given: number,
  outstanding: number,
  dueOn: string,
  daysLate: number,
  reworkOutstanding = 0,
): Schemas['WorkOrderOut'] => ({
  id: id(3000 + number),
  number,
  contractor: reportContractor(holder),
  product: { id: order.product.id, number: order.product.number, name: order.product.name },
  part: { id: outside.id, name: outside.name },
  given,
  outstanding,
  reworkOutstanding,
  dueOn,
  daysLate,
});

/**
 * Every work order with pieces out, as the API orders them: the late ones first, the most days late at
 * the top (the handle five days late, then one held by a switched-off contractor), then the rest by
 * their due day (31 with its rework, then the front pockets).
 */
export const workOut: Schemas['WorkOrderOut'][] = [
  workOrderOut(28, contractorList[1]!, handle, 120, 25, '2026-11-20', 5),
  workOrderOut(30, contractorList[4]!, body, 30, 30, '2026-11-23', 2),
  workOrderOut(31, contractorList[1]!, body, 100, 40, '2026-11-30', 0, 10),
  workOrderOut(33, contractorList[0]!, frontPocket, 80, 80, '2026-12-02', 0),
];

const owing = [
  { contractor: reportContractor(contractorList[0]!), balance: 12_350_000 },
  // The same as his account's page says.
  { contractor: reportContractor(contractorList[1]!), balance: account.balance },
  { contractor: reportContractor(contractorList[4]!), balance: 3_000_000 },
  // An advance larger than his work: his debt, last.
  { contractor: reportContractor(contractorList[3]!), balance: -7_500_000 },
];

/** The accounts not square, the most owed first, and the workshop's two sides added up apart. */
export const balances: Schemas['ContractorBalances'] = {
  owedByWorkshop: owing.reduce((sum, row) => sum + Math.max(0, row.balance), 0),
  owedToWorkshop: owing.reduce((sum, row) => sum + Math.max(0, -row.balance), 0),
  contractors: owing,
};

const checked = (holder: ContractorItem, accepted: number, rework: number, rejected: number) => ({
  contractor: reportContractor(holder),
  accepted,
  rework,
  rejected,
  finished: accepted + rejected,
});

/**
 * The checks over all time, the worst first: a switched-off contractor with most of his work sent back,
 * one with a share of each, one so good both shares are under one percent, and one with nothing finished
 * yet, last.
 */
export const quality: Schemas['ContractorQuality'][] = [
  checked(contractorList[4]!, 40, 30, 10),
  checked(contractorList[1]!, 180, 25, 5),
  checked(contractorList[0]!, 600, 2, 1),
  checked(contractorList[3]!, 0, 6, 0),
];

// The owner's SMS page (10.1d, ADR 0055). The groups in the API's order: the work on and never
// turned, the money switched off yesterday by the owner, the late work turned back on.
export const smsGroups: Schemas['SmsGroupDetails'][] = [
  {
    group: 'contractor_work',
    isOn: true,
    kinds: ['work_order_issued', 'delivery_checked', 'check_corrected', 'work_order_cancelled'],
    lastChange: null,
  },
  {
    group: 'contractor_money',
    isOn: false,
    kinds: ['payment', 'advance', 'deduction', 'credit', 'entry_reversed'],
    lastChange: { at: '2026-11-24T13:30:00Z', by: owner.fullName },
  },
  {
    group: 'late',
    isOn: true,
    kinds: ['work_order_late', 'late_summary'],
    lastChange: { at: '2026-11-22T05:45:00Z', by: owner.fullName },
  },
];

type SentSmsItem = Schemas['SentSmsListItem'];
const sentSmsItem = (
  n: number,
  to: { fullName: string; mobileNumber: string } | string,
  kind: string,
  group: string,
  queuedAt: string,
  text: string,
  where: Partial<SentSmsItem>,
): SentSmsItem => ({
  id: id(7100 + n),
  queuedAt,
  mobileNumber: typeof to === 'string' ? to : to.mobileNumber,
  recipient: typeof to === 'string' ? null : to.fullName,
  kind,
  group,
  text,
  state: 'delivered',
  attempts: 1,
  nextAttemptAt: null,
  sentAt: queuedAt,
  failure: null,
  deliveryCode: null,
  ...where,
});

const manager = { fullName: users[2]!.fullName, mobileNumber: users[2]!.loginNumbers[0]!.mobileNumber };

/**
 * The messages sent, the newest first, one in each state the list can show, worded as `SmsTexts`
 * words them: a check just queued, a new work order tried again, a cancellation on its way, the
 * manager's summary delivered, a late work order its contractor blocked, a payment delivered, a
 * deduction to a number nobody has now that the provider refused, an advance given up after a day
 * with no credit, and a credit whose delivery the provider no longer knows.
 */
export const sentSms: SentSmsItem[] = [
  sentSmsItem(
    1,
    contractorList[1]!,
    'delivery_checked',
    'contractor_work',
    '2026-11-25T06:29:55Z',
    'یلفان، تحویل برگهٔ کار ۳۱:\n۳۸ سالم، ۲ تعمیر\nمزد ۱۷٬۱۰۰٬۰۰۰ ریال\nلغو11',
    { state: 'queued', attempts: 0, sentAt: null },
  ),
  sentSmsItem(
    2,
    contractorList[0]!,
    'work_order_issued',
    'contractor_work',
    '2026-11-25T06:18:00Z',
    'یلفان: برگهٔ کار ۳۳ برای شما نوشته شد.\n۶۰ تکه، برگشت تا ۱۵ آذر\nلغو11',
    { state: 'retrying', attempts: 2, sentAt: null, failure: 'timeout', nextAttemptAt: '2026-11-25T06:50:00Z' },
  ),
  sentSmsItem(
    3,
    contractorList[3]!,
    'work_order_cancelled',
    'contractor_work',
    '2026-11-25T06:10:00Z',
    'یلفان: برگهٔ کار ۲۹ باطل شد.\napp.yalfan.ir\nلغو11',
    { state: 'onItsWay' },
  ),
  sentSmsItem(
    4,
    manager,
    'late_summary',
    'late',
    '2026-11-25T05:30:00Z',
    'یلفان: ۳ برگهٔ کار از روز برگشت گذشته است.\npanel.yalfan.ir\nلغو11',
    { deliveryCode: '10' },
  ),
  sentSmsItem(
    5,
    contractorList[2]!,
    'work_order_late',
    'late',
    '2026-11-25T05:30:00Z',
    'یلفان: روز برگشت برگهٔ کار ۲۸ گذشته است.\n۲۰ تکه هنوز پیش شماست.\nلغو11',
    { state: 'notDelivered', deliveryCode: '14' },
  ),
  sentSmsItem(
    6,
    contractorList[1]!,
    'payment',
    'contractor_money',
    '2026-11-24T12:00:00Z',
    'یلفان: ۱۸٬۰۰۰٬۰۰۰ ریال به شبای شما واریز شد.\nلغو11',
    { deliveryCode: '10' },
  ),
  sentSmsItem(
    7,
    '09120000199',
    'deduction',
    'contractor_money',
    '2026-11-24T09:40:00Z',
    'یلفان: ۵۰۰٬۰۰۰ ریال از حساب شما کسر شد.\nدلیلش: app.yalfan.ir\nلغو11',
    { state: 'failed', failure: '411' },
  ),
  sentSmsItem(
    8,
    contractorList[3]!,
    'advance',
    'contractor_money',
    '2026-11-23T08:00:00Z',
    'یلفان: ۵٬۰۰۰٬۰۰۰ ریال مساعده به شبای شما واریز شد.\nلغو11',
    { state: 'failed', attempts: 27, sentAt: '2026-11-24T08:00:00Z', failure: '418' },
  ),
  sentSmsItem(
    9,
    contractorList[0]!,
    'credit',
    'contractor_money',
    '2026-11-22T07:15:00Z',
    'یلفان: ۴۵۰٬۰۰۰ ریال کم‌پرداخت برگهٔ کار ۲۴ به حساب شما اضافه شد.\nلغو11',
    { state: 'unknown', deliveryCode: '100' },
  ),
];

/** A question the search box does not find, as people say it, and what the assistant makes of it (ADR 0092). */
export const asked = {
  question: 'دوزنده مریض شده نمیتونه بدوزه',
  answer: {
    pieces: ['move-work', 'receive-work'],
    answer: 'می‌توانید کاری را که دستش مانده از او بگیرید و به کنتراتی دیگری بدهید.',
  } satisfies Schemas['HowToAnswer'],
};

type MoneyRow = Schemas['MoneyMovementDetails'];
type MoneyKind = MoneyRow['kind'];

export type ExpenseKind = Schemas['ExpenseCategoryKind'];

const expenseCategory = (
  n: number,
  name: string,
  more: Partial<Schemas['ExpenseCategoryDetails']> = {},
): Schemas['ExpenseCategoryDetails'] => ({
  id: id(7300 + n),
  name,
  kind: 'expense',
  isActive: true,
  reminderDay: null,
  remindedSince: null,
  ...more,
});

/** Paid every month, from this day of it, as was said the day the accounts were added (7.3c). */
const everyMonth = (reminderDay: number) => ({ reminderDay, remindedSince: '2026-11-14' });

/**
 * What the workshop's money goes on (7.3, ADR 0096), in the order they were made: the ones it starts with, one off. Three
 * come every month: this month's bills are recorded, its rent is not, and neither are the wages of the month before.
 */
export const expenseCategories = [
  expenseCategory(1, 'اجاره', everyMonth(1)),
  expenseCategory(2, 'قبض‌ها', everyMonth(3)),
  expenseCategory(3, 'خرید پارچه و وسایل'),
  expenseCategory(4, 'دستمزد کارگران', everyMonth(28)),
  expenseCategory(5, 'تعمیر چرخ'),
  expenseCategory(6, 'کرایه و حمل'),
  expenseCategory(7, 'کارمزد بانک', { isActive: false }),
  expenseCategory(8, 'متفرقه', { kind: 'other' }),
  expenseCategory(9, 'برداشت شخصی', { kind: 'personal' }),
];

/** A category just added. */
export const newExpenseCategory = (name: string) => expenseCategory(10, name);

/** What a row says of its category. */
const goesOn = (name: string) => {
  const found = expenseCategories.find((each) => each.name === name)!;
  return { expenseCategory: { id: found.id, name } };
};

/** One of the workshop's own accounts as the sample API keeps it: what is in it is its rows added up (ADR 0093). */
export interface SampleMoneyAccount {
  id: string;
  name: string;
  kind: Schemas['MoneyAccountKind'];
  isActive: boolean;
  openedOn: string;
  /** In the order they were written; the API answers the last first. */
  rows: MoneyRow[];
}

const till = { id: id(7002), name: 'صندوق' };
const saman = { id: id(7003), name: 'سامان ۴۵۲۱' };

const moneyRow = (
  n: number,
  number: number,
  kind: MoneyKind,
  amount: number,
  occurredOn: string,
  more: Partial<MoneyRow> = {},
): MoneyRow => ({
  id: id(7100 + n),
  number,
  kind,
  amount,
  occurredOn,
  recordedAt: `${occurredOn}T08:00:00Z`,
  reason: null,
  otherAccount: null,
  payment: null,
  expenseCategory: null,
  reverses: null,
  reversedBy: null,
  ...more,
});

/**
 * The workshop's own accounts (7.1b, ADR 0093): a bank account with a row of each kind, one of them taken back and
 * written again a day late, and the payment contractor 2's account shows (7.1c); the cash, with the other sides of its transfers; one below zero, whose opening balance was
 * never written; and an old one switched off.
 */
export const moneyAccounts: SampleMoneyAccount[] = [
  {
    ...melat,
    kind: 'bank',
    isActive: true,
    openedOn: '2026-11-14',
    rows: [
      moneyRow(1, 1, 'opening', 850_000_000, '2026-11-14'),
      moneyRow(2, 2, 'in', 240_000_000, '2026-11-16', { reason: 'فروش ۴۰ کوله' }),
      moneyRow(3, 3, 'transfer', -50_000_000, '2026-11-17', { otherAccount: till }),
      moneyRow(4, 4, 'out', -180_000_000, '2026-11-18', {
        ...goesOn('اجاره'),
        reason: 'آبان',
        reversedBy: id(7105),
      }),
      moneyRow(5, 5, 'out', 180_000_000, '2026-11-18', {
        ...goesOn('اجاره'),
        recordedAt: '2026-11-19T08:00:00Z',
        reason: 'یک صفر زیادی زدم',
        reverses: id(7104),
      }),
      moneyRow(6, 6, 'out', -18_000_000, '2026-11-18', {
        ...goesOn('اجاره'),
        recordedAt: '2026-11-19T08:05:00Z',
        reason: 'آبان',
      }),
      moneyRow(7, 7, 'out', -126_500_000, '2026-11-22', {
        ...goesOn('خرید پارچه و وسایل'),
        reason: 'برزنت',
      }),
      moneyRow(8, 8, 'transfer', 20_000_000, '2026-11-24', { otherAccount: till }),
      moneyRow(9, 9, 'payment', -12_000_000, '2026-11-24', {
        recordedAt: '2026-11-25T06:10:00Z',
        payment: {
          contractorId: contractorDetails.id,
          fullName: contractorDetails.fullName,
          kind: 'payment',
          bankReference: '140509031200457',
        },
      }),
    ],
  },
  {
    ...till,
    kind: 'cash',
    isActive: true,
    openedOn: '2026-11-14',
    rows: [
      moneyRow(11, 1, 'opening', 12_000_000, '2026-11-14'),
      moneyRow(12, 2, 'transfer', 50_000_000, '2026-11-17', { otherAccount: melat }),
      moneyRow(13, 3, 'out', -4_350_000, '2026-11-23', { ...goesOn('متفرقه'), reason: 'ناهار کارگاه' }),
      moneyRow(14, 4, 'transfer', -20_000_000, '2026-11-24', { otherAccount: melat }),
    ],
  },
  {
    ...saman,
    kind: 'bank',
    isActive: true,
    openedOn: '2026-11-21',
    rows: [moneyRow(21, 1, 'out', -2_000_000, '2026-11-23', { ...goesOn('قبض‌ها') })],
  },
  { id: id(7004), name: 'صادرات قدیم', kind: 'bank', isActive: false, openedOn: '2026-11-14', rows: [] },
];

/** An account just added, with nothing in it yet. */
export const newMoneyAccount = (name: string, kind: Schemas['MoneyAccountKind']): SampleMoneyAccount => ({
  id: id(7005),
  name,
  kind,
  isActive: true,
  openedOn: today,
  rows: [],
});

const summed = (rows: readonly MoneyRow[]) => rows.reduce((sum, row) => sum + row.amount, 0);

/** An account as the API answers it. */
export const moneyDetails = ({ rows, ...account }: SampleMoneyAccount): Schemas['MoneyAccountDetails'] => ({
  ...account,
  openingBalance: summed(rows.filter((row) => row.kind === 'opening')),
  balance: summed(rows),
  revision: rows.at(-1)?.number ?? 0,
});

/** What the money of the accounts went on between two days, both counted, added up as the API does (7.3b, ADR 0096). */
export function spending(accounts: readonly SampleMoneyAccount[], from: string, to: string): Schemas['Spending'] {
  const rows = accounts
    .flatMap((account) => account.rows)
    .filter((row) => row.occurredOn >= from && row.occurredOn <= to);
  const spent = (which: (row: MoneyRow) => boolean) => -summed(rows.filter(which));
  const categories = expenseCategories
    .map(({ id, name, kind }) => ({ id, name, kind, amount: spent((row) => row.expenseCategory?.id === id) }))
    .filter(({ amount }) => amount !== 0)
    .sort((a, b) => b.amount - a.amount);
  const contractors = spent((row) => row.kind === 'payment');
  const uncategorised = spent((row) => row.kind === 'out' && row.expenseCategory === null);
  return {
    recordedSince: accounts.map(({ openedOn }) => openedOn).sort()[0] ?? null,
    contractors,
    categories,
    uncategorised,
    total: categories.reduce(
      (sum, { kind, amount }) => sum + (kind === 'personal' ? 0 : amount),
      contractors + uncategorised,
    ),
  };
}

/** Two whole months of a workshop at work, with what the owner took in each: the later one, and the one before it. */
export const spendingMonths = (() => {
  const month = (contractors: number, amounts: Record<string, number>): Schemas['Spending'] => {
    const categories = expenseCategories.flatMap(({ id, name, kind }) =>
      name in amounts ? [{ id, name, kind, amount: amounts[name]! }] : [],
    );
    return {
      recordedSince: '2026-07-01',
      contractors,
      categories,
      uncategorised: 0,
      total: categories.reduce((sum, { kind, amount }) => sum + (kind === 'personal' ? 0 : amount), contractors),
    };
  };
  return {
    month: month(420_000_000, {
      اجاره: 80_000_000,
      قبض‌ها: 9_350_000,
      'خرید پارچه و وسایل': 512_500_000,
      'دستمزد کارگران': 250_000_000,
      'کارمزد بانک': 185_000,
      'برداشت شخصی': 100_000_000,
    }),
    before: month(385_000_000, {
      اجاره: 80_000_000,
      قبض‌ها: 12_200_000,
      'خرید پارچه و وسایل': 150_000_000,
      'دستمزد کارگران': 250_000_000,
      'تعمیر چرخ': 14_000_000,
      'کارمزد بانک': 210_000,
      'برداشت شخصی': 50_000_000,
    }),
  };
})();

/** Those a contractor's payment can leave, as the API answers them: the banks in use, and the last payment's (7.1c). */
export const paymentAccounts = (accounts: readonly SampleMoneyAccount[]): Schemas['PaymentAccounts'] => ({
  accounts: accounts
    .filter((account) => account.kind === 'bank' && account.isActive)
    .map((account) => ({ id: account.id, name: account.name })),
  lastPaidFrom: melat.id,
});

/** The accounts once a row is written in one, and the other side of a transfer in the other. */
export function withMoneyRow(
  accounts: SampleMoneyAccount[],
  accountId: string,
  row: {
    kind: MoneyKind;
    amount: number;
    occurredOn: string;
    reason?: string | null;
    toAccountId?: string;
    expenseCategory?: MoneyRow['expenseCategory'];
  },
): SampleMoneyAccount[] {
  const from = accounts.find((each) => each.id === accountId)!;
  const to = accounts.find((each) => each.id === row.toAccountId);
  const made = accounts.reduce((count, each) => count + each.rows.length, 0) + 50;
  const written = (n: number, account: SampleMoneyAccount, amount: number, other?: SampleMoneyAccount) => ({
    ...account,
    rows: [
      ...account.rows,
      moneyRow(n, moneyDetails(account).revision + 1, row.kind, amount, row.occurredOn, {
        recordedAt: now.toISOString(),
        reason: row.reason ?? null,
        expenseCategory: row.expenseCategory ?? null,
        otherAccount: other ? { id: other.id, name: other.name } : null,
      }),
    ],
  });
  return accounts.map((each) =>
    each === from
      ? written(made, each, row.amount, to)
      : each === to
        ? written(made + 1, each, -row.amount, from)
        : each,
  );
}

/** The accounts once a row is taken back, in both of them when it is a transfer's. */
export function withMoneyTakenBack(
  accounts: SampleMoneyAccount[],
  accountId: string,
  movementId: string,
  reason: string,
): SampleMoneyAccount[] {
  const row = accounts.find((each) => each.id === accountId)!.rows.find((each) => each.id === movementId)!;
  const isSame = (account: SampleMoneyAccount, each: MoneyRow) =>
    each.id === row.id ||
    (account.id === row.otherAccount?.id && each.amount === -row.amount && each.occurredOn === row.occurredOn);
  return accounts.map((account, index) => {
    const taken = account.rows.find((each) => isSame(account, each));
    if (!taken) {
      return account;
    }

    const back: MoneyRow = {
      ...taken,
      id: id(7180 + index),
      number: moneyDetails(account).revision + 1,
      amount: -taken.amount,
      recordedAt: now.toISOString(),
      reason,
      reverses: taken.id,
    };
    return {
      ...account,
      rows: [...account.rows.map((each) => (each === taken ? { ...each, reversedBy: back.id } : each)), back],
    };
  });
}

/**
 * An account with more rows than a page holds: a payment of 1,000,000 Rial a row, after the opening balance. Written
 * before there were categories, so each says only that money went out, and what for in words (ADR 0096 point 7).
 */
export const longMoneyAccount: SampleMoneyAccount = {
  ...moneyAccounts[0]!,
  rows: [
    moneyRow(200, 1, 'opening', 100_000_000, '2026-11-14'),
    ...Array.from({ length: 24 }, (_, index) =>
      moneyRow(201 + index, 2 + index, 'out', -1_000_000 - index * 10_000, '2026-11-20', {
        reason: `خرج ${index + 1}`,
      }),
    ),
  ],
};
