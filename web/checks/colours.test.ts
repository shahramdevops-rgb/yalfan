import { readdirSync, readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { compile } from 'tailwindcss';
import ts from 'typescript';
import { beforeAll, describe, expect, it } from 'vitest';

// Every colour in an app comes from the named colours of its theme: web/shared/src/theme.css for the
// panel and the app (ADR 0029, ADR 0048), the store's own web/store/src/app/globals.css (ADR 0061).
// Tailwind's own palette is switched off there, so a raw colour such as `text-stone-500`, or a
// misspelt name such as `hover:bg-subtel`, makes no CSS and nothing warns: the text simply
// loses its colour. The screenshots would show a lost colour, but not under the pointer or the
// keyboard's focus, which they never picture. This test hands every colour class of each app's
// code to Tailwind's own compiler, with the app's own stylesheet, as its build does, and fails on
// each one that makes nothing.

const web = resolve(dirname(fileURLToPath(import.meta.url)), '..');

/**
 * Each app: its stylesheet, and the code its pages are built from, its own and the shared code.
 * `classes` is fewer than the app has, so a scan that read nothing fails. `named` is one of its
 * theme's colours, and `theme` the file that names them.
 */
const apps = [
  {
    name: 'panel',
    stylesheet: 'panel/src/index.css',
    sources: ['panel/src', 'shared/src'],
    classes: 50,
    named: 'bg-subtle',
    theme: 'web/shared/src/theme.css',
  },
  {
    name: 'contractor',
    stylesheet: 'contractor/src/index.css',
    sources: ['contractor/src', 'shared/src'],
    classes: 20,
    named: 'bg-subtle',
    theme: 'web/shared/src/theme.css',
  },
  {
    // The store's theme is its own, the drawing's (ADR 0061).
    name: 'store',
    stylesheet: 'store/src/app/globals.css',
    sources: ['store/src'],
    classes: 10,
    named: 'bg-canvas',
    theme: 'web/store/src/app/globals.css',
  },
];

/**
 * A utility that takes a colour, without its variants. Its other forms (`text-sm`, `ring-1`,
 * `border-e`) make CSS too. An empty rest (`bg-`) is the front of a class built from pieces.
 */
const colourUtility =
  /^!?-?(?:bg|text|border(?:-[xytbse])?|ring(?:-offset)?|inset-ring|outline|divide|fill|stroke|decoration|accent|caret|from|via|to|shadow|inset-shadow|placeholder)-(\S*)$/;

/** A colour written out instead of named: `bg-[#fff]`, `text-[oklch(…)]`, `#fff`, `rgb(…)`. */
const writtenColour = /#[0-9a-f]{3,8}\b|\b(?:rgba?|hsla?|oklch|oklab|color-mix)\(|\[color:/i;

interface Found {
  file: string;
  text: string;
}

/** A class without its variants, which may hold brackets: `data-[state=on]:bg-ink` is `bg-ink`. */
function utilityOf(word: string): string {
  let depth = 0;
  let start = 0;
  for (let index = 0; index < word.length; index++) {
    const character = word[index];
    if (character === '[' || character === '(') {
      depth++;
    } else if (character === ']' || character === ')') {
      depth--;
    } else if (character === ':' && depth === 0) {
      start = index + 1;
    }
  }
  return word.slice(start);
}

/**
 * The colour classes in a text, under any variant, and the fronts of classes built from pieces
 * (`'bg-' + tone`, `` `bg-${tone}` ``), which Tailwind can never find in the code.
 */
function colourWords(text: string): { classes: string[]; pieces: string[] } {
  const classes: string[] = [];
  const pieces: string[] = [];
  for (const word of text.split(/\s+/)) {
    const match = colourUtility.exec(utilityOf(word));
    if (match) {
      (match[1] === '' ? pieces : classes).push(word);
    }
  }
  return { classes, pieces };
}

function sourceFiles(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) {
      return sourceFiles(path);
    }
    const code = /\.tsx?$/.test(entry.name) && !/\.(test|d)\.ts$/.test(entry.name);
    return code ? [path] : [];
  });
}

/** Every string in the code, and every piece of a template string, where class names live. */
function strings(path: string): Found[] {
  const file = relative(web, path).replaceAll('\\', '/');
  const kind = path.endsWith('.tsx') ? ts.ScriptKind.TSX : ts.ScriptKind.TS;
  const source = ts.createSourceFile(path, readFileSync(path, 'utf8'), ts.ScriptTarget.Latest, true, kind);
  const found: Found[] = [];

  const visit = (node: ts.Node) => {
    if (
      ts.isStringLiteral(node) ||
      ts.isNoSubstitutionTemplateLiteral(node) ||
      ts.isTemplateHead(node) ||
      ts.isTemplateMiddle(node) ||
      ts.isTemplateTail(node)
    ) {
      found.push({ file, text: node.text });
    }
    ts.forEachChild(node, visit);
  };
  visit(source);
  return found;
}

/** A class name as it appears in a CSS selector: `hover:bg-ink/40` is `.hover\:bg-ink\/40`. */
function selectorOf(name: string): RegExp {
  const escaped = name.replace(/[^\w-]/g, (character) => `\\${character}`);
  return new RegExp(`\\.${escaped.replace(/[\\^$.*+?()[\]{}|]/g, '\\$&')}(?![\\w\\\\-])`);
}

/** Tailwind's compiler with an app's stylesheet, its imports read as the build reads them. */
async function compilerFor(stylesheet: string): Promise<(candidates: string[]) => string> {
  const path = join(web, stylesheet);
  const require = createRequire(path);
  const loadStylesheet = (id: string, base: string) => {
    const file = id.startsWith('.')
      ? resolve(base, id)
      : require.resolve(id === 'tailwindcss' ? 'tailwindcss/index.css' : id);
    return Promise.resolve({ path: file, base: dirname(file), content: readFileSync(file, 'utf8') });
  };
  const compiler = await compile(readFileSync(path, 'utf8'), { base: dirname(path), loadStylesheet });
  return (candidates) => compiler.build(candidates);
}

const builds = new Map<string, (candidates: string[]) => string>();

beforeAll(async () => {
  for (const app of apps) {
    builds.set(app.name, await compilerFor(app.stylesheet));
  }
});

describe('colours', () => {
  it.each(apps)(
    'Tailwind makes CSS for a named colour in the $name, and none for its palette or a misspelt name',
    (app) => {
      const css = builds.get(app.name)!([app.named, 'text-stone-500', 'hover:bg-subtel']);

      expect(css).toMatch(selectorOf(app.named));
      expect(css).not.toMatch(selectorOf('text-stone-500'));
      expect(css).not.toMatch(selectorOf('hover:bg-subtel'));
    },
  );

  // Tailwind scans only the app's own folder by itself: a class in the shared code would pass the
  // test below, which hands the classes to the compiler directly, yet the app's build would make no
  // CSS for it (found by the review of 10.4, ADR 0048 point 9).
  it.each(apps)("the $name's stylesheet names every source outside its own folder with @source", (app) => {
    const stylesheet = join(web, app.stylesheet);
    const own = join(web, app.name);
    const css = readFileSync(stylesheet, 'utf8');
    const missing = app.sources
      .map((source) => join(web, source))
      .filter((source) => relative(own, source).startsWith('..'))
      .map((source) => relative(dirname(stylesheet), source).replaceAll('\\', '/'))
      .filter((path) => !css.includes(`@source '${path}';`));

    expect(missing).toEqual([]);
  });

  it('finds a colour class under any variant, and a class built from pieces', () => {
    const { classes, pieces } = colourWords(
      'px-2 text-sm data-[state=on]:bg-stone-500 aria-[checked=true]:text-red-700 [&>p]:text-muted @md:ring-line bg-',
    );

    expect(classes).toEqual([
      'text-sm',
      'data-[state=on]:bg-stone-500',
      'aria-[checked=true]:text-red-700',
      '[&>p]:text-muted',
      '@md:ring-line',
    ]);
    expect(pieces).toEqual(['bg-']);
  });

  it.each(apps)('every colour class in the $name is one of the named colours', (app) => {
    const found = app.sources.flatMap((source) => sourceFiles(join(web, source))).flatMap(strings);
    const problems: string[] = [];
    const classes = new Map<string, string>();

    for (const { file, text } of found) {
      if (writtenColour.test(text)) {
        problems.push(`${file}: a colour written out, «${text.trim()}»: use a named colour from ${app.theme}`);
      }
      const words = colourWords(text);
      for (const piece of words.pieces) {
        problems.push(`${file}: «${piece}…» builds a class from pieces, which Tailwind never finds: write it in full`);
      }
      for (const word of words.classes) {
        if (!classes.has(word)) {
          classes.set(word, file);
        }
      }
    }

    const css = builds.get(app.name)!([...classes.keys()]);
    for (const [name, file] of classes) {
      if (!selectorOf(name).test(css)) {
        problems.push(`${file}: «${name}» makes no CSS: use a named colour from ${app.theme} (docs/design/UI.md)`);
      }
    }

    expect(problems).toEqual([]);
    // The scan reads the code at all: the panel has some eighty different colour classes.
    expect(classes.size).toBeGreaterThan(app.classes);
  });
});
