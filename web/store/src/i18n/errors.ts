import type { Locale } from './locales';

/** What a page that failed says. */
export interface ErrorWords {
  title: string;
  text: string;
  retry: string;
}

/**
 * The error pages' words, apart from the other messages: those two pages run in the browser, so what they import is
 * sent with every page of the store, and every message in three languages came with it (ADR 0089 point 21). The
 * languages' own files take their `error` from here.
 */
export const errorWords: Record<Locale, ErrorWords> = {
  fa: {
    title: 'این صفحه الان باز نشد',
    text: 'فروشگاه نتوانست فهرست کیف‌ها را بخواند. چند لحظهٔ دیگر دوباره امتحان کنید.',
    retry: 'دوباره امتحان کنید',
  },
  ar: {
    title: 'لم تُفتح هذه الصفحة الآن',
    text: 'لم يتمكن المتجر من قراءة قائمة الحقائب. حاول مرة أخرى بعد لحظات.',
    retry: 'حاول مرة أخرى',
  },
  en: {
    title: 'This page did not open',
    text: 'The store could not read its list of bags. Try again in a moment.',
    retry: 'Try again',
  },
};
