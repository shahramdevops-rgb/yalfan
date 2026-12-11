import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';
import { describe, expect, it } from 'vitest';

// The workshop's words are the same in both apps and in the SMS (task 10.1c, docs/design/sms.md).
// A work order is «برگهٔ کار», never a bare «برگه», which says nothing when it is read alone among
// a contractor's messages. A credit is «کم‌پرداخت», because the developer did not know the word
// «جبران», so the operator may not either. This test reads every string in each app's code, the
// shared code included, and fails on either old word, so a new message cannot bring one back.

const web = resolve(dirname(fileURLToPath(import.meta.url)), '..');

/**
 * Each app's code, its own and the shared code. `workOrders` is fewer strings than the app has
 * that say «برگهٔ کار», so a scan that reads nothing fails.
 */
const apps = [
  { name: 'panel', sources: ['panel/src', 'shared/src'], workOrders: 50 },
  { name: 'contractor', sources: ['contractor/src', 'shared/src'], workOrders: 5 },
];

/**
 * «برگه» with no «کار» after it. «برگهٔ کار ۳۱», «برگه‌های کار شما» and «برگهٔ کاری» pass; the
 * ezafe is U+0654 and the plural's joiner U+200C, as the messages write them.
 */
const bareWorkOrder = /برگه(?!ٔ کار|‌های کار)/;
const workOrder = /برگهٔ کار/;
const oldCredit = /جبران/;

interface Found {
  file: string;
  text: string;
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

/** Every string in the code, and every piece of a template string. Comments are not read. */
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
      ts.isTemplateTail(node) ||
      ts.isJsxText(node)
    ) {
      found.push({ file, text: node.text });
    }
    ts.forEachChild(node, visit);
  };
  visit(source);
  return found;
}

describe.each(apps)('the words of $name', ({ sources, workOrders }) => {
  const found = sources.flatMap((dir) => sourceFiles(join(web, dir))).flatMap(strings);

  it('says «برگهٔ کار» for a work order, never a bare «برگه»', () => {
    expect(found.filter((string) => workOrder.test(string.text)).length).toBeGreaterThan(workOrders);
    expect(found.filter((string) => bareWorkOrder.test(string.text))).toEqual([]);
  });

  it('says «کم‌پرداخت» for a credit, never «جبران»', () => {
    expect(found.filter((string) => oldCredit.test(string.text))).toEqual([]);
  });
});
