import type { checkoutWords } from '../i18n/checkout';

export type LoginError = keyof typeof checkoutWords.errors;

/** Where the login stands after a form of it is sent. */
export type LoginAnswer =
  | { step: 'number'; mobile: string; error: LoginError | null }
  | {
      step: 'code';
      mobile: string;
      error: LoginError | null;
      /** Seconds until another code can be asked for; nothing when that has not changed. */
      resendAfter: number | null;
      /** On the developer's machine alone. */
      developmentCode?: string;
    }
  | { step: 'done' };

/** What each button of the login's form asks for: its name in the form is `do`. */
export type LoginAsk = 'send' | 'again' | 'check' | 'change';

export const firstAnswer: LoginAnswer = { step: 'number', mobile: '', error: null };

/** A mobile number as it is read out, `0912 123 4567`; one written in another way stays as he typed it. */
export function mobileShown(mobile: string): string {
  return mobile.replace(/^([0۰]\S{3})(\S{3})(\S{4})$/, '$1 $2 $3');
}

/** The time left as a clock shows it: `1:45`. */
export function clockOf(seconds: number): string {
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
}
