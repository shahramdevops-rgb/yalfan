import type { MetadataRoute } from 'next';
import { connection } from 'next/server';
import { absoluteUrl } from '../i18n/alternates';

/**
 * /robots.txt: every page may be read, and where the sitemap is. A search and a mix of filters are not refused
 * here: a search says itself that it is not to be kept (ADR 0065) and a mix which list it belongs to (ADR 0064),
 * and a search engine that may not open a page reads neither. Written for each visit, since the store's address
 * is known only where it runs (`YALFAN_STORE_URL`), not where it is built.
 */
export default async function robots(): Promise<MetadataRoute.Robots> {
  await connection();
  return { rules: { userAgent: '*', allow: '/' }, sitemap: absoluteUrl('/sitemap.xml') };
}
