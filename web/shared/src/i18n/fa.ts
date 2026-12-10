// The words of the shared code itself, such as «ریال» under every amount (ADR 0048). Each app
// spreads them into its own messages (src/shared/i18n/fa.ts in the panel), so a word every app
// shows is written once, and each app still finds all its words through its own t().

export const sharedMessages = {
  'money.rial': 'ریال',
  'money.toman': 'تومان',
  'money.tomanAndRial': '{toman} تومان و {rial} ریال',
  'money.negative': 'منفی {words}',

  // The login form of both doors (ADR 0049): the same steps and words at the panel and the app.
  'login.mobileLabel': 'شمارهٔ موبایل',
  'login.mobileHint': 'مثل ۰۹۱۲۱۲۳۴۵۶۷',
  'login.sendCode': 'دریافت کد',
  'login.codeLabel': 'کد پیامک‌شده',
  'login.submit': 'ورود',
  'login.resend': 'ارسال دوباره کد',
  'login.resendIn': 'ارسال دوباره تا {time} دیگر',
  'login.changeMobile': 'تغییر شماره',
  'login.codeFormat': 'کد باید ۶ رقم باشد.',
  'login.devCode': 'کد ورود:',
  'login.devCodeNote': 'فقط در حالت توسعه، تا وقتی پنل پیامک وصل شود.',
};

export type SharedMessageKey = keyof typeof sharedMessages;

/** Fills the {name} placeholders of a text; a placeholder with no value stays as it is. */
export function fillText(text: string, params?: Record<string, string | number>): string {
  if (!params) {
    return text;
  }

  return text.replace(/\{(\w+)\}/g, (placeholder, name: string) =>
    name in params ? String(params[name]) : placeholder,
  );
}

/** A word of the shared code, with its placeholders filled in. */
export function t(key: SharedMessageKey, params?: Record<string, string | number>): string {
  return fillText(sharedMessages[key], params);
}
