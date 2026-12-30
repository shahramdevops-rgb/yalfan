import type { components } from '../src/shared/api/schema';
import { bagOf } from './sample.ts';

// A customer's orders at the stand-in API (ADR 0100): an order left as the real one takes it, at the sample's prices, or refused
// with its codes; and the bags whose price or stock a test changes under an open page (screens/order.spec.ts).

type PlaceOrder = components['schemas']['PlaceOrderCommand'];
type OwnOrder = components['schemas']['OwnOrder'];
type StoreBag = components['schemas']['StoreBag'];

interface Answer {
  status: number;
  body: object;
}

const refusal = (status: number, code: string, errors?: { field: string; code: string }[]): Answer => ({
  status,
  body: { status, code, ...(errors && { errors }) },
});

const post = { price: 2_000_000, freeFrom: 60_000_000 };

/** Has left as many orders today as a number may. */
export const manyOrders = '09121234577';

/** What a test changed of a bag, by its model's number: its price, or which of its bags are sold out. */
export interface Change {
  number: number;
  price?: number;
  soldOut?: number[];
}
const changes = new Map<number, Change>();
export const change = (made: Change) => void changes.set(made.number, made);

/** A model's page as it is after the change. */
export function changed(bag: StoreBag | null): StoreBag | null {
  const made = bag && changes.get(bag.number);
  return made
    ? {
        ...bag,
        price: bag.price === null ? null : (made.price ?? bag.price),
        patterns: bag.patterns.map((each) => ({
          ...each,
          isSoldOut: made.soldOut?.includes(each.key) ?? each.isSoldOut,
        })),
      }
    : bag;
}

/** The orders left, by their number, each with its form and whose it is. */
const orders = new Map<number, { mobile: string; formKey: string; sent: string; order: OwnOrder }>();

/** One number a customer, by his mobile, so a picture shows the same one whichever test left the first order. */
const numberOf = (mobile: string) => 1001 + Number(mobile.slice(-3));

export function placeOrder(mobile: string, asked: PlaceOrder): Answer {
  const number = numberOf(mobile);
  const before = orders.get(number);
  const sent = JSON.stringify({ ...asked, shownBags: null, shownPost: null });
  if (before && before.formKey === asked.formKey) {
    return { status: 200, body: { order: before.order, sentOtherwise: before.sent !== sent } };
  }
  const errors: { field: string; code: string }[] = [];
  const names = [
    'buyerName',
    'city',
    'address',
    'houseNumber',
    ...(asked.forSomeoneElse ? ['receiverName'] : []),
  ] as const;
  for (const field of names) {
    if (!asked[field as 'city']) {
      errors.push({ field, code: 'validation.required' });
    }
  }
  if (asked.forSomeoneElse && !/^[0۰][9۹]\S{9}$/.test(asked.receiverMobile ?? '')) {
    errors.push({ field: 'receiverMobile', code: asked.receiverMobile ? 'mobile.invalid' : 'validation.required' });
  }
  if (asked.postalCode && !/^\S{10}$/.test(asked.postalCode)) {
    errors.push({ field: 'postalCode', code: 'sales.postal_code_invalid' });
  }
  if (!asked.formKey || !asked.bags?.length) {
    errors.push({ field: asked.formKey ? 'bags' : 'formKey', code: 'validation.required' });
  }
  if (errors.length > 0) {
    return refusal(400, 'validation.failed', errors);
  }
  if (mobile === manyOrders) {
    return refusal(422, 'sales.too_many_orders');
  }
  const bags: OwnOrder['bags'] = [];
  for (const { number: model, key, sizeId, count } of asked.bags!) {
    const bag = changed(bagOf('fa', model));
    const pattern = bag?.patterns.find((each) => each.key === key);
    const size = bag?.sizes.find((each) => each.id === sizeId);
    if (!bag || !pattern || pattern.isSoldOut || bag.price === null || (bag.sizes.length > 0 && !size)) {
      return refusal(409, 'sales.bag_not_sold');
    }
    bags.push({
      number: model,
      key,
      name: bag.name.text,
      sizeName: size?.name.text ?? null,
      unitPrice: bag.price,
      count,
      amount: bag.price * count,
      photo: pattern.photos[0] ?? null,
    });
  }
  const bagsTotal = bags.reduce((sum, { amount }) => sum + amount, 0);
  const postCost = asked.method !== 'post' ? null : bagsTotal >= post.freeFrom ? 0 : post.price;
  if (bagsTotal !== asked.shownBags || (postCost !== null && postCost !== asked.shownPost)) {
    return refusal(409, 'sales.prices_changed');
  }
  const order: OwnOrder = {
    number,
    status: 'new',
    placedAt: '2026-12-30T08:00:00Z',
    bags,
    bagsTotal,
    postCost,
    total: bagsTotal + (postCost ?? 0),
    method: asked.method!,
    buyerName: asked.buyerName!,
    receiverName: asked.forSomeoneElse ? asked.receiverName : null,
    receiverMobile: asked.forSomeoneElse ? asked.receiverMobile : null,
    city: asked.city!,
    address: asked.address!,
    houseNumber: asked.houseNumber!,
    unit: asked.unit || null,
    postalCode: asked.postalCode || null,
    isGift: asked.isGift,
    giftMessage: (asked.isGift && asked.giftMessage) || null,
  };
  orders.set(number, { mobile, formKey: asked.formKey!, sent, order });
  return { status: 200, body: { order, sentOtherwise: false } };
}

export function ownOrder(mobile: string, number: number): Answer {
  const found = orders.get(number);
  return found?.mobile === mobile ? { status: 200, body: found.order } : refusal(404, 'sales.order_not_found');
}
