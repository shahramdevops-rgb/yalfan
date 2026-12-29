/**
 * The words of the page «تکمیل خرید» (task 12.1, ADR 0099), in Persian alone and apart from the other messages, as the cart's
 * are (cart.ts): only the Persian pages sell.
 */
export const checkoutWords = {
  title: 'تکمیل خرید',
  /** The first step: the number. */
  mobile: 'شمارهٔ موبایل شما',
  mobileHint: 'کد ورود به این شماره پیامک می‌شود. ثبت‌نام و رمز لازم نیست.',
  send: 'فرستادن کد',
  /** The second: the code. `{mobile}` is the number as he typed it. */
  code: 'کد شش‌رقمی',
  codeHint: 'کد به {mobile} پیامک شد.',
  check: 'تأیید کد',
  change: 'تغییر شماره',
  again: 'فرستادن دوبارهٔ کد',
  /** `{time}` is minutes and seconds: «۱:۴۵». */
  againIn: 'فرستادن دوباره تا {time} دیگر',
  /** On the developer's machine alone, where no SMS is sent. */
  development: 'کد روی این رایانه: {code}',
  errors: {
    mobile: 'شماره را یازده‌رقمی و با ۰۹ بنویسید.',
    code: 'کد شش رقم است.',
    wrong: 'کد درست نیست. دوباره نگاه کنید.',
    expired: 'این کد دیگر کار نمی‌کند. کد تازه بگیرید.',
    noMore: 'الان نمی‌شود کد دیگری فرستاد. کمی بعد دوباره امتحان کنید، یا با کارگاه تماس بگیرید.',
    tooMany: 'زیاد امتحان شد. یک دقیقهٔ دیگر دوباره بزنید.',
    /** The server or the line did not answer. */
    failed: 'انجام نشد. اینترنتتان را ببینید و دوباره بزنید.',
  },
  /** Logged in. */
  loggedIn: 'با شمارهٔ {mobile} وارد شده‌اید.',
  logOut: 'خروج',
  /** Until an order is left here (12.2). */
  order: 'سفارش از خود سایت به‌زودی باز می‌شود. تا آن روز، با کارگاه تماس بگیرید و کد کیف‌ها را بگویید.',
};
