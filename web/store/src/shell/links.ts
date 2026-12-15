import type { Locale } from '../i18n/locales';

// The store's addresses, in one place, so the header, the footer and the menu lead to the same pages.
// The list (11.3), the story and the contact page (11.3c) are built after the shell; until then their
// links lead to the store's own "not found", in the visitor's language. The store is not public before
// 11.7.

export const links = {
  home: (locale: Locale) => `/${locale}`,
  /** Every bag, or one group's: the list's own filter, kept in the address (the brief). */
  bags: (locale: Locale, groupId?: string) =>
    groupId ? `/${locale}/bags?group=${encodeURIComponent(groupId)}` : `/${locale}/bags`,
  story: (locale: Locale) => `/${locale}/story`,
  contact: (locale: Locale) => `/${locale}/contact`,
};
