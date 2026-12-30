import { asCustomer, customerApi, soon } from '../customer/api';
import {
  orderOf,
  refusalIn,
  type LeftOrder,
  type OrderAnswer,
  type OrderTyped,
  type OwnOrder,
  type Shown,
} from './answer';

// A customer's orders at the API (task 12.2, ADR 0100), asked by the store's own server alone, as his login is (ADR 0099).

/** Leaves the order; answers why not, or `loggedOut` once his session is over. */
export async function leaveOrder(
  token: string,
  typed: OrderTyped,
  shown: Shown,
): Promise<LeftOrder | Pick<OrderAnswer, 'faults' | 'error'> | 'loggedOut'> {
  const { data, error, response } = await customerApi().POST('/customer/orders', {
    headers: asCustomer(token),
    body: orderOf(typed, shown),
    signal: soon(),
  });
  if (data) {
    const { order, sentOtherwise } = data;
    return {
      number: order.number,
      sentOtherwise,
      bought: shown.bags.filter(({ number, key }) =>
        order.bags.some((bag) => bag.number === number && bag.key === key),
      ),
    };
  }
  return response.status === 401 ? 'loggedOut' : refusalIn(response.status, error);
}

/** One of his own orders; nothing for a number that is none of his, and `loggedOut` once his session is over. */
export async function ownOrder(token: string, number: number): Promise<OwnOrder | null | 'loggedOut'> {
  const { data, response } = await customerApi().GET('/customer/orders/{number}', {
    params: { path: { number } },
    headers: asCustomer(token),
    signal: soon(),
  });
  if (data) {
    return data;
  }
  switch (response.status) {
    case 401:
      return 'loggedOut';
    case 404:
      return null;
    default:
      throw new Error(`The API answered ${response.status} for a customer's order.`);
  }
}
