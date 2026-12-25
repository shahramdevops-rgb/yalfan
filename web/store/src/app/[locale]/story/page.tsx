import type { Metadata } from 'next';
import Link from 'next/link';
import { BagPhoto } from '../../../catalog/BagPhoto';
import { cardsOf } from '../../../catalog/cards';
import { catalogIn } from '../../../catalog/catalog';
import { LocalText } from '../../../catalog/LocalText';
import { NoPhoto } from '../../../catalog/NoPhoto';
import { pageSizes } from '../../../catalog/photos';
import { alternatesFor } from '../../../i18n/alternates';
import { currentLocale } from '../../../i18n/current';
import { messagesFor } from '../../../i18n/messages';
import { links, storyPath } from '../../../shell/links';
import { Workshop } from '../../../shell/Workshop';

export async function generateMetadata(): Promise<Metadata> {
  const locale = await currentLocale();
  const words = messagesFor(locale);
  return {
    title: words.story.title,
    description: words.story.description,
    alternates: alternatesFor(locale, storyPath),
  };
}

/**
 * The story (task 11.3c, ADR 0077), in the second look: its words beside one tall photo, then the workshop's
 * steps, as on the first page. The photo is the newest bag's first, its link opening it, so the page
 * shows the workshop's own bags and changes with them, with no photo of its own to keep. The words are a
 * draft until the workshop writes its own.
 */
export default async function StoryPage() {
  const locale = await currentLocale();
  const words = messagesFor(locale);
  // Only the photo needs the catalog; a story that cannot show one still tells itself.
  const catalog = await catalogIn(locale).catch((error: unknown) => {
    console.error('The catalog could not be read; the story shows no bag.', error);
    return null;
  });
  const card = catalog && cardsOf(catalog).find((each) => each.photos.length > 0);
  const photo = card?.photos[0];
  return (
    <div className="pb-page-end">
      <section
        aria-labelledby="story"
        className="wrap grid items-start gap-x-[clamp(2rem,6vw,5rem)] gap-y-8 pt-[clamp(1.5rem,3.5vw,2.75rem)] wide:grid-cols-[1.1fr_1fr]"
      >
        <div className="grid content-start justify-items-start gap-5 wide:pt-[clamp(1rem,5vw,4.5rem)]">
          <h1
            id="story"
            className="display text-headline leading-[1.3] text-balance en:font-mark en:leading-[1.05] en:font-medium"
          >
            {words.story.title}
          </h1>
          <p className="max-w-[34rem] display text-xl leading-[1.75] font-medium text-pretty">{words.story.lead}</p>
          <p className="max-w-[34rem] text-pretty text-ink-soft">{words.story.making}</p>
          <p className="max-w-[34rem] text-pretty text-ink-soft">{words.story.ordering}</p>
        </div>
        {card && photo ? (
          <Link href={links.bag(locale, card.number, card.key)} className="group block">
            <figure className="grid gap-3">
              <div className="relative aspect-[4/5] overflow-hidden rounded-panel bg-tint shadow-lift">
                <div className="absolute inset-0 transition-transform duration-550 ease-store group-hover:scale-[1.04] group-focus-visible:scale-[1.04]">
                  {/* Its name is the caption under it, in the same link: said once. */}
                  <BagPhoto
                    photo={photo}
                    sizes={pageSizes}
                    alt=""
                    eager
                    className="absolute inset-0 size-full object-cover"
                  />
                </div>
              </div>
              <figcaption className="text-sm text-muted transition-colors duration-200 group-hover:text-olive">
                <LocalText value={card.name} locale={locale} />
              </figcaption>
            </figure>
          </Link>
        ) : (
          <div className="relative aspect-[4/5] overflow-hidden rounded-panel">
            <NoPhoto />
          </div>
        )}
      </section>
      <Workshop
        locale={locale}
        words={words.workshop}
        photos={catalog && catalog.page}
        next={{ href: links.bags(locale), text: words.home.seeAllBags }}
      />
    </div>
  );
}
