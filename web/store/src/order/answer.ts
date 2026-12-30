import { cartIn, cartText, type CartLine } from '../cart/cart';
import type { orderWords } from '../i18n/order';
import type { components } from '../shared/api/schema';

export type OwnOrder = components['schemas']['OwnOrder'];
export type DeliveryMethod = components['schemas']['DeliveryMethod'];
type PlaceOrder = components['schemas']['PlaceOrderCommand'];

/** An order that was left. */
export interface LeftOrder {
  number: number;
  /** It was left by this form sent before, with something else in it than now. */
  sentOtherwise: boolean;
  /** The bags of the form that are in it. */
  bought: CartLine[];
}

/** What is typed in the order's form, as it was typed; the names are the fields' and the API's alike. */
export interface OrderTyped {
  /** The form's own, so the same one sent twice is one order. Empty until it is first sent. */
  formKey: string;
  buyerName: string;
  forSomeoneElse: boolean;
  receiverName: string;
  receiverMobile: string;
  isGift: boolean;
  giftMessage: string;
  city: string;
  address: string;
  houseNumber: string;
  unit: string;
  postalCode: string;
  method: DeliveryMethod;
}

/** The fields something can be wrong with. */
export const orderFields = [
  'buyerName',
  'receiverName',
  'receiverMobile',
  'giftMessage',
  'city',
  'address',
  'houseNumber',
  'unit',
  'postalCode',
] as const;
export type OrderField = (typeof orderFields)[number];
export type FieldFault = 'missing' | 'tooLong' | 'wrong';
export type FieldFaults = Partial<Record<OrderField, FieldFault>>;

/** Why no order was left, when it is not a field's fault. */
export type OrderError = keyof typeof orderWords.errors;

/** Where the form stands after it is sent; an order that was left opens its own page instead. */
export interface OrderAnswer {
  typed: OrderTyped;
  faults: FieldFaults;
  error: OrderError | null;
}

export const firstAnswer: OrderAnswer = {
  typed: {
    formKey: '',
    buyerName: '',
    forSomeoneElse: false,
    receiverName: '',
    receiverMobile: '',
    isGift: false,
    giftMessage: '',
    city: '',
    address: '',
    houseNumber: '',
    unit: '',
    postalCode: '',
    method: 'post',
  },
  faults: {},
  error: null,
};

export const deliveryMethods = ['post', 'tipax', 'vatan'] as const satisfies readonly DeliveryMethod[];

/** Longer than any field may be, so the API is what says «too long», and short of what somebody could fill a page with. */
const longest = 1_000;

function textIn(form: unknown, name: string): string {
  const value = form instanceof FormData ? form.get(name) : null;
  // A browser sends each line's end as two characters, where the field and the API count one.
  return typeof value === 'string' ? value.replace(/\r\n?/g, '\n').trim().slice(0, longest) : '';
}

/** The form's fields; what is no form at all, which a call made by hand can be, has none filled. */
export function typedIn(form: unknown): OrderTyped {
  const text = (name: keyof OrderTyped) => textIn(form, name);
  const method = text('method');
  return {
    formKey: text('formKey'),
    buyerName: text('buyerName'),
    forSomeoneElse: text('forSomeoneElse') !== '',
    receiverName: text('receiverName'),
    receiverMobile: text('receiverMobile'),
    isGift: text('isGift') !== '',
    giftMessage: text('giftMessage'),
    city: text('city'),
    address: text('address'),
    houseNumber: text('houseNumber'),
    unit: text('unit'),
    postalCode: text('postalCode'),
    method: deliveryMethods.find((each) => each === method) ?? 'post',
  };
}

/** What the page said it sells: the bags, what they cost together, and what the post does. */
export interface Shown {
  bags: CartLine[];
  bagsTotal: number;
  postCost: number;
}

/** The names of the hidden fields that say it. Kept with the form: another page of his may have changed the cart since. */
export const shownFields = ({ bags, bagsTotal, postCost }: Shown) => ({
  bags: cartText(bags),
  shownBags: String(bagsTotal),
  shownPost: String(postCost),
});

export function shownIn(form: unknown): Shown {
  const amount = (name: string) => {
    const text = textIn(form, name);
    return /^\d{1,15}$/.test(text) ? Number(text) : -1;
  };
  // The bags alone may be longer than a field: thirty of them, each with its size's id.
  const bags = form instanceof FormData ? form.get('bags') : null;
  return {
    bags: cartIn(typeof bags === 'string' ? bags : undefined),
    bagsTotal: amount('shownBags'),
    postCost: amount('shownPost'),
  };
}

/** The order as the API takes it. A gift goes by the post, whichever way was chosen before it was one. */
export function orderOf({ formKey, ...typed }: OrderTyped, shown: Shown): PlaceOrder {
  return {
    ...typed,
    formKey: /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(formKey) ? formKey : null,
    method: typed.isGift ? 'post' : typed.method,
    bags: shown.bags.map(({ number, key, size, count }) => ({ number, key, sizeId: size, count })),
    shownBags: shown.bagsTotal,
    shownPost: shown.postCost,
  };
}

const errorsByCode: Partial<Record<string, OrderError>> = {
  'sales.prices_changed': 'pricesChanged',
  'sales.bag_not_sold': 'bagNotSold',
  'sales.too_many_orders': 'tooMany',
};

const isField = (name: string | undefined): name is OrderField => orderFields.some((field) => field === name);

/** What a refusal of the API says, in words of the page; anything else is a fault of ours and is thrown. */
export function refusalIn(status: number, body: unknown): Pick<OrderAnswer, 'faults' | 'error'> {
  const { code, errors = [] } = (body ?? {}) as { code?: string; errors?: { field?: string; code?: string }[] };
  const error = errorsByCode[code ?? ''];
  if (error) {
    return { faults: {}, error };
  }
  const faults: FieldFaults = {};
  for (const { field, code: fault } of errors) {
    if (!isField(field)) {
      throw new Error(`The API refused an order's ${field} (${fault}), which the page writes itself.`);
    }
    // The first of a field's is said: an empty one is also no mobile number.
    faults[field] ??=
      fault === 'validation.required' ? 'missing' : fault === 'validation.too_long' ? 'tooLong' : 'wrong';
  }
  if (status !== 400 || errors.length === 0) {
    throw new Error(`The API answered ${status} (${code ?? 'no code'}) to an order.`);
  }
  return { faults, error: null };
}
