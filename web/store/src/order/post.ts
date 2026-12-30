import type { components } from '../shared/api/schema';
import { fa } from '../i18n/fa';
import { fill, numberIn } from '../i18n/numbers';
import { orderWords } from '../i18n/order';

/** What the post costs a buyer, in Rial, and from what purchase on it is free, or null for never; on the Persian pages alone. */
export type StorePost = components['schemas']['StorePost'];

/** An amount as the Persian pages say it. */
export const rial = (amount: number) => fill(fa.price.amount, { n: numberIn('fa', amount) });

/** What the post costs for bags of this much together: the API's own rule (`PostCharge.For`), which refuses an order that says another. */
export function postCostOf(post: StorePost, bags: number): number {
  return post.freeFrom !== null && bags >= post.freeFrom ? 0 : post.price;
}

/** That cost in words: nothing to pay is «رایگان», not a zero. */
export const postCostShown = (cost: number) => (cost === 0 ? orderWords.free : rial(cost));

/**
 * The store's own sentence of it, under the workshop's text on delivery (ADR 0100): written from the amounts an order is made
 * with, so what a buyer reads and what he is asked for are never two things.
 */
export function postSentence({ price, freeFrom }: StorePost): string {
  return freeFrom === null
    ? fill(orderWords.postCost, { price: rial(price) })
    : fill(orderWords.postCostFreeFrom, { price: rial(price), from: rial(freeFrom) });
}
