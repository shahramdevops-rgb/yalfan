import type { Locale } from './locales';

// Numbers as each language writes them (docs/design/store.md): Persian digits in Persian, the
// Arabic-Indic ones in Arabic, as in Iraq and the Gulf, Latin ones in English. The digits of Arabic
// are asked for by name, since plain `ar` gives Latin ones.
const tags: Record<Locale, string> = { fa: 'fa-IR', ar: 'ar-u-nu-arab', en: 'en' };

const formats = {
  fa: new Intl.NumberFormat(tags.fa),
  ar: new Intl.NumberFormat(tags.ar),
  en: new Intl.NumberFormat(tags.en),
} satisfies Record<Locale, Intl.NumberFormat>;

export function numberIn(locale: Locale, value: number): string {
  return formats[locale].format(value);
}

/** A code as it stands on the bag's label, in the language's digits and never grouped: «۱۰۹-۳». */
export function codeIn(locale: Locale, code: string): string {
  return code.replace(/\d/g, (digit) => numberIn(locale, Number(digit)));
}

/**
 * A counted noun in each of its language's forms: Persian has one, English two, Arabic six
 * («حقيبة واحدة», «حقيبتان», «٣ حقائب»). `{n}` is the number, where the form names it. A test holds
 * each language to the forms its own rules ask for.
 */
export type CountForms = Partial<Record<Intl.LDMLPluralRule, string>> & { other: string };

export function countIn(locale: Locale, forms: CountForms, count: number): string {
  const form = forms[new Intl.PluralRules(locale).select(count)] ?? forms.other;
  return fill(form, { n: numberIn(locale, count) });
}

/** A sentence with its `{names}` filled in: «صفحهٔ {page} از {pages}». */
export function fill(text: string, values: Record<string, string>): string {
  return text.replace(/\{(\w+)\}/g, (hole, name: string) => values[name] ?? hole);
}
