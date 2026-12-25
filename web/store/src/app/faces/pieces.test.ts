import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

// The two pieces of the store's faces (src/app/fonts.ts, ADR 0089) are cut from the packages' files by hand,
// so nothing else would notice that the package has moved on or that a letter fell between two of them.

const read = (path: string) => readFileSync(fileURLToPath(new URL(path, import.meta.url)), 'utf8');

/** The version of each package the pieces were cut from. Cut them again before changing one: ADR 0089. */
const cutFrom = { vazirmatn: '5.3.0', 'cormorant-garamond': '5.3.0' };

/** The letters vazirmatn-marks.woff2 was cut for. Another list here needs another piece, or a letter is in no face. */
const marksCutFor =
  'U+0020-0022, U+0025-002F, U+003A-003B, U+003F, U+0045, U+004E, U+00A0, U+00A9, U+00AB, U+00B7, U+00BB, U+00D7, U+2013-2014, U+2018-2019, U+201C-201D, U+2026';

/** What a face of fonts.ts is declared for, as it is written there. */
const declaredFor = (face: string) =>
  new RegExp(`const ${face} = localFont\\(\\{.*?value:\\s*'([^']+)'`, 's').exec(read('../fonts.ts'))?.[1];

/** The letters of it. */
function lettersOf(face: string): Set<number> {
  return new Set(
    declaredFor(face)
      ?.split(', ')
      .flatMap((range) => {
        const [from = 0, to = from] = range
          .replace('U+', '')
          .split('-')
          .map((code) => parseInt(code, 16));
        return Array.from({ length: to - from + 1 }, (_, place) => from + place);
      }),
  );
}

describe('the pieces of the store’s faces', () => {
  it.each(Object.entries(cutFrom))('are cut from the %s the store has', (name, version) => {
    const { version: installed } = JSON.parse(
      read(`../../../../node_modules/@fontsource-variable/${name}/package.json`),
    ) as { version: string };
    expect(installed).toBe(version);
  });

  it('are declared for the letters they were cut for', () => {
    expect(declaredFor('vazirmatnMarks')).toBe(marksCutFor);
  });

  it('leave no letter to neither file, and none to both', () => {
    const [whole, marks, rest] = ['vazirmatnLatin', 'vazirmatnMarks', 'vazirmatnLatinRest'].map(lettersOf);
    expect(marks!.size).toBeGreaterThan(30);
    expect([...marks!].filter((letter) => rest!.has(letter))).toEqual([]);
    expect([...marks!, ...rest!].sort((a, b) => a - b)).toEqual([...whole!].sort((a, b) => a - b));
  });
});
