// The one view transition the store has (task 11.4f): a card's photo growing into its bag's page, and back
// into the card when the visitor comes back. Apart from the components, since a server component (the
// cards) and a client one (the gallery) both read it, and a client component's file gives a server one
// only components.

/**
 * The pages whose cards open a bag. Each names its photos apart, and the bag's page answers to both: the
 * first page and the list show the same bags, and under one name their photos would all fly from one page
 * to the other when the visitor goes between them.
 */
export type CardsOn = 'home' | 'list';

/** The name a bag's photo carries on the cards of a page and on the bag's page, the same on both. */
export function photoName(on: CardsOn, number: number, key: number): string {
  return `${on}-bag-${number}-${key}`;
}

/**
 * What a named photo does in a transition: it grows into its other self when both are on the pages
 * before and after, and else nothing. Not by the type of the navigation (a card's link alone): React
 * drops the type when the page is slow to come, and the photo then would not grow on a slow connection.
 */
export const growsWhenOpened = { share: 'bag-opens', default: 'none' } as const;
