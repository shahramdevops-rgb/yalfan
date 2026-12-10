// The words of the shared code itself, such as «ریال» under every amount (ADR 0048). Each app
// spreads them into its own messages (src/shared/i18n/fa.ts in the panel), so a word every app
// shows is written once, and each app still finds all its words through its own t().

export const sharedMessages = {
  'money.rial': 'ریال',
  'money.toman': 'تومان',
  'money.tomanAndRial': '{toman} تومان و {rial} ریال',
  'money.negative': 'منفی {words}',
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
