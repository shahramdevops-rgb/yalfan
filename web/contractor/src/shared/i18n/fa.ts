// Every text the app shows lives here, never inside a component (CLAUDE.md). The app is Persian
// only, so one file and a small t() are enough, as in the panel (ADR 0014). The words of the shared
// code, such as «ریال» and the login's steps, come from web/shared and are written there once
// (ADR 0048). It speaks to the contractor himself: «شما».
import { fillText, sharedMessages } from '@yalfan/shared/i18n/fa';

const messages = {
  ...sharedMessages,
  'app.name': 'یلفان',
  'app.subtitle': 'کار و حساب شما',
  'app.loading': 'در حال بارگذاری…',

  'login.title': 'ورود',
  'login.codeSentTo': 'اگر شمارهٔ {mobile} در کارگاه به نام شما ثبت باشد، کدی ۶ رقمی برایش پیامک شد.',

  'header.logout': 'خروج',

  'home.greeting': 'سلام {name}',
  'home.owed': 'طلب شما از کارگاه',
  'home.owes': 'بدهی شما به کارگاه',
  'home.even': 'حساب شما صاف است',
  'home.debtNote': 'این بدهی از مزد کارهای بعدی‌تان کم می‌شود.',
  'home.work': 'کار پیش شما',
  'home.workHint': 'برگه‌هایی که هنوز تکه‌ای از آن پیش شماست؛ زودترین روز برگشت اول.',
  'home.noWork': 'الان کاری پیش شما نیست.',
  'home.workOrder': 'برگهٔ {number}',
  'home.job': '{part}، {model}',
  'home.model': '{number} · {name}',
  'home.out': '{out} تکه از {quantity} پیش شماست.',
  'home.outRework': '{out} تکه از {quantity} پیش شماست، {rework} تای آن برای تعمیر.',
  'home.returnOn': 'برگشت تا {date}',
  'home.late': 'دیر شده',
  'home.retry': 'تلاش دوباره',

  'notFound.title': 'این صفحه پیدا نشد.',
  'notFound.back': 'بازگشت به صفحهٔ اول',
  'error.title': 'مشکلی پیش آمد.',
  'error.reload': 'بارگذاری دوباره',
};

export type MessageKey = keyof typeof messages;

/** A text of the app, with its {name} placeholders filled in. */
export function t(key: MessageKey, params?: Record<string, string | number>): string {
  return fillText(messages[key], params);
}

/**
 * The app's words for the API's error codes (ADR 0011): only those its screens can meet, the
 * login's and its reads'. A code it does not know reads as the general one.
 */
const errorMessages: Record<string, string> = {
  'identity.otp_invalid': 'کد درست نیست. دوباره امتحان کنید.',
  'identity.otp_expired': 'زمان این کد تمام شده است. کد تازه بگیرید.',
  'identity.refresh_invalid': 'زمان ورود شما تمام شده است. دوباره وارد شوید.',
  'identity.contractor_inactive': 'حساب شما در کارگاه فعال نیست. با دفتر کارگاه تماس بگیرید.',
  'mobile.invalid': 'شمارهٔ موبایل درست نیست. شمارهٔ ۱۱ رقمی را مثل ۰۹۱۲۱۲۳۴۵۶۷ بنویسید.',
  'validation.required': 'این خانه را پر کنید.',
  'production.work_order_not_found': 'این برگه پیدا نشد.',
  'request.too_many': 'برای ورود بیش از اندازه تلاش شد. ده دقیقه صبر کنید و دوباره امتحان کنید.',
  'network.unreachable': 'ارتباط با سرور برقرار نشد. اینترنت را بررسی کنید و دوباره امتحان کنید.',
  'errors.unknown': 'کار انجام نشد. دوباره امتحان کنید.',
};

export function errorMessage(code: string | undefined): string {
  return (code && errorMessages[code]) || errorMessages['errors.unknown']!;
}
