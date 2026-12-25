import localFont from 'next/font/local';

// The store's faces, served from its own address, never from Google Fonts, which loads from a server
// abroad a visitor in Iran may not reach (docs/design/store-brief.md, "Changed for Yalfan"). Next.js
// gives each file a name that changes with its content, so it is kept for a year, and writes a
// fallback face sized to each, so the text does not jump when the face arrives (the brief: CLS 0).
// The files are the Fontsource packages' (OFL), the same as the drawing's, from the workspace's
// node_modules, so a font is upgraded and audited like any package (ADR 0059).

// Vazirmatn comes in two files, Arabic letters and Latin ones. Each is a face of its own with the letters it
// covers (`unicode-range`, as the package's own CSS has them), and the text's stack names both
// (src/app/globals.css): the browser takes each letter from the first face that has it.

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
 * Latin letters, digits and punctuation, on an English page. Not preloaded: the page gets it with its
 * stylesheet, its sized fallback holding the place.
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

// A Persian or Arabic page has almost no Latin letter, yet it took the whole file above, 34 KB beside its
// first photo, for the spaces between its words, its punctuation and the «EN» of the languages (ADR 0089). So
// those pages have them in a piece cut from the same file, and the rest of the file under the letters the
// piece has not, which comes only where the workshop has typed a Latin word or digit. An English page keeps the
// file whole, since a word drawn from two files loses the fitting of its letters to each other. How the
// pieces are cut again when the package changes: ADR 0089, and faces/pieces.test.ts fails until they are.

/**
 * The spaces, the punctuation and «EN», cut from Vazirmatn's Latin file, on Persian and Arabic pages. Preloaded,
 * so an English page fetches its 5 KB for nothing: a preload is for every page of the store (ADR 0089 point 3).
 */
export const vazirmatnMarks = localFont({
  src: './faces/vazirmatn-marks.woff2',
  weight: '100 900',
  display: 'swap',
  variable: '--font-vazirmatn-marks',
  // The one after it in the stack has it.
  adjustFontFallback: false,
  declarations: [
    {
      prop: 'unicode-range',
      value:
        'U+0020-0022, U+0025-002F, U+003A-003B, U+003F, U+0045, U+004E, U+00A0, U+00A9, U+00AB, U+00B7, U+00BB, U+00D7, U+2013-2014, U+2018-2019, U+201C-201D, U+2026',
    },
  ],
});

/** The whole Latin file again, for the letters the piece has not, on Persian and Arabic pages. */
export const vazirmatnLatinRest = localFont({
  src: '../../../node_modules/@fontsource-variable/vazirmatn/files/vazirmatn-latin-wght-normal.woff2',
  weight: '100 900',
  display: 'swap',
  variable: '--font-vazirmatn-latin-rest',
  preload: false,
  declarations: [
    {
      prop: 'unicode-range',
      value:
        'U+0000-001F, U+0023-0024, U+0030-0039, U+003C-003E, U+0040-0044, U+0046-004D, U+004F-009F, U+00A1-00A8, U+00AA, U+00AC-00B6, U+00B8-00BA, U+00BC-00D6, U+00D8-00FF, U+0131, U+0152-0153, U+02BB-02BC, U+02C6, U+02DA, U+02DC, U+0304, U+0308, U+0329, U+2000-2012, U+2015-2017, U+201A-201B, U+201E-2025, U+2027-206F, U+20AC, U+2122, U+2191, U+2193, U+2212, U+2215, U+FEFF, U+FFFD',
    },
  ],
});

/**
 * The wordmark «Yalfan» alone, its letters cut from Cormorant: at the top of every page, so preloaded, and
 * 3 KB where the whole face is 37 (ADR 0089).
 */
export const cormorantYalfan = localFont({
  src: './faces/cormorant-yalfan.woff2',
  weight: '300 700',
  display: 'swap',
  variable: '--font-cormorant-yalfan',
  // Next.js sizes a fallback by the letters a to z, which the piece has not: the stylesheet's own instead
  // (globals.css, `Yalfan Fallback`).
  adjustFontFallback: false,
});

/** English headlines. Not preloaded, since a Persian or Arabic page has none and would fetch it for nothing. */
export const cormorant = localFont({
  src: '../../../node_modules/@fontsource-variable/cormorant-garamond/files/cormorant-garamond-latin-wght-normal.woff2',
  weight: '300 700',
  display: 'swap',
  variable: '--font-cormorant',
  preload: false,
  adjustFontFallback: 'Times New Roman',
});

/** Every face's variable, for <html>: the stacks in globals.css name them. */
export const faces = [vazirmatnArabic, vazirmatnMarks, vazirmatnLatin, vazirmatnLatinRest, cormorantYalfan, cormorant]
  .map((face) => face.variable)
  .join(' ');
