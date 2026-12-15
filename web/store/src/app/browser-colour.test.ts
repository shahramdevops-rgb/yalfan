import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import browser from './browser-colour.json';

// A colour the page cannot name by role is the theme's value written out, and a test holds it to the
// theme (docs/design/UI.md, the panel's manifests): here the browser's bar above the store, the
// page's cream, so a change of the cream in globals.css that forgets it fails here.

const stylesheet = readFileSync(new URL('./globals.css', import.meta.url), 'utf8');

describe("the browser's bar above the store", () => {
  it("is the page's cream", () => {
    const canvas = /--color-canvas:\s*(#[0-9a-f]{6});/i.exec(stylesheet)?.[1];
    expect(canvas).toBeDefined();
    expect(browser.themeColor).toBe(canvas);
  });
});
