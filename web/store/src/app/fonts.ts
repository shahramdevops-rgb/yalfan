import localFont from 'next/font/local';

// The store's faces, served from its own address, never from Google Fonts, which loads from a server
// abroad a visitor in Iran may not reach (docs/design/store-brief.md, "Changed for Yalfan"). Next.js
// gives each file a name that changes with its content, so it is kept for a year, and writes a
// fallback face sized to each, so the text does not jump when the face arrives (the brief: CLS 0).
// The files are the Fontsource packages' (OFL), the same as the drawing's, from the workspace's
// node_modules, so a font is upgraded and audited like any package (ADR 0059).

// Vazirmatn comes in two files, Arabic letters and Latin ones, so a Persian page with no Latin word
// loads no Latin file. Each is a face of its own with the letters it covers (`unicode-range`, as the
// package's own CSS has them), and the text's stack names both (src/app/globals.css): the browser
// takes each letter from the first face that has it.

/**
 * Persian and Arabic letters, and the joiners between them. Preloaded on every page, English ones
 * too, since a name with no English row yet shows in Persian there (ADR 0060 point 13).
 */
export const vazirmatnArabic = localFont({
  src: '../../../node_modules/@fontsource-variable/vazirmatn/files/vazirmatn-arabic-wght-normal.woff2',
  weight: '100 900',
  display: 'swap',
  variable: '--font-vazirmatn-arabic',
  // Its fallback would be Arial sized to Latin letters this file has not got, put before the Latin
  // face in the stack, and so would take every Latin letter. The Latin face's fallback stands for both.
  adjustFontFallback: false,
  declarations: [
    {
      prop: 'unicode-range',
      value:
        'U+0600-06FF, U+0750-077F, U+0870-088E, U+0890-0891, U+0897-08E1, U+08E3-08FF, U+200C-200E, U+2010-2011, U+204F, U+2E41, U+FB50-FDFF, U+FE70-FE74, U+FE76-FEFC',
    },
  ],
});

/**
 * Latin letters, digits and punctuation: an English page's text, and a Latin word on a Persian page.
 * Not preloaded, since a Persian or Arabic page has few Latin letters, if any; an English page gets
 * it with its stylesheet, its sized fallback holding the place.
 */
export const vazirmatnLatin = localFont({
  src: '../../../node_modules/@fontsource-variable/vazirmatn/files/vazirmatn-latin-wght-normal.woff2',
  weight: '100 900',
  display: 'swap',
  variable: '--font-vazirmatn-latin',
  preload: false,
  declarations: [
    {
      prop: 'unicode-range',
      value:
        'U+0000-00FF, U+0131, U+0152-0153, U+02BB-02BC, U+02C6, U+02DA, U+02DC, U+0304, U+0308, U+0329, U+2000-206F, U+20AC, U+2122, U+2191, U+2193, U+2212, U+2215, U+FEFF, U+FFFD',
    },
  ],
});

/** The wordmark «Yalfan» on every page, and English headings. Preloaded: the wordmark is at the top. */
export const cormorant = localFont({
  src: '../../../node_modules/@fontsource-variable/cormorant-garamond/files/cormorant-garamond-latin-wght-normal.woff2',
  weight: '300 700',
  display: 'swap',
  variable: '--font-cormorant',
  adjustFontFallback: 'Times New Roman',
});
