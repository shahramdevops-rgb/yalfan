import type { Messages } from '../i18n/messages';
import type { BagCard } from './cards';
import type { ColourCode, StoreCatalog } from './catalog';

// The store's search (11.3d, ADR 0065): the cards whose names hold every word a visitor typed, in any
// of the store's languages and however the words are spelled. Run by the store's server over its own
// copies of the catalog, so a search asks nothing of the API.

/** As much of what was typed as is read, in letters and in words: enough for any bag's whole name. */
export const longestSearch = 60;
const mostWords = 8;

/**
 * What a visitor typed, as it is kept in the address and shown back: one line, no longer than is read.
 * Cut by whole characters, since half of one (an emoji's) cannot be written in an address. Nothing when
 * it has no letter or digit to look for, so a search for «؟» opens every bag.
 */
export function searchText(typed: string): string {
  const text = [...typed.replace(/[\p{Cc}\p{Cs}\p{Bidi_Control}\s]+/gu, ' ').trim()]
    .slice(0, longestSearch)
    .join('')
    .trim();
  return wordsOf(text).length > 0 ? text : '';
}

/**
 * A text's words as the search compares them, so that the same name is the same whatever keyboard or
 * habit wrote it:
 * - a letter without its marks and in one form: «آ» as «ا», «ؤ» as «و», the Arabic «ي» and «ك» as the
 *   Persian «ی» and «ک», «ة» as «ه», capitals as small letters;
 * - a digit in one script: «۱۰۳» and «١٠٣» as 103;
 * - a word ended by anything that is not a letter or a digit, the half-space among them.
 */
export const wordsOf = (text: string): string[] => comparable(text).match(/[\p{L}\p{N}]+/gu) ?? [];

const comparable = (text: string) =>
  text
    .normalize('NFKD')
    // The marks set apart above, and what is drawn but not read: the tatweel of «كـيف».
    .replace(/[\p{M}ـ]/gu, '')
    .toLowerCase()
    .replace(/[يى]/g, 'ی')
    .replace(/ك/g, 'ک')
    .replace(/[ةەہھ]/g, 'ه')
    // The last four bits of a digit's code, Arabic or Persian, are the digit.
    .replace(/[٠-٩۰-۹]/g, (digit) => String(digit.charCodeAt(0) & 0xf));

/**
 * The words of a search: a text's, with a bag's code kept whole, «102-1», whatever dash and spaces are in
 * it, since its two numbers apart would be a model and nothing (task 11.4n).
 */
const wordsTyped = (search: string): string[] =>
  [...comparable(search).matchAll(/(\d+)\s*[\p{Pd}\u2212]\s*(\d+)(?![\p{L}\p{N}])|[\p{L}\p{N}]+/gu)].map(
    ([word, model, bag]) => (model && bag ? `${model}-${bag}` : word),
  );

/** Arabic's «ال» at the head of a word long enough to be one without it: «الكتف» is «كتف» too. */
const withoutArticle = (word: string) => (/^ال.{3,}/.test(word) ? word.slice(2) : null);

/**
 * What a name is found by: itself from each of its words on, its spaces left out. So «پشتی» finds
 * «کوله‌پشتی», which is also found written together or apart, while «آبی» does not find «گلابی».
 */
function startsOf(name: string): string[] {
  const words = wordsOf(name);
  return words.flatMap((word, index) => {
    const rest = words.slice(index).join('');
    const bare = withoutArticle(word);
    return bare === null ? [rest] : [rest, rest.slice(2)];
  });
}

export interface SearchedIn {
  /**
   * The store's catalogs to look in, one per language: a bag is found by its name in any of them, so
   * «green» finds a green bag on a Persian page, and the search stays when the language is switched.
   */
  catalogs: readonly StoreCatalog[];
  /**
   * Words true of every bag, from each language's `search.everyBag`, so that «کیف سبز» finds a green
   * backpack too. Whole words only: by its start, as a name is, «پار» or "mo" would find every bag.
   */
  everyBag: readonly string[];
  /**
   * Each colour's names, from each language's `colours` and `alsoColours` («،» between several),
   * so that «سرمه‌ای», «سورمه‌ای», «كحلي» and "navy" each find a navy bag on every page (ADR 0069).
   */
  colourNames: readonly Partial<Record<ColourCode, string>>[];
}

/** The words of the store's languages a search reads besides the catalogs': each language's messages. */
export function searchWords(languages: readonly Messages[]): Omit<SearchedIn, 'catalogs'> {
  return {
    everyBag: languages.map((words) => words.search.everyBag),
    colourNames: languages.flatMap((words) => [words.colours, words.alsoColours]),
  };
}

/**
 * The cards a search finds, in the order they came. Every word typed must be in a card: in its model's
 * name, its group, its fabric, one of its prints or one of its colours, or be its model's number, as the workshop says it on
 * the phone («مدل ۱۰۳»), or its own code, as its page gives it («۱۰۳-۲»). Words typed apart may stand
 * together in a name, and the other way round.
 */
export function cardsFound(
  cards: readonly BagCard[],
  search: string,
  { catalogs, everyBag, colourNames }: SearchedIn,
): BagCard[] {
  const words = wordsTyped(search).slice(0, mostWords);
  if (words.length === 0) {
    return [...cards];
  }

  const models = new Map<number, string[]>();
  // Each kind apart: a group and a print may have one number.
  const groups = new Map<number, string[]>();
  const fabrics = new Map<string, string[]>();
  const prints = new Map<number, string[]>();
  for (const catalog of catalogs) {
    for (const bag of catalog.bags) {
      add(models, bag.number, bag.name.text);
    }
    catalog.groups.forEach((group) => add(groups, group.number, group.name.text));
    catalog.fabrics.forEach((fabric) => add(fabrics, fabric.id, fabric.name.text));
    catalog.prints.forEach((print) => add(prints, print.number, print.name.text));
  }
  const colours = new Map<ColourCode, string[]>();
  for (const names of colourNames) {
    for (const [colour, list] of Object.entries(names) as [ColourCode, string][]) {
      list.split('،').forEach((name) => add(colours, colour, name));
    }
  }
  const ofEvery = new Set(everyBag.flatMap((list) => list.split('،')).map((word) => wordsOf(word).join('')));

  return cards.filter((card) => {
    const starts = [
      ...(models.get(card.number) ?? []),
      ...((card.group && groups.get(card.group.number)) ?? []),
      ...((card.fabric && fabrics.get(card.fabric.id)) ?? []),
      ...card.prints.flatMap((print) => prints.get(print.number) ?? []),
      ...card.colours.flatMap((colour) => colours.get(colour) ?? []),
    ];
    const number = String(card.number);
    const code = `${card.number}-${card.key}`;
    const has = (typed: string) => {
      // A name may have such numbers in it too, and is compared without what stands between them.
      const word = typed.replaceAll('-', '');
      const bare = withoutArticle(word);
      const forms = bare === null ? [word] : [word, bare];
      return (
        typed === number ||
        typed === code ||
        forms.some((form) => ofEvery.has(form) || starts.some((start) => start.startsWith(form)))
      );
    };
    return everyWordIn(words, has);
  });
}

/** Whether the words, each alone or some neighbours read together, are all there. */
function everyWordIn(words: readonly string[], has: (typed: string) => boolean): boolean {
  /** Whether the words up to each place are all there. */
  const upTo = [true];
  for (let end = 1; end <= words.length; end++) {
    upTo[end] = upTo.slice(0, end).some((found, start) => found && has(words.slice(start, end).join('')));
  }
  return upTo[words.length] ?? true;
}

function add<K>(names: Map<K, string[]>, key: K, name: string) {
  names.set(key, [...(names.get(key) ?? []), ...startsOf(name)]);
}
