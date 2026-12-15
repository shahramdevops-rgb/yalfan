import type { Metadata } from 'next';
import Link from 'next/link';
import { catalogIn } from '../../catalog/catalog';
import { LocalText } from '../../catalog/LocalText';
import { alternatesFor } from '../../i18n/alternates';
import { currentLocale } from '../../i18n/current';
import { messagesFor } from '../../i18n/messages';
import { links } from '../../shell/links';

export async function generateMetadata(): Promise<Metadata> {
  return { alternates: alternatesFor(await currentLocale()) };
}

/**
 * The store's first page. The shell (11.2) draws its top, the band in the store's colour with the
 * headline and the groups, as drawn; every bag, the collections and the workshop under it come with
 * the home and the lists (11.3), and the prints as circles beside the headline with the photos (11.4).
 */
export default async function HomePage() {
  const locale = await currentLocale();
  const words = messagesFor(locale);
  const { groups } = await catalogIn(locale);
  return (
    <section className="on-accent">
      <div className="wrap grid justify-items-start gap-[0.8rem] py-[clamp(2rem,5vw,4.25rem)]">
        <h1 className="display text-headline leading-[1.3] text-balance en:leading-[1.05]">{words.home.headline}</h1>
        <p className="max-w-[34rem] text-ink-soft">{words.home.lead}</p>
        {groups.length > 0 && (
          <ul aria-label={words.shell.nav} className="mt-2 flex max-w-full flex-wrap gap-[0.45rem]">
            {groups.map((group) => (
              <li key={group.id}>
                <Link
                  href={links.bags(locale, group.id)}
                  className="inline-flex min-h-9 items-center rounded-full border border-hair-strong px-4 py-1 text-caption text-ink-soft transition-colors duration-300 ease-store hover:bg-on-accent hover:text-accent"
                >
                  <LocalText value={group.name} locale={locale} />
                </Link>
              </li>
            ))}
          </ul>
        )}
      </div>
    </section>
  );
}
