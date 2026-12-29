import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { expect, it } from 'vitest';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../panel/src/shared/i18n/fa';
import { helpTopics, type HelpTopic } from '../panel/src/shared/i18n/help.fa';

// The how-to as the API holds it for the assistant (task 3.11, ADR 0092): written out here, because its buttons' names
// are read from the screens' own words, and committed there, because the text the model is given must not come from a
// browser. Kept equal by this test, as the API's contracts are by theirs (ADR 0014).
const file = fileURLToPath(new URL('../../src/Yalfan.Application/Assistant/how-to.fa.json', import.meta.url));

const textOf = ({ intro, steps, mistake, notes = [] }: HelpTopic) =>
  [
    intro,
    ...steps.map((step, index) => `${toPersianDigits(String(index + 1))}. ${step}`),
    mistake && `${t('help.mistake')}: ${mistake}`,
    ...notes.map((note) => `- ${note}`),
  ]
    .filter(Boolean)
    .join('\n');

const written = `${JSON.stringify(
  helpTopics.map((topic) => ({
    id: topic.slug,
    title: topic.title,
    managersOnly: topic.managersOnly ?? false,
    text: textOf(topic),
  })),
  null,
  2,
)}\n`;

it('is held by the API as it is written here', () => {
  const held = existsSync(file) ? readFileSync(file, 'utf8').replaceAll('\r\n', '\n') : '';
  if (held !== written) {
    // Rewritten, so `git diff` shows what the assistant will read differently.
    writeFileSync(file, written);
  }

  expect(
    held === written,
    `the how-to changed, so ${file} was rewritten: review it and commit it with the change`,
  ).toBe(true);
});

// All of it goes to the model with each question, so its length is what a question costs, and a small model holds only so
// much: 16,384 tokens for one of those looked at, which this many letters stay well under. Past it, ADR 0092 is opened
// again: pieces chosen by a search first, or a larger model. 22,000 until 11.7b (ADR 0092 point 6).
it('is short enough to go whole with each question', () => {
  expect(written.length).toBeLessThan(24_000);
});
