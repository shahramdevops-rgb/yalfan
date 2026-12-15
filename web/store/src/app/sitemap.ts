import type { MetadataRoute } from 'next';
import { sitemapEntries } from '../i18n/sitemap';

/**
 * /sitemap.xml: every page of the store a search engine should know, each with its other languages
 * (hreflang). The shell has the first page; 11.3 and 11.3b add the lists and each bag, 11.6 the rest
 * of search (a sitemap per language, Search Console).
 */
export default function sitemap(): MetadataRoute.Sitemap {
  return sitemapEntries(['']);
}
