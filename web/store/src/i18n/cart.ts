/**
 * The cart's words (task 11.7b, ADR 0098), in Persian alone and apart from the other messages: only the Persian pages have a
 * cart (`sellsIn`). A language the store comes to sell in gives its own here.
 */
export const cartWords = {
  title: 'سبد خرید',
  /** The header's sign, for one who cannot see how many it shows. */
  withPieces: 'سبد خرید، {n} کیف',
  add: 'افزودن به سبد',
  inCart: '{n} عدد در سبد شماست',
  see: 'دیدن سبد',
  /** A change that did not reach the server. */
  failed: 'انجام نشد. اینترنتتان را ببینید و دوباره بزنید.',
  /** `{n}` is the most different bags a cart holds. */
  full: 'سبد بیشتر از {n} جور کیف جا ندارد. برای این کیف، اول یکی را بردارید.',
  empty: 'هنوز کیفی در سبدتان نیست.',
  /** Under a line of more than one: what each costs. */
  each: 'هر کدام {price}',
  /** `{name}` is the bag's, for a screen reader: each line has the same buttons. */
  count: 'تعداد {name}',
  fewer: 'یکی کمتر',
  more: 'یکی بیشتر',
  remove: 'برداشتن',
  removeName: 'برداشتن {name} از سبد',
  /** Why a bag in the cart cannot be bought now; its price is then not in the total. */
  states: {
    soldOut: 'تمام شده است.',
    unpriced: 'قیمت این کیف را از کارگاه بپرسید.',
    sizeGone: 'این اندازه دیگر نیست. از صفحهٔ کیف دوباره انتخاب کنید.',
    gone: 'این کیف دیگر در فروشگاه نیست.',
  },
  /** A bag the store no longer has, by its code. */
  goneName: 'کیف {code}',
  total: 'جمع',
  shipping: 'هزینهٔ ارسال در این جمع نیست.',
  shippingLink: 'روش و هزینهٔ ارسال',
  /** Until «تکمیل خرید» takes its place (12.2e): how the bags are ordered, over the way to the workshop. */
  order: 'برای خرید، با کارگاه تماس بگیرید و کد کیف‌ها را بگویید.',
};
