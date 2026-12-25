import { jsonLd } from './structured';

/**
 * What a page says of itself to a search engine (structured.ts), in a script element that holds data: a browser
 * runs none of it, so the page's policy asks no nonce of it (ADR 0062), and nothing of it is seen.
 */
export function StructuredData({ data }: { data: object }) {
  return <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: jsonLd(data) }} />;
}
