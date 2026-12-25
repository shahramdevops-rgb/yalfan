// What the how-to works out (task 3.5b, ADR 0091), kept apart from the components so it is tested
// without a browser: the piece an address names, and the pieces a typed question finds.
import { normalizePersianName } from '../../shared/format/persianName';
import { helpFillers, helpTopics, type HelpSlug, type HelpTopic } from '../../shared/i18n/help.fa';

/** The how-to's own page, and a piece's. */
export const helpAddress = '/help';
export const topicAddress = (slug: HelpSlug) => `${helpAddress}/${slug}`;

export const findTopic = (slug: string | undefined): HelpTopic | undefined =>
  helpTopics.find((topic) => topic.slug === slug);

/**
 * The words of a text as people type them: «پیش‌پرداخت» and «پیش پرداخت» the same, «آماده» and
 * «اماده» too, no quotation or question marks, and no hamza over «برگهٔ».
 */
function wordsOf(text: string): string[] {
  return normalizePersianName(text)
    .toLowerCase()
    .replace(/[\u0610-\u061a\u064b-\u065f\u0670]/g, '')
    .replace(/[آأإ]/g, 'ا')
    .replace(/[^\p{L}\p{N}]+/gu, ' ')
    .trim()
    .split(' ')
    .filter(Boolean);
}

const fillers = new Set(wordsOf(helpFillers));

/** «سفارش» is found by «سفا», still being typed, and by «سفارشو», as it is said. */
const saysIt = (words: readonly string[], typed: string) =>
  words.some((word) => word.startsWith(typed) || (word.length >= 3 && typed.startsWith(word)));

const searchable = helpTopics.map((topic) => ({
  topic,
  // What it is about counts for more than what its text mentions on the way.
  about: wordsOf(`${topic.title} ${topic.asked}`),
  text: wordsOf([topic.intro, ...topic.steps, topic.mistake, ...(topic.notes ?? [])].filter(Boolean).join(' ')),
}));

/**
 * The pieces that answer a question typed as people ask it («پول پیمانکارو چجوری بدم»), the best
 * first: those that hold the most of its words, and among them those that are about them. Null when
 * nothing that says a job is typed yet, which is no search; empty when no piece holds any of it.
 */
export function findTopics(question: string): HelpTopic[] | null {
  const typed = wordsOf(question).filter((word) => !fillers.has(word));
  if (typed.length === 0) {
    return null;
  }

  const scored = searchable.map(({ topic, about, text }) => {
    const said = typed.map((word) => (saysIt(about, word) ? 3 : saysIt(text, word) ? 1 : 0));
    return {
      topic,
      held: said.filter((points) => points > 0).length,
      points: said.reduce<number>((sum, points) => sum + points, 0),
    };
  });
  const most = Math.max(...scored.map((each) => each.held));

  return most === 0
    ? []
    : scored
        .filter((each) => each.held === most)
        .sort((a, b) => b.points - a.points)
        .map((each) => each.topic);
}

/** A text cut at its quoted words, so a button's name stands out in a sentence. */
export const quotedParts = (text: string) =>
  text
    .split(/(«[^»]*»)/)
    .filter(Boolean)
    .map((part) => ({ part, quoted: part.startsWith('«') }));
