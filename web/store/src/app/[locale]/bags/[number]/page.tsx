import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound } from 'next/navigation';
import { AddToCart } from '../../../../cart/AddToCart';
import { bagText, countOf, mostBags, sellsIn } from '../../../../cart/cart';
import { readCart } from '../../../../cart/cookie';
import { cardsBeside, chosenBag } from '../../../../catalog/bag';
import { BagCards } from '../../../../catalog/BagCards';
import { BagChoice } from '../../../../catalog/BagChoice';
import { BagCode } from '../../../../catalog/BagCode';
import { BagMeasures } from '../../../../catalog/BagMeasures';
import { BagNotes } from '../../../../catalog/BagNotes';
import { cardsOf, patternText } from '../../../../catalog/cards';
import { bagIn, catalogIn, type StoreBag } from '../../../../catalog/catalog';
import { Gallery } from '../../../../catalog/Gallery';
import { HowToOrder } from '../../../../catalog/HowToOrder';
import { LocalText } from '../../../../catalog/LocalText';
import { measuresOf } from '../../../../catalog/measures';
import { PatternName } from '../../../../catalog/PatternName';
import { Price } from '../../../../catalog/Price';
import { photoName } from '../../../../catalog/transitions';
import { offeredAs } from '../../../../i18n/alternates';
import { cartWords } from '../../../../i18n/cart';
import { currentLocale } from '../../../../i18n/current';
import { directionOf, type Locale } from '../../../../i18n/locales';
import { messagesFor, type Messages } from '../../../../i18n/messages';
import { fill, numberIn } from '../../../../i18n/numbers';
import { sharedAs } from '../../../../seo/share';
import { productOf, wayToBag } from '../../../../seo/structured';
import { StructuredData } from '../../../../seo/StructuredData';
import { addressOf, bagPath, links, patternKey } from '../../../../shell/links';
import { crumbLink } from '../../../../shell/linkStyles';

type Props = PageProps<'/[locale]/bags/[number]'>;

/** How many other bags stand under a bag: one full row, or two of two on a phone. */
const bagsBeside = 4;

/** What an address of a bag shows; one whose model the store does not show is the store's "not found". */
async function bagAt({ params, searchParams }: Props) {
  const locale = await currentLocale();
  const { number } = await params;
  const query = await searchParams;
  const catalog = await catalogIn(locale);
  const bag = await bagIn(catalog, locale, number);
  const chosen = bag && chosenBag(bag, query);
  if (!chosen) {
    notFound();
  }
  return { locale, words: messagesFor(locale), catalog, query, bag, chosen };
}

/**
 * A bag in one line for a search engine and a messenger: the workshop's own words when they are in the page's
 * language; a Persian line under an English title would say nothing to the one it is for.
 */
function describe(bag: StoreBag, locale: Locale, words: Messages): string {
  return bag.description?.lang === locale ? bag.description.text : fill(words.bag.description, { name: bag.name.text });
}

/**
 * One address per model for a search engine: its bags are the same words again, so each points to it
 * (ADR 0066). A link sent to someone still says the bag it opens, by its fabric and colours, and shows its photo.
 */
export async function generateMetadata(props: Props): Promise<Metadata> {
  const { locale, words, query, bag, chosen } = await bagAt(props);
  const name = bag.name.text;
  return {
    title:
      query[patternKey] === undefined
        ? fill(words.bag.title, { name })
        : `${name} ${patternText(chosen.pattern, locale, words)}`.trim(),
    description: describe(bag, locale, words),
    ...offeredAs(locale, bagPath(bag.number), [bag.name]),
    openGraph: sharedAs(locale, words, chosen.pattern.photos[0]),
  };
}

/**
 * A bag's page (11.3b, ADR 0066), in the second look (task 11.4f): the chosen bag's photos beside a column
 * that stays in view, with its name, its price (task 11.5), the workshop's words about it, the model's bags
 * as squares and its sizes, how large it is (task 11.5b), the way to put it in the cart, or to order it where it cannot
 * be (task 11.7b), and the workshop's texts on washing, delivery and returns, folded (task 11.5e); four other bags under
 * them. Its large photo opens the zoom (11.4c).
 */
export default async function BagPage(props: Props) {
  const { locale, words, catalog, bag, chosen } = await bagAt(props);
  const { pattern } = chosen;
  const measures = measuresOf(bag, chosen);
  const beside = cardsBeside(cardsOf(catalog), bag.number, bagsBeside);
  const name = `${bag.name.text} ${patternText(pattern, locale, words)}`.trim();
  const count = numberIn(locale, pattern.photos.length);
  const which = (place: number) => ({ name, n: numberIn(locale, place + 1), count });
  const cartBag = { number: bag.number, key: pattern.key, size: chosen.size?.option.id ?? null };
  const cart = sellsIn(locale) ? await readCart() : [];
  const pieces = countOf(cart, cartBag);
  const buyable = bag.price !== null && !pattern.isSoldOut && sellsIn(locale);
  const price = <Price price={bag.price ?? 'ask'} locale={locale} words={words.price} large />;
  const code = (
    <BagCode
      locale={locale}
      words={words.bag}
      code={`${bag.number}-${pattern.key}`}
      size={chosen.size?.option.name ?? null}
    />
  );
  const product = productOf(locale, words, bag, describe(bag, locale, words));
  return (
    <div className="wrap pb-page-end">
      <StructuredData data={wayToBag(locale, words, bag)} />
      {product && <StructuredData data={product} />}
      <nav aria-label={words.bag.path} className="py-3 text-caption text-muted">
        <ol className="flex flex-wrap items-center gap-x-2">
          <li>
            <Link href={links.bags(locale)} className={crumbLink}>
              {words.shell.all}
            </Link>
          </li>
          {bag.group && (
            <li className="flex items-center gap-x-2">
              <span aria-hidden="true">/</span>
              <Link href={links.bags(locale, { group: addressOf(bag.group) })} className={crumbLink}>
                <LocalText value={bag.group.name} locale={locale} />
              </Link>
            </li>
          )}
        </ol>
      </nav>
      <div className="grid grid-cols-[minmax(0,1fr)] items-start gap-x-[clamp(2rem,4.5vw,5rem)] gap-y-7 wide:grid-cols-[minmax(0,1.3fr)_minmax(20rem,1fr)]">
        {/* Another bag of the model is another gallery, from its first photo. */}
        <Gallery
          key={pattern.key}
          photos={pattern.photos}
          alts={pattern.photos.map((_, place) =>
            pattern.photos.length > 1 ? fill(words.bag.photoAlt, which(place)) : name,
          )}
          labels={pattern.photos.map((_, place) => fill(words.bag.photoOf, which(place)))}
          label={words.bag.photos}
          names={{ home: photoName('home', bag.number, pattern.key), list: photoName('list', bag.number, pattern.key) }}
          zoom={{
            words: {
              name: words.bag.photos,
              close: words.shell.close,
              zoom: words.bag.zoom,
              previous: words.bag.previous,
              next: words.bag.next,
            },
            opens: pattern.photos.map((_, place) =>
              pattern.photos.length > 1 ? fill(words.bag.zoomOf, which(place)) : words.bag.zoom,
            ),
          }}
        />
        {/* Not a grid: in one, the way to buy could not stay at the foot of the screen (AddToCart), since it would
            be held to its own row. */}
        <div className="flex max-w-[32rem] min-w-0 flex-col gap-6 wide:sticky wide:top-[calc(var(--header-height)+1.5rem)]">
          <div className="grid gap-[0.2rem]">
            <h1 className="display text-bag-title leading-[1.3] text-balance wrap-break-word">
              <LocalText value={bag.name} locale={locale} />{' '}
              <span className="text-muted">
                <PatternName pattern={pattern} locale={locale} words={words} />
              </span>
            </h1>
            {bag.group && (
              <p className="text-sm text-muted">
                <LocalText value={bag.group.name} locale={locale} />
              </p>
            )}
          </div>
          {/* As drawn, under the name; on a phone, where the way to buy would lie over it as the page opens, beside the
              button instead. In Arabic and English the API sends none (ADR 0060 point 15). */}
          <div className={buyable ? 'hidden wide:block' : ''}>{price}</div>
          {bag.description && (
            // In the lines the workshop typed it in.
            <p
              lang={bag.description.lang}
              dir={directionOf(bag.description.lang)}
              className="text-pretty wrap-break-word whitespace-pre-line text-ink-soft"
            >
              {bag.description.text}
            </p>
          )}
          <BagChoice bag={bag} chosen={chosen} locale={locale} words={words} />
          {measures && <BagMeasures measures={measures} locale={locale} words={words} />}
          {buyable ? (
            <AddToCart
              bag={bagText(cartBag)}
              inCart={pieces > 0}
              full={cart.length >= mostBags}
              cart={links.cart(locale)}
              words={{
                add: cartWords.add,
                see: cartWords.see,
                failed: cartWords.failed,
                full: fill(cartWords.full, { n: numberIn(locale, mostBags) }),
              }}
              price={price}
            >
              {code}
              {pieces > 0 && ' '}
              {pieces > 0 && (
                <span className="block text-sm font-medium text-olive">
                  {fill(cartWords.inCart, { n: numberIn(locale, pieces) })}
                </span>
              )}
            </AddToCart>
          ) : (
            <HowToOrder
              title={pattern.isSoldOut ? words.bag.soldOut : words.bag.order}
              text={pattern.isSoldOut ? words.bag.soldOutText : words.bag.orderText}
              href={links.contact(locale)}
              contact={words.shell.contact}
            >
              {code}
            </HowToOrder>
          )}
          <BagNotes notes={catalog.notes} post={catalog.post} words={words.notes} />
        </div>
      </div>
      {beside.length > 0 && (
        <section aria-labelledby="more" className="pt-page-end">
          <h2
            id="more"
            className="mb-[clamp(1.25rem,2.5vw,2.25rem)] border-t border-hair pt-[1.1rem] text-lg font-medium"
          >
            {words.bag.more}
          </h2>
          <BagCards cards={beside} locale={locale} words={words} heading="h3" few />
        </section>
      )}
    </div>
  );
}
