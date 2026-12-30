/**
 * The words of leaving an order and of the order's own page (task 12.2, ADR 0100), in Persian alone, as the cart's are (cart.ts):
 * only the Persian pages sell.
 */
export const orderWords = {
  /** For whom. */
  who: 'خریدار',
  buyerName: 'نام و نام خانوادگی شما',
  someoneElse: 'برای کس دیگری است',
  receiverName: 'نام و نام خانوادگی گیرنده',
  receiverMobile: 'شمارهٔ موبایل گیرنده',
  receiverHint: 'این شماره فقط برای رساندن بسته است. کارگاه با خود شما تماس می‌گیرد.',
  gift: 'هدیه است',
  giftHint: 'کادو می‌شود و قیمت در بسته گذاشته نمی‌شود. هزینه‌ای ندارد.',
  giftMessage: 'متن کارت',
  /** Where to. */
  where: 'نشانی',
  city: 'شهر',
  address: 'خیابان و کوچه',
  houseNumber: 'پلاک',
  unit: 'واحد',
  postalCode: 'کد پستی',
  optional: 'اختیاری',
  /** By what. */
  how: 'روش ارسال',
  methods: { post: 'پست', tipax: 'تیپاکس', vatan: 'باربری وطن' },
  free: 'رایگان',
  onReceipt: 'هنگام تحویل می‌پردازید',
  /** `{cost}` is the post's, or `free`. */
  giftByPost: 'هدیه فقط با پست فرستاده می‌شود: {cost}.',
  /** The label. */
  shipping: 'ارسال',
  total: 'جمع',
  place: 'ثبت سفارش',
  next: 'پول را الان نمی‌دهید: کارگاه برای پرداخت به شما زنگ می‌زند و کیف پس از آن فرستاده می‌شود.',
  terms: 'شرایط خرید',
  /** What is wrong with a field, under it. */
  missing: {
    buyerName: 'نامتان را بنویسید.',
    receiverName: 'نام گیرنده را بنویسید.',
    receiverMobile: 'شمارهٔ گیرنده را بنویسید.',
    city: 'شهر را بنویسید.',
    address: 'خیابان و کوچه را بنویسید.',
    houseNumber: 'پلاک را بنویسید. اگر ندارد، «ندارد».',
  },
  wrong: {
    receiverMobile: 'شماره را یازده‌رقمی و با ۰۹ بنویسید.',
    postalCode: 'کد پستی ده رقم است. اگر نمی‌دانید، خالی بگذارید.',
  },
  tooLong: 'کوتاه‌تر بنویسید.',
  /** Why no order was left, beside the button. */
  errors: {
    pricesChanged: 'قیمت یا هزینهٔ ارسال عوض شده است. جمع تازه را ببینید و اگر خواستید دوباره ثبت کنید.',
    bagNotSold:
      'یکی از کیف‌ها دیگر فروخته نمی‌شود و از این سفارش کنار رفت. جمع تازه را ببینید و اگر خواستید دوباره ثبت کنید.',
    tooMany: 'امروز با این شماره چند سفارش ثبت شده است. برای سفارش دیگر با کارگاه تماس بگیرید.',
    /** The answer never came: whether it was left is not known, and the same form is one order. */
    failed: 'معلوم نشد سفارش ثبت شد یا نه. اینترنتتان را ببینید و دوباره بزنید؛ دو بار ثبت نمی‌شود.',
  },
  /** The order's own page; `{n}` is its number. */
  title: 'سفارش {n}',
  placed: 'سفارش {n} ثبت شد',
  /** It was left before the last press, whose answer was lost, and what was put right since is not in it. */
  sentOtherwise:
    'این سفارش بار اول ثبت شده بود و تغییری که بعد از آن دادید در آن نیست. مشخصات این صفحه را ببینید و اگر چیزی باید عوض شود، با کارگاه تماس بگیرید و شمارهٔ سفارش را بگویید.',
  logIn: 'برای دیدن سفارش، با همان شماره‌ای که سفارش دادید وارد شوید.',
  states: {
    /** `{mobile}` is the number he logs in with. */
    new: 'کارگاه در ساعت کاری برای پرداخت به {mobile} زنگ می‌زند. کیف پس از پرداخت بسته‌بندی و فرستاده می‌شود.',
    confirmed: 'سفارش قطعی است. کیف بسته‌بندی و فرستاده می‌شود.',
    sent: 'سفارش فرستاده شده است.',
    cancelled: 'سفارش لغو شده است.',
  },
  bags: 'کیف‌ها',
  day: 'تاریخ سفارش',
  receiver: 'گیرنده',
  /** A line of the address with its name: «پلاک ۱۲». */
  part: '{name} {value}',
  /** Between the parts of the address, on one line. */
  addressJoin: '، ',
  /** Under what several of one bag cost together: how many, and the price of each. */
  countAndEach: '{bags}، {each}',
  giftNoMessage: 'بدون متن کارت',
  ask: 'اگر چیزی باید عوض شود، با کارگاه تماس بگیرید و شمارهٔ سفارش را بگویید.',
  /** What the post costs, under the workshop's own text on delivery (`postSentence`). */
  postCost: 'هزینهٔ پست {price} است و هنگام خرید پرداخت می‌شود.',
  postCostFreeFrom: 'هزینهٔ پست {price} است و هنگام خرید پرداخت می‌شود؛ برای خرید {from} و بیشتر، پست رایگان است.',
};
