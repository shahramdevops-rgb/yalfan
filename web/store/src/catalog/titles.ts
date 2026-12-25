import { fill } from '../i18n/numbers';
import type { Messages } from '../i18n/messages';
import { upperFirst } from './cards';
import type { StoreText } from './catalog';
import { subjectOf, type Choice } from './choice';

/** A list's title in parts: a name of the catalog, in the language it is really in, and the page's words around it. */
export interface TitleParts {
  before: string;
  name: StoreText | null;
  after: string;
}

/**
 * What a list is called: its group's name, the bags of its one print or one colour («کیف پلنگی», «کیف زرد»; ADR
 * 0088), or every bag. A print is named as the workshop typed it, but for a title's first letter.
 */
export function titleParts(choice: Choice, words: Messages): TitleParts {
  const subject = subjectOf(choice);
  if (subject && 'print' in subject) {
    const [before = '', after = ''] = words.list.printTitle.split('{print}');
    const { text, lang } = subject.print.name;
    return { before, name: { text: before === '' ? upperFirst(text) : text, lang }, after };
  }
  const plain = subject
    ? upperFirst(fill(words.list.colourTitle, { colour: words.colours[subject.colour] }))
    : words.shell.all;
  return choice.group ? { before: '', name: choice.group.name, after: '' } : { before: plain, name: null, after: '' };
}

/** The title as plain text, for the browser's tab and a search engine; its heading is `ListTitle`. */
export function listTitle(choice: Choice, words: Messages): string {
  const { before, name, after } = titleParts(choice, words);
  return `${before}${name?.text ?? ''}${after}`;
}

/**
 * A list in one line, for a search engine and a messenger. Only every bag's and a group's speak of Persian
 * patterns: a leopard print is not one, and a colour says nothing of it.
 */
export function listDescription(choice: Choice, words: Messages): string {
  const title = listTitle(choice, words);
  if (subjectOf(choice)) {
    return fill(words.list.subjectDescription, { title });
  }
  return choice.group ? fill(words.list.groupDescription, { group: title }) : words.list.description;
}
