// The panel's how-to (task 3.5b, ADR 0091): one short piece per job, in the workshop's words. Kept
// apart from fa.ts, which holds the words of the screens, because these are read as text. A button
// or a page is never written out here: `word` reads it from fa.ts, so a button given another name
// has it here too. When a screen's steps change, its piece changes with it (docs/design/UI.md).
import { t, type MessageKey } from './fa';

/** The parts of the how-to, in the order of the day's work. */
export const helpGroups = ['orders', 'work', 'money', 'stock', 'store'] as const;
export type HelpGroup = (typeof helpGroups)[number];

export type HelpSlug =
  | 'new-model'
  | 'new-order'
  | 'cut-and-ready'
  | 'close-order'
  | 'new-contractor'
  | 'give-work'
  | 'print-slip'
  | 'receive-work'
  | 'correct-delivery'
  | 'move-work'
  | 'cancel-work-order'
  | 'pay'
  | 'deduct'
  | 'settle'
  | 'take-back-entry'
  | 'credit'
  | 'new-money-account'
  | 'record-money'
  | 'correct-money'
  | 'month-spending'
  | 'monthly-expenses'
  | 'expense-categories'
  | 'buy-material'
  | 'count-material'
  | 'correct-stock'
  | 'sold-out'
  | 'post-charge'
  | 'store-notes';

export interface HelpTopic {
  /** Its address, `/help/give-work`: never changed, since a piece may be linked to. */
  slug: HelpSlug;
  group: HelpGroup;
  /** Asked as the person at the desk asks it. */
  title: string;
  /** When this is the job to do, if the title does not say it. */
  intro?: string;
  steps: readonly string[];
  notes?: readonly string[];
  /** What to do when it was done wrong. */
  mistake?: string;
  /** Pieces near this one, the first the way back from a mistake when there is one. */
  see?: readonly HelpSlug[];
  /** The page the first step starts on. One the operator has no way into is not offered to them. */
  opens: { to: string; page: MessageKey; managersOnly?: boolean };
  /** The API lets only the owner and the manager do it; the operator is told to ask them. */
  managersOnly?: boolean;
  /** Other words people ask it with, only for the search. */
  asked: string;
}

/**
 * A button's or a page's own words, in quotation marks. One that goes on with a number or a name is
 * cut at its colon or its bracket («صدور برگهٔ کار: ۳۰ تکه به …» is «صدور برگهٔ کار»), and any other
 * gap is «…».
 */
function word(key: MessageKey, params?: Record<string, string>): string {
  const text = t(key, params)
    .replace(/(:| \().*\{.*$/, '')
    .replace(/\{\w+\}/g, '…');
  return `«${text}»`;
}

const toAccount = `در ${word('nav.contractors')} روی نام کنتراتی بزنید و بعد ${word('account.open')} را بزنید.`;
const toWorkOut = `در ${word('nav.reports')}، ${word('reports.tab.work-out')}، روی برگهٔ کار او بزنید.`;
const toMoneyAccount = `در ${word('nav.money')} روی نام حساب بزنید.`;
const toMaterial = `در ${word('nav.materials')} روی نام جنس بزنید.`;
const credit = word('account.kind.credit');
const deduction = word('account.kind.deduction');
const contractorReads = 'دلیلی که می‌نویسید، کنتراتی هم در اپ خودش می‌بیند.';

export const helpTopics: readonly HelpTopic[] = [
  {
    slug: 'new-model',
    group: 'orders',
    title: 'چطور مدل تازه ثبت کنم و نرخش را بنویسم؟',
    intro: 'هر کیفی که می‌دوزید یک مدل است. یک بار ثبتش می‌کنید و بعد هر بار برایش سفارش می‌نویسید.',
    steps: [
      `در ${word('nav.models')} ${word('models.new')} را بزنید و نامش را بنویسید.`,
      `اگر در چند اندازه دوخته می‌شود، کلید ${word('newModel.hasSizes')} را روشن کنید و سایزها را یکی‌یکی بنویسید. بعد ${word('newModel.save')} را بزنید.`,
      `صفحهٔ مدل باز می‌شود. در ${word('parts.add')}، ${word('parts.outside')} را بزنید، ${word('parts.stage')} را انتخاب کنید، نام قسمت را بنویسید و ${word('list.add')} را بزنید. برای هر قسمتی که به کنتراتی می‌دهید همین کار را بکنید.`,
      `روی ${word('rates.none')} زیر هر قسمت بزنید، مزد هر تکه را به ریال بنویسید و ${word('rates.form.save')} را بزنید.`,
    ],
    mistake:
      'نام مدل یا قسمت را با زدن روی همان نام درست کنید. برای نرخ اشتباه، روی همان نرخ بزنید، تاریخ را همان تاریخ نرخ اشتباه بگذارید و نرخ درست را ثبت کنید. برگه‌های کاری که با نرخ اشتباه صادر شده‌اند با این کار درست نمی‌شوند: اگر هنوز تحویلی ندارند باطلشان کنید و دوباره صادر کنید؛ اگر دارند و مزد کم حساب شده، مالک یا مدیر کارگاه کم‌پرداخت ثبت می‌کند.',
    notes: [
      'برای عوض کردن نرخ مدلی که از قبل هست هم روی نرخ همان قسمت بزنید و بگویید از چه تاریخی. برگه‌های کاری که صادر شده‌اند نرخ خودشان را نگه می‌دارند.',
      `کاری که داخل کارگاه انجام می‌شود، قسمت ${word('parts.inside')} است و نرخ ندارد.`,
      'بیرون یا داخل بودن قسمت بعداً عوض نمی‌شود؛ اگر اشتباه زدید، قسمت را خاموش کنید و دوباره اضافه کنید.',
      `عکس‌ها و قیمت فروش، پایین همان صفحه در ${word('store.title')} است.`,
    ],
    see: ['new-order', 'give-work', 'cancel-work-order', 'credit'],
    opens: { to: '/models/new', page: 'models.new' },
    asked: 'کیف کیفی مدل جدید تازه اضافه افزودن ساختن تعریف قسمت نرخ مزد دوخت عوض تغییر گران ارزان',
  },
  {
    slug: 'new-order',
    group: 'orders',
    title: 'چطور سفارش تازه ثبت کنم؟',
    intro: 'وقتی قرار است از یک مدل تعدادی دوخته شود.',
    steps: [
      `در منو ${word('nav.orders')} و بعد ${word('orders.new')} را بزنید.`,
      'شماره یا بخشی از نام مدل را بنویسید و مدل را انتخاب کنید.',
      'بنویسید چند تا. اگر مدل سایز دارد، تعداد هر سایز را جدا بنویسید؛ سایزی که خالی بماند در سفارش نیست.',
      `${word('order.open')} را بزنید.`,
    ],
    mistake: `تا وقتی کاری از سفارش داده نشده، در صفحهٔ سفارش تعداد درست را بنویسید و ${word('order.save')} را بزنید. اگر مدل اشتباه است، آن سفارش را ببندید و سفارش درست را ثبت کنید.`,
    notes: [`مدلی که در فهرست نمی‌آید، یا هنوز در ${word('nav.models')} ثبت نشده یا غیرفعال است.`],
    see: ['close-order', 'give-work'],
    opens: { to: '/orders/new', page: 'orders.new' },
    asked: 'تولید سفارش جدید اضافه افزودن ثبت بدم',
  },
  {
    slug: 'cut-and-ready',
    group: 'orders',
    title: `چطور تعداد ${word('progress.cut')} و ${word('progress.ready')} را بنویسم؟`,
    steps: [
      `در ${word('nav.orders')} روی سفارش بزنید.`,
      `در ${word('progress.title')} روی عدد ${word('progress.cut')} یا ${word('progress.ready')} بزنید. اگر هنوز چیزی نوشته نشده، به جای عدد ${word('progress.notTyped')} آمده است.`,
      'جمع همه تا امروز را بنویسید، نه فقط کار امروز را، و Enter را بزنید.',
    ],
    mistake: 'دوباره روی همان عدد بزنید و درستش را بنویسید.',
    notes: [`${word('progress.sewn')} را کسی نمی‌نویسد؛ خودش از کارهای سالمی که کنتراتی‌ها آورده‌اند حساب می‌شود.`],
    opens: { to: '/orders', page: 'nav.orders' },
    asked: 'برش بریدن برش‌خورده آماده‌شده تمام پیشرفت دوخته تولید',
  },
  {
    slug: 'close-order',
    group: 'orders',
    title: 'چطور یک سفارش را ببندم؟',
    intro: 'وقتی کار سفارش تمام شده، یا اشتباه ثبت شده است.',
    steps: [
      `در ${word('nav.orders')} روی سفارش بزنید.`,
      `کلید ${word('order.isOpen')} را خاموش کنید. همان لحظه ذخیره می‌شود.`,
    ],
    mistake: 'همان کلید را دوباره روشن کنید.',
    notes: [
      'از سفارش بسته دیگر کار تازه داده نمی‌شود و کار کسی هم به دیگری منتقل نمی‌شود، ولی کاری که پیش کنتراتی‌هاست مثل همیشه تحویل گرفته می‌شود.',
      'سفارش پاک نمی‌شود؛ بسته‌ها پایین فهرست می‌مانند.',
    ],
    opens: { to: '/orders', page: 'nav.orders' },
    asked: 'بستن تمام پاک حذف لغو کنسل سفارش اشتباه',
  },
  {
    slug: 'new-contractor',
    group: 'work',
    title: 'چطور کنتراتی تازه ثبت کنم؟',
    steps: [
      `در ${word('nav.contractors')} ${word('parties.contractors.new')} را بزنید.`,
      'نام و شمارهٔ موبایلش را بنویسید.',
      `در ${word('parties.stages')} هر کاری را که انجام می‌دهد بزنید؛ دست‌کم یکی.`,
      `شمارهٔ شبایش را از روی کارت یا دفترچه بنویسید و ${word('parties.contractors.save')} را بزنید.`,
    ],
    mistake: 'در صفحهٔ خودش روی همان چیزی که اشتباه است بزنید و درستش را بنویسید.',
    notes: [
      'شبا را بعداً هم می‌شود در صفحهٔ خودش نوشت، ولی تا شبا نداشته باشد پرداختی برایش ثبت نمی‌شود.',
      'وقتی به او کار می‌دهید، فقط کارهایی می‌آید که نوعشان را این‌جا زده‌اید.',
      'پیامک‌هایش به همین شماره می‌رود و با همین شماره وارد اپ خودش می‌شود.',
      'کسی که دیگر کار نمی‌کند پاک نمی‌شود؛ کلیدش را در صفحهٔ خودش خاموش کنید.',
    ],
    see: ['give-work', 'pay'],
    opens: { to: '/contractors/new', page: 'parties.contractors.new' },
    asked: 'پیمانکار کنتراتی دوزنده جدید تازه نفر اضافه افزودن معرفی شماره موبایل شبا',
  },
  {
    slug: 'give-work',
    group: 'work',
    title: 'چطور به کنتراتی کار بدهم؟',
    steps: [
      `در منو ${word('nav.issue')} را بزنید، بخشی از نام کنتراتی را بنویسید و او را انتخاب کنید.`,
      'از کارهای سفارش‌های باز، روی کاری که به او می‌دهید بزنید.',
      'بنویسید چند تکه می‌برد و چند روز دیگر برمی‌گرداند.',
      `نرخ را انتخاب کنید: ${word('issue.modelRate')} یعنی نرخ صفحهٔ مدل؛ اگر با او قرار دیگری دارید، ${word('issue.otherRate')}.`,
      `خلاصه را بخوانید و ${word('issue.issue')} را بزنید.`,
    ],
    mistake: 'تا وقتی چیزی نیاورده، برگهٔ کار را باطل کنید و درستش را دوباره صادر کنید.',
    notes: [
      `از صفحهٔ سفارش هم می‌شود: کنار هر قسمت ${word('progress.give')} را بزنید.`,
      'کاری که در فهرست نمی‌آید، یا نوعش در صفحهٔ آن کنتراتی تیک نخورده، یا آن قسمت در صفحهٔ مدل غیرفعال است، یا همهٔ تکه‌هایش داده شده، یا سفارشش بسته است.',
      `${word('issue.noRate')} یعنی اول باید نرخ آن قسمت در صفحهٔ مدل نوشته شود.`,
    ],
    see: ['cancel-work-order', 'print-slip', 'move-work'],
    opens: { to: '/work-orders/new', page: 'nav.issue' },
    asked: 'دادن بدم بدیم صدور برگهٔ کار تازه جدید دوخت پیمانکار کنتراتی',
  },
  {
    slug: 'print-slip',
    group: 'work',
    title: 'چطور برگهٔ کار را چاپ کنم؟',
    steps: [
      `همین که کار را دادید، در همان صفحه ${word('slip.print')} را بزنید.`,
      `برای برگهٔ کاری که پیش‌تر صادر شده: ${toWorkOut}`,
      `در صفحهٔ برگهٔ کار ${word('slip.print')} را بزنید. کاغذ چاپگر A5 باشد.`,
    ],
    notes: [
      'چاپ چیزی را ثبت یا عوض نمی‌کند؛ هر چند بار لازم شد چاپ کنید.',
      'وقتی همهٔ تکه‌ها برگشته باشد، این برگهٔ کار دیگر چاپ نمی‌شود.',
    ],
    see: ['give-work'],
    opens: { to: '/reports/work-out', page: 'reports.tab.work-out' },
    asked: 'پرینت چاپ کاغذ رسید فاکتور',
  },
  {
    slug: 'receive-work',
    group: 'work',
    title: 'کنتراتی کار آورده؛ چطور تحویل بگیرم؟',
    steps: [
      `در منو ${word('nav.receive')} را بزنید و نام کنتراتی یا شمارهٔ برگهٔ کارش را بنویسید و انتخاب کنید.`,
      'اگر با نام رفتید، روی برگهٔ کاری که آورده بزنید.',
      `تکه‌ها را نگاه کنید و هر سه عدد را بنویسید: ${word('receive.accepted')}، ${word('receive.rework')} و ${word('receive.rejected')}. اگر چیزی نبود، صفر بنویسید.`,
      `ببینید چند تکه پیشش می‌ماند و چه مبلغی به حسابش می‌رود، بعد دکمهٔ ${word('receive.saveCounts')} را بزنید.`,
    ],
    mistake: 'تا وقتی برگهٔ کار تسویه نشده، مالک یا مدیر کارگاه تحویل را اصلاح می‌کند.',
    notes: [
      `مزد تکه‌های ${word('receive.accepted')} همان لحظه به حسابش می‌رود.`,
      `تکهٔ ${word('receive.rework')} پیش خودش برمی‌گردد و مزدش وقتی داده می‌شود که درست بیاورد.`,
      `تکهٔ ${word('receive.rejected')} قابل تعمیر نیست و مزد ندارد.`,
      'اگر فقط بخشی از کار را آورده، همان را بنویسید؛ بقیه پیشش می‌ماند.',
    ],
    see: ['correct-delivery', 'settle'],
    opens: { to: '/work-orders/receive', page: 'nav.receive' },
    asked: 'تحویل گرفتن بررسی برگشت آورد اورد سالم خراب تعمیر ناقص شمردن پیمانکار کنتراتی',
  },
  {
    slug: 'correct-delivery',
    group: 'work',
    title: 'تعداد تحویل را اشتباه نوشتم؛ چطور درستش کنم؟',
    managersOnly: true,
    steps: [
      toWorkOut,
      `اگر آن‌جا نیست، همهٔ تکه‌هایش را آورده است: در ${word('nav.receive')} شمارهٔ برگهٔ کار را بنویسید و انتخابش کنید.`,
      `در ${word('workOrder.rows')}، کنار تحویل اشتباه ${word('workOrder.correct')} را بزنید.`,
      'عددهای درست را بنویسید و بگویید چرا اصلاح می‌شود.',
      `ببینید به حسابش چقدر اضافه یا از آن کم می‌شود، بعد دکمهٔ ${word('workOrder.saveCorrect')} را بزنید.`,
    ],
    notes: [
      `عدد درست را در ${word('nav.receive')} دوباره ننویسید؛ آن‌جا یک تحویل تازه ثبت می‌شود و مزدش هم دوباره به حساب می‌رود.`,
      `تحویل اشتباه پاک نمی‌شود؛ با نشان ${word('workOrder.reversed')} در فهرست می‌ماند.`,
      contractorReads,
      `برگهٔ کار تسویه‌شده دیگر اصلاح نمی‌شود. اگر کم داده‌اید ${credit} ثبت کنید و اگر زیاد داده‌اید ${deduction}.`,
    ],
    see: ['credit', 'deduct'],
    opens: { to: '/reports/work-out', page: 'reports.tab.work-out' },
    asked: 'غلط اصلاح تصحیح ویرایش عوض تغییر سالم خراب',
  },
  {
    slug: 'move-work',
    group: 'work',
    title: 'چطور کار را از یکی بگیرم و به دیگری بدهم؟',
    intro: 'وقتی کسی به کارش نمی‌رسد و تکه‌هایش را نفر دیگری تمام می‌کند.',
    steps: [
      toWorkOut,
      `${word('moveWork.open')} را بزنید.`,
      'بنویسید چند تکه، به چه کسی، چند روزه و با چه نرخی.',
      `${word('moveWork.saveCount')} را بزنید.`,
    ],
    notes: [
      'اگر سفارشش بسته است، اول در صفحهٔ سفارش بازش کنید؛ از سفارش بسته کاری منتقل نمی‌شود.',
      'نفر اول برای تکه‌هایی که از او گرفته می‌شود مزدی نمی‌گیرد.',
      'برای نفر دوم یک برگهٔ کار تازه صادر می‌شود که می‌توانید چاپش کنید.',
      'فقط کنتراتی‌هایی در فهرست می‌آیند که نوع آن کار در صفحه‌شان تیک خورده است.',
    ],
    see: ['print-slip', 'cancel-work-order'],
    opens: { to: '/reports/work-out', page: 'reports.tab.work-out' },
    asked: 'انتقال منتقل جابه‌جا پس گرفتن نفر دیگه پیمانکار کنتراتی',
  },
  {
    slug: 'cancel-work-order',
    group: 'work',
    title: 'برگهٔ کار را اشتباه صادر کردم؛ چه کار کنم؟',
    steps: [
      toWorkOut,
      `${word('cancelWork.open')} را بزنید و بنویسید چرا.`,
      `${word('cancelWork.save')} را بزنید.`,
      `برگهٔ کار درست را در ${word('nav.issue')} دوباره صادر کنید.`,
    ],
    notes: [
      `این دکمه فقط تا وقتی هست که از آن برگهٔ کار تحویلی ثبت نشده باشد. بعد از آن، تکه‌های مانده را با ${word('moveWork.open')} از او بگیرید.`,
      `برگهٔ کار باطل پاک نمی‌شود و دیگر هم زنده نمی‌شود؛ با نشان ${word('workOrder.cancelled')} می‌ماند.`,
      contractorReads,
    ],
    see: ['give-work', 'move-work'],
    opens: { to: '/reports/work-out', page: 'reports.tab.work-out' },
    asked: 'باطل لغو کنسل حذف پاک غلط پیمانکار کنتراتی',
  },
  {
    slug: 'pay',
    group: 'money',
    title: 'چطور پرداخت یا پیش‌پرداخت ثبت کنم؟',
    intro:
      'پول از بانک به شبای خود کنتراتی واریز می‌شود. پنل پولی جابه‌جا نمی‌کند؛ این‌جا فقط ثبتش می‌کنید تا حسابش درست بماند.',
    steps: [
      toAccount,
      `${word('pay.open')} را بزنید و ${word('account.kind.payment')} یا ${word('account.kind.advance')} را انتخاب کنید.`,
      `مبلغی را که واریز شده به ریال بنویسید؛ زیرش به تومان و با حروف می‌آید. ${word('pay.all')} همهٔ طلبش را می‌نویسد.`,
      `اگر پرسید ${word('pay.fromWhich')}، همان حساب را بزنید؛ حساب آخرین پرداخت از پیش انتخاب شده است. اگر کارگاه یک حساب بانکی دارد، چیزی نمی‌پرسد و نامش را می‌نویسد.`,
      `${word('pay.paidOn')} را درست کنید و اگر خواستید ${word('pay.reference')} را هم بنویسید.`,
      'دکمهٔ ثبت را بزنید، خلاصه را بخوانید و اگر درست است دوباره ثبت را بزنید.',
    ],
    mistake: 'ردیف پول پاک نمی‌شود؛ مالک یا مدیر کارگاه آن را برگشت می‌زند.',
    notes: [
      `${word('account.kind.advance')} پولی است که پیش از آمدن کار داده می‌شود و از مزد کارهای بعدی‌اش کم می‌شود.`,
      `بی‌شبا هیچ‌کدام ثبت نمی‌شود. شبا را در صفحهٔ خود کنتراتی، در بخش ${word('iban.title')}، ثبت کنید.`,
      `تا حساب بانکی کارگاه در ${word('nav.money')} نباشد هم هیچ‌کدام ثبت نمی‌شود. آن را مالک یا مدیر کارگاه یک بار ثبت می‌کند.`,
      `مبلغ از موجودی همان حساب کارگاه خودش کم می‌شود؛ در ${word('nav.money')} دوباره ننویسید.`,
      `شمارهٔ کامل شبا را فقط مالک می‌بیند: در همان بخش، ${word('iban.show')}.`,
      'اگر تکه‌ای برای تعمیر پیشش مانده باشد، پنل یادآوری می‌کند ولی جلوی پرداخت را نمی‌گیرد.',
    ],
    see: ['take-back-entry', 'settle', 'deduct', 'new-money-account'],
    opens: { to: '/contractors', page: 'nav.contractors' },
    asked: 'پول واریز مساعده علی‌الحساب پیشپرداخت حقوق مزد دستمزد حساب بدم بدیم دادن پیمانکار کنتراتی',
  },
  {
    slug: 'deduct',
    group: 'money',
    title: 'چطور از حساب کسی کم کنم؟',
    intro: 'مثلاً برای تکه‌هایی که خراب شده و مدیر می‌خواهد پولش کم شود.',
    steps: [
      toAccount,
      `${word('pay.open')} را بزنید و ${deduction} را انتخاب کنید.`,
      'مبلغ را به ریال بنویسید و بگویید بابت چه.',
      `${word('pay.save', { kind: t('account.kind.deduction') })} را بزنید، خلاصه را بخوانید و اگر درست است دوباره همان را بزنید.`,
    ],
    mistake: 'مالک یا مدیر کارگاه آن را برگشت می‌زند.',
    notes: [
      contractorReads,
      `تکه‌ای که ${word('receive.rejected')} نوشته‌اید خودش مزد ندارد؛ کسر برای وقتی است که بیشتر از آن باید کم شود.`,
    ],
    see: ['take-back-entry'],
    opens: { to: '/contractors', page: 'nav.contractors' },
    asked: 'کسر کم کردن جریمه خسارت ضرر خراب بدهی پیمانکار کنتراتی',
  },
  {
    slug: 'settle',
    group: 'money',
    title: 'چطور با کنتراتی تسویه کنم و رسید بدهم؟',
    intro: 'تسویه یعنی برگه‌های کار تمام‌شده‌اش با هم بسته شوند. خودش پولی جابه‌جا نمی‌کند.',
    steps: [
      toAccount,
      `در ${word('settle.title')}، برگه‌های کار تمام‌شده خودشان تیک خورده‌اند. تیک هر کدام را که نمی‌خواهید بردارید.`,
      `${word('settle.save')} را بزنید و خلاصه را بخوانید. اگر درست است، دوباره همان را بزنید؛ تسویه برنمی‌گردد.`,
      `اگر طلب دارد، جای ثبت پرداخت خودش باز می‌شود. پولی را که واریز کرده‌اید ثبت کنید، یا ${word('rates.form.cancel')} را بزنید.`,
      `در ${word('settle.settlements')}، کنار همان تسویه ${word('receipt.print')} را بزنید.`,
    ],
    notes: [
      'برگهٔ کاری که هنوز تکه‌ای از آن پیش اوست تسویه نمی‌شود.',
      `اشتباهی که بعد از تسویه پیدا شود، با ${credit} یا ${deduction} در حساب درست می‌شود.`,
      `${word('statement.print')} بالای صفحه، هر چه از آخرین تسویه به بعد در حسابش ثبت شده را با ماندهٔ امروز چاپ می‌کند.`,
    ],
    see: ['pay', 'credit', 'deduct'],
    opens: { to: '/contractors', page: 'nav.contractors' },
    asked: 'تسویه حساب رسید صورتحساب صورت‌حساب چاپ پرینت بستن حساب پیمانکار کنتراتی',
  },
  {
    slug: 'take-back-entry',
    group: 'money',
    title: 'پرداخت یا کسر را اشتباه ثبت کردم؛ چه کار کنم؟',
    managersOnly: true,
    steps: [
      toAccount,
      `پایین صفحه ${word('account.openLedger')} را بزنید.`,
      `زیر ردیف اشتباه ${word('account.takeBack')} را بزنید و بنویسید چرا.`,
      `ببینید مانده چقدر می‌شود و ${word('account.takeBackSave')} را بزنید.`,
      'اگر لازم است، ردیف درست را دوباره ثبت کنید.',
    ],
    notes: [
      'اگر فقط مبلغ، روز یا حسابی را که پول از آن رفته اشتباه نوشته‌اید هم برگشت بزنید و آنچه را واقعاً واریز شده دوباره ثبت کنید. ولی واریزی را که بیش از ۳۰ روز از آن گذشته، نمی‌شود با روز خودش دوباره ثبت کرد.',
      'ردیفی را که درست است برگشت نزنید؛ برگشت زدن، پول را از بانک پس نمی‌گیرد.',
      `پرداختی که از موجودی یک حساب کارگاه کم شده، با همین برگشت به آن هم برمی‌گردد؛ در ${word('nav.money')} کاری لازم نیست.`,
      `ردیف اشتباه پاک نمی‌شود؛ با نشان ${word('workOrder.reversed')} می‌ماند.`,
      `${word('account.kind.work')} این دکمه را ندارد؛ تا برگهٔ کارش تسویه نشده، با ${word('workOrder.correct')} همان تحویل درست می‌شود.`,
      contractorReads,
    ],
    see: ['correct-delivery', 'pay'],
    opens: { to: '/contractors', page: 'nav.contractors' },
    asked: 'برگشت غلط پاک حذف لغو پول مبلغ واریز پیش‌پرداخت مساعده پیمانکار کنتراتی',
  },
  {
    slug: 'credit',
    group: 'money',
    title: 'مزد کسی را کم حساب کرده‌ایم؛ چطور درستش کنم؟',
    managersOnly: true,
    intro: 'وقتی نرخ برگهٔ کار اشتباه بوده، یا بعد از تسویه معلوم شده کم داده‌اید.',
    steps: [
      toAccount,
      `پایین صفحه ${word('account.openLedger')} را بزنید و روی ${word('account.workOf')} بزنید.`,
      `زیر مزد آن برگهٔ کار، ${word('credit.open')} را بزنید.`,
      'مبلغی را که کم داده‌اید به ریال بنویسید و بگویید بابت چه.',
      `دکمهٔ ${word('credit.saveAmount')} را بزنید.`,
    ],
    mistake: 'مثل پرداخت، در دفتر حسابش برگشت می‌خورد.',
    notes: [
      `اگر تعداد اشتباه است و برگهٔ کار هنوز تسویه نشده، به جای این کار همان تحویل را ${word('workOrder.correct')} کنید.`,
      'مبلغ به طلبش اضافه می‌شود و در پرداخت بعدی داده می‌شود.',
      contractorReads,
    ],
    see: ['take-back-entry', 'correct-delivery'],
    opens: { to: '/contractors', page: 'nav.contractors' },
    asked: 'کمپرداخت کم دادیم نرخ اشتباه بدهکار طلب اضافه مزد دستمزد پیمانکار کنتراتی',
  },
  {
    slug: 'new-money-account',
    group: 'money',
    title: 'چطور حساب بانکی یا صندوق کارگاه را ثبت کنم؟',
    managersOnly: true,
    intro:
      'هر حساب بانکی کارگاه و پول نقدش را یک بار ثبت می‌کنید و بعد پنل موجودی‌اش را حساب می‌کند. پیش از اولین پرداخت به کنتراتی‌ها، حسابی را که پول از آن می‌رود ثبت کنید.',
    steps: [
      `در ${word('nav.money')} ${word('moneyAccounts.new')} را بزنید و نامش را بنویسید.`,
      `${word('moneyKind.bank')} یا ${word('moneyKind.cash')} را بزنید.`,
      'بنویسید الان چقدر در آن هست: برای بانک همان که بانک نشان می‌دهد، برای صندوق پولی که شمردید. اگر خالی است، صفر.',
      'اگر امروز از همین حساب پولی به کنتراتی‌ها واریز کرده‌اید که هنوز در پنل ثبت نشده، آن را هم به عدد بانک اضافه کنید؛ وقتی ثبتش کنید، از موجودی کم می‌شود.',
      `${word('newMoneyAccount.save')} را بزنید.`,
    ],
    mistake: `در صفحهٔ حساب، نام را با زدن روی همان نام درست کنید و نوع را پایین صفحه. موجودی اشتباه را در ${word('moneyRows.title')} برگشت بزنید و بعد پایین همان صفحه دوباره بنویسید.`,
    notes: [
      'حسابی را که دیگر به کار نمی‌آید در صفحهٔ خودش خاموش کنید؛ بعد از آن برای پرداخت و انتقال پیشنهاد نمی‌شود و ردیف‌هایش می‌ماند.',
      'پرداختی که پیش از روز ثبت شدن حساب به کنتراتی واریز شده، از موجودی کم نمی‌شود، چون در عدد روز اول هست.',
      'اگر چند حساب دارید، همه را در یک روز ثبت کنید، و حساب تازه را پیش از آن‌که پولی به آن ببرید. وگرنه آن جابه‌جایی به اشتباه خرج شمرده می‌شود.',
      'اپراتور این صفحه را نمی‌بیند. هنگام ثبت پرداخت فقط نام حساب‌های بانکی را می‌بیند، نه موجودی‌شان را.',
    ],
    see: ['correct-money', 'record-money', 'pay'],
    opens: { to: '/money/new', page: 'moneyAccounts.new', managersOnly: true },
    asked: 'بانک بانکی صندوق نقد نقدی کارت حساب جدید تازه اضافه افزودن تعریف ساختن موجودی کارگاه',
  },
  {
    slug: 'record-money',
    group: 'money',
    title: 'چطور پولی را که آمد، رفت یا جابه‌جا شد ثبت کنم؟',
    managersOnly: true,
    intro:
      'مثل پول فروش، اجاره و قبض، یا پولی که از بانک به صندوق می‌برید. پرداخت به کنتراتی را این‌جا ننویسید؛ آن را در حساب خود او ثبت کنید تا خودش از حساب کارگاه هم کم شود.',
    steps: [
      toMoneyAccount,
      `${word('moneyForm.open')} را بزنید و ${word('moneyForm.kind.in')}، ${word('moneyForm.kind.out')} یا ${word('moneyForm.kind.transfer')} را انتخاب کنید. برای آخری، حسابی را که پول به آن رفت هم بزنید.`,
      'اگر پول رفته، بزنید برای چه، مثل اجاره یا قبض. اگر دستهٔ خودش را ندارد، متفرقه را بزنید و بنویسید بابت چه بود.',
      'مبلغ را به ریال بنویسید و روزش را درست کنید. اگر پول آمده، بنویسید از کجا.',
      'ببینید موجودی چقدر می‌شود و دکمهٔ ثبت را بزنید.',
    ],
    mistake: 'ردیف اشتباه را در همان صفحه برگشت بزنید و درستش را دوباره ثبت کنید.',
    notes: [
      'جابه‌جایی بین حساب‌های خودتان را یک بار بنویسید، در حسابی که پول از آن رفته است. به حساب دیگر خودش اضافه می‌شود.',
      'پولی را که پیش از ثبت شدن حساب در پنل آمده یا رفته ننویسید؛ در موجودی روز اول هست.',
      'روزش می‌تواند تا ۳۰ روز پیش باشد.',
      'پولی که مالک برای خودش برمی‌دارد برداشت شخصی است و خرج کارگاه حساب نمی‌شود.',
    ],
    see: ['correct-money', 'expense-categories', 'pay'],
    opens: { to: '/money', page: 'nav.money', managersOnly: true },
    asked:
      'پول ورود خروج انتقال جابجا جابه‌جایی کارت به کارت بانک صندوق خرج هزینه اجاره قبض برق فروش درآمد نقد برداشت شخصی حقوق دستمزد کارگر تعمیر چرخ کرایه کارمزد متفرقه',
  },
  {
    slug: 'correct-money',
    group: 'money',
    title: 'در بانک و صندوق چیزی اشتباه ثبت شده؛ چه کار کنم؟',
    managersOnly: true,
    steps: [
      toMoneyAccount,
      `در ${word('moneyRows.title')}، زیر ردیف اشتباه ${word('movements.takeBack')} را بزنید و بنویسید چرا.`,
      `ببینید موجودی چقدر می‌شود و ${word('movements.takeBackSave')} را بزنید.`,
      `درستش را دوباره ثبت کنید. اگر ${word('moneyRows.opening')} بود، پایین همان صفحه ${word('moneyAccount.openingWrite')} را بزنید.`,
    ],
    notes: [
      'پرداخت به کنتراتی این دکمه را ندارد. روی نامش بزنید تا حساب او باز شود، و آن‌جا برگشتش بزنید؛ از هر دو حساب با هم برمی‌گردد.',
      'انتقال هم در هر دو حساب با هم برگشت می‌خورد.',
      'خرجی که با دستهٔ اشتباه ثبت شده هم همین‌طور درست می‌شود، ولی فقط تا ۳۰ روز. قدیمی‌ترش را برگشت نزنید، چون دیگر نمی‌شود با روز خودش دوباره ثبتش کرد.',
      `ردیف اشتباه پاک نمی‌شود؛ با نشان ${word('workOrder.reversed')} می‌ماند.`,
      'اگر موجودی پنل با بانک یکی نیست، ردیف‌ها را با پیام‌های بانک مقایسه کنید: یا چیزی ثبت نشده، یا مبلغی اشتباه است.',
    ],
    see: ['take-back-entry', 'record-money'],
    opens: { to: '/money', page: 'nav.money', managersOnly: true },
    asked: 'غلط پاک حذف لغو برگشت موجودی بانک صندوق روز اول نمی‌خواند فرق مغایرت کم زیاد',
  },
  {
    slug: 'month-spending',
    group: 'money',
    title: 'این ماه چقدر خرج شد و برای چه؟',
    managersOnly: true,
    steps: [
      `در ${word('nav.money')} ${word('spending.tab')} را بزنید. جمع خرج این ماه بالا نوشته شده و زیرش می‌گوید برای چه رفته، کنار ماه پیش از آن.`,
      `برای ماه‌های دیگر ${word('spending.previous')} یا ${word('spending.next')} را بزنید.`,
    ],
    mistake:
      'خرجی که در دستهٔ اشتباه آمده، در حسابی که پولش از آن رفته برگشت بزنید و درستش را با روز خودش دوباره ثبت کنید. اگر بیش از ۳۰ روز از آن گذشته، برگشتش نزنید؛ دیگر نمی‌شود با روز خودش ثبتش کرد و به ماه دیگری می‌رود.',
    notes: [
      'هر خرج در ماهی است که پولش رفت. اجارهٔ آذر که در دی داده شود، خرج دی است.',
      `اگر نوشته باشد ${word('spending.unrecorded')}، یا ثبتش جا افتاده، یا پولش در آن ماه نرفته است.`,
      'پرداخت به کنتراتی‌ها خودش از حساب آن‌ها جمع زده می‌شود.',
      'پولی که مالک برای خودش برداشته زیر جدول جدا نوشته می‌شود و در جمع نیست.',
      'اگر چیزی را پس بدهید و پولش برگردد، از خرج آن کم نمی‌شود.',
    ],
    see: ['correct-money', 'record-money', 'monthly-expenses'],
    opens: { to: '/money/spending', page: 'spending.tab', managersOnly: true },
    asked: 'خرج هزینه ماه ماهانه ماهیانه جمع مجموع چقدر گزارش مقایسه قبل گذشته اجاره قبض دستمزد',
  },
  {
    slug: 'monthly-expenses',
    group: 'money',
    title: 'چطور یادمان بماند که اجاره و خرج‌های هر ماه را ثبت کنیم؟',
    managersOnly: true,
    intro:
      'برای خرجی که هر ماه می‌آید یک روز بنویسید. اگر آن روز رسید و ثبت نشده بود، پنل یادآوری می‌کند. خودش چیزی ثبت نمی‌کند، چون شاید پول هنوز نرفته باشد.',
    steps: [
      `در ${word('nav.money')} ${word('expenses.tab')} را بزنید.`,
      `زیر نام خرج، روی ${word('expenses.reminderEmpty')} بزنید، بنویسید روز چندم ماه و Enter را بزنید.`,
      `از آن روز نامش در ${word('nav.dashboard')} زیر ${word('dashboard.unrecorded')} می‌آید. پولش که رفت، مثل هر خرج دیگر ثبتش کنید و نامش خودش می‌رود.`,
    ],
    mistake: 'روی همان نوشته بزنید و عدد را درست کنید، یا پاکش کنید تا دیگر یادآوری نشود.',
    notes: [
      `آنچه در ماه قبل ثبت نشده، تا روز همان خرج در این ماه در ${word('nav.dashboard')} می‌ماند.`,
      'اجارهٔ آذر که در دی داده شود، خرج دی است؛ پس اجارهٔ خود دی دیگر یادآوری نمی‌شود.',
      'اجارهٔ دی که در آذر داده شود، در دی باز یادآوری می‌شود. دوباره ثبتش نکنید.',
      'با ثبت یک قبض، یادآوری همهٔ قبض‌های آن دسته تمام می‌شود. برای یادآوری جدا، دستهٔ جدا بسازید، مثل قبض برق.',
      'برای خرجی که دو ماه یک بار می‌آید روز ننویسید؛ یک ماه در میان بی‌جا یادآوری می‌شود.',
    ],
    see: ['record-money', 'expense-categories', 'month-spending'],
    opens: { to: '/money/categories', page: 'expenses.tab', managersOnly: true },
    asked:
      'یادآوری یادآور یادم یادمان فراموش هشدار سررسید موعد هر ماه ماهانه ماهیانه اجاره قبض دستمزد ثبت‌نشده جا افتاده',
  },
  {
    slug: 'expense-categories',
    group: 'money',
    title: 'دستهٔ خرج تازه لازم داریم؛ کجا اضافه کنم؟',
    managersOnly: true,
    intro: 'دسته‌ها همان دکمه‌هایی‌اند که موقع ثبت پولی که رفت، می‌گویند برای چه رفت.',
    steps: [
      `در ${word('nav.money')} ${word('expenses.tab')} را بزنید.`,
      `نام دستهٔ تازه را در ${word('expenses.add')} بنویسید و ${word('list.add')} را بزنید.`,
    ],
    mistake: 'روی نام دسته بزنید و درستش کنید.',
    notes: [
      'نامی را که عوض کنید، در ردیف‌های قبلی هم عوض می‌شود. پس برای یک خرج دیگر، دستهٔ تازه بسازید.',
      'کلید دسته‌ای را که دیگر لازم نیست خاموش کنید. ردیف‌هایش می‌مانند و فقط موقع ثبت پول نشان داده نمی‌شود.',
    ],
    see: ['record-money', 'correct-money', 'monthly-expenses'],
    opens: { to: '/money/categories', page: 'expenses.tab', managersOnly: true },
    asked: 'دسته دسته‌بندی خرج هزینه نوع اضافه تازه نام اسم عوض غیرفعال حذف پاک',
  },
  {
    slug: 'buy-material',
    group: 'stock',
    title: 'جنس خریده‌ایم؛ کجا بنویسم؟',
    steps: [
      `${toMaterial} اگر در فهرست نیست، اول با ${word('materials.new')} ثبتش کنید.`,
      `${word('purchase.open')} را بزنید و بنویسید چقدر خریده‌اید.`,
      'روزی را که رسید انتخاب کنید؛ خودش روی امروز است.',
      `اگر پرسید ${word('purchase.onShelf')}، جواب بدهید.`,
      `ببینید موجودی چقدر می‌شود و ${word('purchase.save')} را بزنید.`,
    ],
    mistake: `در صفحهٔ همان جنس، زیر آن خرید ${word('movements.takeBack')} را بزنید و خرید درست را دوباره ثبت کنید.`,
    notes: [
      'این سؤال فقط وقتی می‌آید که جنس در همان روز شمرده هم شده باشد؛ جوابش نمی‌گذارد یک خرید دو بار حساب شود.',
      'خریدی که پیش از آخرین شمارش رسیده، در همان شمارش هست و موجودی را بیشتر نمی‌کند.',
      `قیمت و فروشنده پرسیده نمی‌شود. مبلغ خرید را مالک یا مدیر در ${word('nav.money')} ثبت می‌کند.`,
    ],
    see: ['correct-stock', 'count-material'],
    opens: { to: '/materials', page: 'nav.materials' },
    asked: 'خرید خریدیم پارچه زیپ یراق آستر نخ سوزن انبار موجودی اضافه وارد رسید فاکتور جنس',
  },
  {
    slug: 'count-material',
    group: 'stock',
    title: 'از یک جنس چقدر مانده؟ چطور بشمارم و بنویسم؟',
    intro: 'مصرف را هیچ‌وقت نمی‌نویسید؛ هر وقت شمردید، خودش می‌گوید از شمارش قبل چقدر مصرف شده است.',
    steps: [
      'هر چه از آن جنس دارید بشمارید، با خریدهای تازه.',
      toMaterial,
      `${word('count.open')} را بزنید و عدد را بنویسید. اگر تمام شده، صفر بنویسید.`,
      `${word('count.save')} را بزنید.`,
    ],
    mistake: `زیر همان شمارش ${word('movements.takeBack')} را بزنید و دوباره بشمارید.`,
    notes: [
      'تا یک بار نشمرید، موجودی معلوم نیست؛ پس اول هر جنس را یک بار بشمارید.',
      'اگر بیشتر از آنچه باید باشد شمردید، می‌گوید. شاید خریدی ثبت نشده است؛ ولی شمارش شما ثبت می‌شود.',
      `اگر برای جنس ${word('materials.lowLevel')} نوشته باشید و کمتر از آن بماند، در ${word('nav.dashboard')} می‌آید.`,
    ],
    see: ['correct-stock', 'buy-material'],
    opens: { to: '/materials', page: 'nav.materials' },
    asked: 'شمارش شمردن شمردیم انبارگردانی انبار موجودی مانده تمام کم شده مصرف پارچه زیپ یراق آستر نخ',
  },
  {
    slug: 'correct-stock',
    group: 'stock',
    title: 'خرید یا شمارش انبار را اشتباه نوشتم؛ چه کار کنم؟',
    steps: [
      toMaterial,
      `در ${word('movements.title')}، زیر ردیف اشتباه ${word('movements.takeBack')} را بزنید.`,
      'بنویسید چرا، و ببینید موجودی چقدر می‌شود.',
      `${word('movements.takeBackSave')} را بزنید.`,
      'درستش را دوباره ثبت کنید.',
    ],
    notes: [
      `ردیف اشتباه پاک نمی‌شود؛ با نشان ${word('workOrder.reversed')} می‌ماند.`,
      'شمارش را که برگشت بزنید، موجودی به شمارش قبل از آن برمی‌گردد، با همهٔ خریدهای بعدش.',
      `اگر واحد جنس را اشتباه انتخاب کرده‌اید، اول همهٔ ردیف‌هایش را برگشت بزنید؛ بعد ${word('materials.unit')} در همان صفحه عوض می‌شود.`,
    ],
    see: ['buy-material', 'count-material'],
    opens: { to: '/materials', page: 'nav.materials' },
    asked: 'غلط پاک حذف لغو برگشت خرید شمارش انبار موجودی صفر زیادی متر واحد جنس پارچه زیپ یراق آستر نخ',
  },
  {
    slug: 'sold-out',
    group: 'store',
    title: 'یکی از کیف‌های فروشگاه تمام شده؛ چه کار کنم؟',
    intro: 'تا خریدار کیفی را که ندارید به سبد نگذارد.',
    steps: [
      `در ${word('nav.models')} مدل آن کیف را باز کنید و پایین صفحه به ${word('store.title')} بروید.`,
      `کنار نام همان کیف، کلید ${word('patterns.soldOut')} را روشن کنید. تا یک دقیقه بعد در فروشگاه دیده می‌شود.`,
      'هر وقت دوباره آماده شد، همان کلید را خاموش کنید.',
    ],
    notes: [
      `کیف در فروشگاه می‌ماند و رویش ${word('patterns.soldOut')} نوشته می‌شود.`,
      'این کلید برای همهٔ سایزهای همان کیف است.',
      `اگر می‌خواهید همهٔ کیف‌های مدل از فروشگاه برداشته شوند، بالای همان بخش کلید ${word('store.shown')} را خاموش کنید.`,
    ],
    see: ['store-notes'],
    opens: { to: '/models', page: 'nav.models' },
    asked: 'سایت ناموجود موجود نیست نداریم فروخته رفت خلاص موجودی سبد خرید برداشتن حذف کیف فروش دوباره آماده',
  },
  {
    slug: 'post-charge',
    group: 'store',
    title: 'هزینهٔ پست فروشگاه را چطور عوض کنم؟',
    intro: `فروشگاه این مبلغ را زیر متن ${word('storeNotes.delivery')} می‌نویسد و روی هر سفارش پستی می‌گذارد.`,
    steps: [
      `در منو ${word('nav.store')} را بزنید و پایین صفحه، در ${word('postCharge.title')}، روی مبلغ بزنید.`,
      `${word('postCharge.price')} و ${word('postCharge.freeFrom')} را به ریال بنویسید.`,
      `${word('postCharge.form.save')} را بزنید. تا یک دقیقه بعد در فروشگاه دیده می‌شود.`,
    ],
    mistake: 'دوباره روی مبلغ بزنید و درستش را بنویسید.',
    notes: [
      'سفارش‌هایی که پیش از این ثبت شده‌اند با همان هزینهٔ قبلی می‌مانند.',
      'اگر پست هیچ‌وقت رایگان نیست، خانهٔ دوم را خالی کنید.',
    ],
    see: ['store-notes'],
    opens: { to: '/store', page: 'nav.store' },
    asked: 'سایت هزینه مبلغ پست پستی ارسال فرستادن رایگان مجانی گران کرایه خریدار سفارش تعرفه',
  },
  {
    slug: 'store-notes',
    group: 'store',
    title: 'متن شست‌وشو، ارسال یا برگرداندن کیف را چطور در فروشگاه عوض کنم؟',
    intro: 'این سه نوشته را یک بار می‌نویسید و در صفحهٔ همهٔ کیف‌ها دیده می‌شود.',
    steps: [
      `در منو ${word('nav.store')} را بزنید و پایین صفحه به ${word('storeNotes.title')} بروید.`,
      `روی ${word('storeNotes.care')}، ${word('storeNotes.delivery')} یا ${word('storeNotes.returns')} بزنید.`,
      'متن فارسی را عوض کنید. اگر عربی یا انگلیسی‌اش هم باید عوض شود، زیر همان بنویسید.',
      `${word('translations.form.save')} را بزنید. تا یک دقیقه بعد در فروشگاه دیده می‌شود.`,
    ],
    mistake: 'دوباره روی همان نوشته بزنید و درستش را بنویسید. متن قبلی در این صفحه نمی‌ماند.',
    notes: [
      'فارسی را که عوض می‌کنید، عربی و انگلیسی خودشان عوض نمی‌شوند.',
      'عربی یا انگلیسی که خالی بماند، در صفحهٔ همان زبان متن فارسی دیده می‌شود.',
      'هر سه زبان را که خالی کنید، آن نوشته از فروشگاه برداشته می‌شود.',
      'هر چه این‌جا بنویسید قولی است که به خریدار می‌دهید؛ وقتی روش ارسال عوض شد، همان روز درستش کنید.',
      `مبلغ پست را در این متن ننویسید؛ فروشگاه خودش آن را از ${word('postCharge.title')} زیر متن می‌گذارد.`,
    ],
    see: ['post-charge'],
    opens: { to: '/store', page: 'nav.store' },
    asked:
      'سایت نوشته بنویسم متن شستن شستشو شستشوی لباسشویی نگهداری پست تیپاکس باربری پس‌کرایه هزینه ارسال فرستادن مرجوع مرجوعی پس دادن بازگشت برگشت کالا مشتری خریدار شرایط',
  },
];

/** Words of a question that say nothing of the job itself, left out of the search. */
export const helpFillers =
  'را رو چطور چطوری چجوری چگونه چه چی چیه کجا کجاست کی کنم کنیم بکنم بکنیم می میشه شد شده شود کرد کردم کردیم کردن باید میخوام میخام خواهم از به در با برای واسه یه یک تا که و یا این آن اون هم من ما هست است';
