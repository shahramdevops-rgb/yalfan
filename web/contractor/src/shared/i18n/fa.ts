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

  // Offering to install the app on his phone (10.4g, ADR 0053). On an iPhone the Share menu's steps,
  // in no one browser's name: Safari and Chrome both add to the home screen. The English names are Safari's,
  // for an iPhone set to English, each isolated so it does not turn the line around, and held on
  // one line by no-break spaces, since one split across two lines reads backwards.
  'install.title': 'نصب یلفان روی گوشی',
  'install.hint': 'یلفان را مثل یک برنامه روی صفحهٔ گوشی‌تان داشته باشید تا با یک لمس باز شود.',
  'install.install': 'نصب برنامه',
  'install.later': 'بعداً',
  'install.samsung':
    'یلفان را با Chrome نصب کنید؛ گوشی نصب از مرورگر سامسونگ را ناامن می‌داند. این صفحه در Chrome باز می‌شود؛ آنجا دکمهٔ «نصب برنامه» را بزنید.',
  'install.openInChrome': 'باز کردن در Chrome',
  'install.appleShare': 'دکمهٔ اشتراک‌گذاری مرورگر را بزنید. اگر آن را نمی‌بینید، اول «⋯» را بزنید.',
  'install.appleAdd':
    'گزینهٔ «افزودن به صفحهٔ اصلی» یا \u2068Add\u00a0to\u00a0Home\u00a0Screen\u2069 را بزنید، بعد «افزودن» یا \u2068Add\u2069 را.',
  'install.appleOpen': 'یلفان را از آیکونش روی صفحهٔ گوشی باز کنید و همان‌جا وارد شوید.',

  'home.greeting': 'سلام {name}',
  'home.owed': 'طلب شما از کارگاه',
  'home.owes': 'بدهی شما به کارگاه',
  'home.even': 'حساب شما صاف است',
  'home.debtNote': 'این بدهی از مزد کارهای بعدی‌تان کم می‌شود.',
  'home.work': 'کار پیش شما',
  'home.workHint': 'برگه‌های کاری که هنوز تکه‌ای از آن پیش شماست؛ زودترین روز برگشت اول.',
  'home.noWork': 'الان کاری پیش شما نیست.',
  'home.allWork': 'همهٔ برگه‌های کار شما',
  'home.account': 'حساب و تسویه‌های شما',
  'home.retry': 'تلاش دوباره',

  'nav.back': 'بازگشت',

  // His work orders (10.4c, ADR 0050), in the words of his slip, said to him.
  'work.title': 'برگه‌های کار شما',
  'work.withHim': 'پیش شما',
  'work.withHimHint': 'زودترین روز برگشت اول.',
  'work.done': 'برگه‌های کار قبلی',
  'work.doneHint': 'همهٔ تکه‌هایش برگشته است؛ تازه‌ترین اول.',
  'work.noneDone': 'هنوز برگهٔ کاری تمام نشده است.',
  'work.workOrder': 'برگهٔ کار {number}',
  'work.job': '{part}، {model}',
  'work.model': '{number} · {name}',
  'work.out': '{out} تکه از {quantity} پیش شماست.',
  'work.outRework': '{out} تکه از {quantity} پیش شماست، {rework} تای آن برای تعمیر.',
  'work.returnOn': 'برگشت تا {date}',
  'work.late': 'دیر شده',
  'work.cancelled': 'باطل',
  'work.settled': 'تسویهٔ {number}',
  'work.allTakenBack': 'همه پس گرفته شد',
  'work.finished': 'تمام‌شده',
  'work.nAccepted': '{count} سالم',
  'work.nRework': '{count} برای تعمیر',
  'work.nRejected': '{count} خراب',
  'work.nTakenBack': '{count} پس‌گرفته',
  'work.comma': '، ',

  // One work order: his slip, what came back, and every row written on it.
  'workOrder.job': 'کار',
  'workOrder.stage': 'نوع کار',
  'workOrder.order': 'سفارش',
  'workOrder.count': 'تعداد',
  'workOrder.pieces': '{count} تکه',
  'workOrder.countNote': 'رنگ‌ها و سایزها جدا شمرده نمی‌شوند؛ همین تعداد باید برگردد.',
  'workOrder.takenBackNote': '{taken} تکه پس گرفته شد؛ {given} تکه باید برگردد. رنگ‌ها و سایزها جدا شمرده نمی‌شوند.',
  'workOrder.issued': 'صدور',
  'workOrder.returnBy': 'برگشت',
  'workOrder.rate': 'نرخ هر تکه',
  'workOrder.settledNote': 'این برگهٔ کار در تسویهٔ {number} بسته شده است و دیگر عوض نمی‌شود.',
  'workOrder.cameBack': 'آنچه برگشته',
  'workOrder.cameBackHint': 'از تحویل‌هایی که برگشت نخورده‌اند جمع می‌شود.',
  'workOrder.given': 'داده‌شده',
  'workOrder.accepted': 'سالم',
  'workOrder.rejected': 'خراب',
  'workOrder.takenBack': 'پس‌گرفته',
  'workOrder.withHim': 'پیش شما',
  'workOrder.pay': 'مزد تکه‌های سالم تا حالا',
  'workOrder.credit': 'کم‌پرداخت',
  'workOrder.creditFor': 'بابت: {reason}',
  'workOrder.payWithCredits': 'مزد با کم‌پرداخت‌ها',
  'workOrder.rows': 'تحویل‌ها',
  'workOrder.rowsHint': 'هر چه روی این برگهٔ کار نوشته شده، به ترتیب. هیچ ردیفی پاک نمی‌شود.',
  'workOrder.noRows': 'هنوز چیزی از این برگهٔ کار تحویل نداده‌اید.',
  'workOrder.check': 'تحویل {number}',
  'workOrder.reversal': 'برگشت تحویل {number}',
  'workOrder.move': '{count} تکه از شما پس گرفته شد',
  'workOrder.cancellation': 'باطل شد: {count} تکه پس گرفته شد',
  'workOrder.reversed': 'برگشت خورد',
  'workOrder.reason': 'دلیل: {reason}',
  'workOrder.at': '{date}، ساعت {time}',
  'workOrder.receipt': 'رسید تسویهٔ {number}',

  // His account (10.4e, ADR 0051), in the words of his statement, said to him.
  'account.title': 'حساب شما',
  'account.fromSettlement': 'مانده از تسویهٔ {number}، {date}',
  'account.earnedSince': 'کارکرد و کم‌پرداخت از آن روز',
  'account.takenSince': 'پرداختی و کسر از آن روز',
  'account.earnedAll': 'همهٔ کارکرد و کم‌پرداخت',
  'account.takenAll': 'همهٔ پرداختی و کسر',
  'account.debt': 'بدهی',
  'account.ledger': 'ردیف‌های حساب',
  'account.ledgerHint': 'هر چه در حساب شما ثبت شده، تازه‌ترین بالا. هیچ ردیفی پاک نمی‌شود.',
  'account.noEntries': 'هنوز چیزی در حساب شما ثبت نشده است.',
  'account.kind.work': 'کارکرد',
  'account.kind.payment': 'پرداخت',
  'account.kind.advance': 'پیش‌پرداخت',
  'account.kind.deduction': 'کسر',
  'account.kind.credit': 'کم‌پرداخت',
  'account.workOf': 'کارکرد برگهٔ کار {number}',
  'account.creditOf': 'کم‌پرداخت برگهٔ کار {number}',
  'account.reversalOf': 'برگشت {title}، {date}',
  'account.pieces': 'تحویل {delivery}، {count} تکهٔ سالم',
  'account.sentOn': 'واریز {date} به شبای',
  'account.reference': 'پیگیری {reference}',
  'account.balanceAfter': 'مانده پس از آن',
  'account.settlement': 'تسویهٔ {number}',
  'account.settledCount': '{count} برگهٔ کار بسته شد',
  'account.balanceThen': 'ماندهٔ حساب در آن روز',

  // A settlement, as its receipt says it.
  'settlement.title': 'رسید تسویهٔ {number}',
  'settlement.workOrders': 'برگه‌های کار این تسویه',
  'settlement.workOrdersHint': 'مزد تکه‌های سالم هر برگهٔ کار، به نرخ خودش.',
  'settlement.pieces': '{count} تکهٔ سالم، هر تکه',
  'settlement.work': 'کارکرد',
  'settlement.sum': 'جمع کارکرد',
  'settlement.owed': 'طلب شما از کارگاه در آن روز',
  'settlement.owes': 'بدهی شما به کارگاه در آن روز',
  'settlement.even': 'حساب شما در آن روز صاف بود',
  'settlement.note': 'تسویه پولی جابه‌جا نمی‌کند؛ پرداخت جدا ثبت می‌شود و در حساب شما می‌آید.',
  'settlement.notFound': 'این تسویه پیدا نشد.',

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
  'production.work_order_not_found': 'این برگهٔ کار پیدا نشد.',
  'request.too_many': 'برای ورود بیش از اندازه تلاش شد. ده دقیقه صبر کنید و دوباره امتحان کنید.',
  'network.unreachable': 'ارتباط با سرور برقرار نشد. اینترنت را بررسی کنید و دوباره امتحان کنید.',
  'errors.unknown': 'کار انجام نشد. دوباره امتحان کنید.',
};

export function errorMessage(code: string | undefined): string {
  return (code && errorMessages[code]) || errorMessages['errors.unknown']!;
}
