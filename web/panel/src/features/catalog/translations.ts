// A model's texts on the store's Arabic and English pages, as the panel types them (task 11.5c, ADR 0084),
// kept apart from the component so they are tested without a browser. Every one is optional: until it is
// typed, the store shows the Persian.
import { fieldCode, type Problem } from '@yalfan/shared/api/problem';
import type { components } from '../../shared/api/schema';
import { errorMessage, type MessageKey } from '../../shared/i18n/fa';
import type { ProductDetails } from './productsApi';

/** The store's languages beside Persian, in the order they are typed: the API's codes. */
export const languages = ['ar', 'en'] as const satisfies readonly (keyof components['schemas']['NameTranslations'])[];
export type Language = (typeof languages)[number];

export const languageNames: Record<Language, MessageKey> = { ar: 'language.ar', en: 'language.en' };

/** For the element that shows or takes a text in the language, inside the panel's Persian. */
export const writtenIn = (language: Language) => ({ lang: language, dir: language === 'en' ? 'ltr' : 'rtl' }) as const;

/** What the form has: the texts as they are typed, '' for none, a size's by its id. */
export interface TypedTexts {
  name: string;
  description: string;
  sizes: Record<string, string>;
}

/** What each size's Persian name was last called in the language, on any model. */
export type SizeOffers = components['schemas']['SizeTranslationOffer'][];

export const savedTexts = (product: ProductDetails, language: Language): TypedTexts => ({
  name: product.translations[language]?.name ?? '',
  description: product.translations[language]?.description ?? '',
  sizes: Object.fromEntries(product.sizes.map((size) => [size.id, size.translations[language] ?? ''])),
});

/** What another model already calls this size, when this one has no name for it yet: «بزرگ» is «Large» on each. */
export const offeredFor = (
  size: ProductDetails['sizes'][number],
  language: Language,
  offers: SizeOffers | undefined,
): string | undefined =>
  size.translations[language] === null ? offers?.find((offer) => offer.name === size.name)?.translation : undefined;

export function sameTexts(one: TypedTexts, other: TypedTexts): boolean {
  const same = (a: string, b: string | undefined) => a.trim() === (b ?? '').trim();
  return (
    same(one.name, other.name) &&
    same(one.description, other.description) &&
    Object.entries(one.sizes).every(([id, name]) => same(name, other.sizes[id]))
  );
}

/** Whether the store's page in the language still has something in Persian under the model's own name. */
export const isPartly = (product: ProductDetails, language: Language): boolean =>
  (product.description !== null && !product.translations[language]?.description) ||
  product.sizes.some((size) => size.translations[language] === null);

/** What is wrong with each box, by the box: `name`, `description`, or a size's id. */
export type TextErrors = Record<string, string | undefined>;

/** The API's refusal at the boxes it names; none when it names no box. A name another model has is the name's. */
export function refusedTexts(problem: Problem, sizeIds: readonly string[]): TextErrors {
  if (problem.code === 'catalog.name_taken') {
    return { name: errorMessage(problem.code) };
  }

  const errors: TextErrors = {};
  const read = (box: string, field: string) => {
    const code = fieldCode(problem, field);
    if (code) {
      errors[box] = errorMessage(code);
    }
  };

  read('name', 'name');
  read('description', 'description');
  sizeIds.forEach((id, index) => read(id, `sizes[${String(index)}].name`));
  return errors;
}
