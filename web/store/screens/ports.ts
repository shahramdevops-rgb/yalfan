// Where the screenshots' servers listen inside the Playwright image (ADR 0063), for the config, the
// tests and the program that starts them (screens/serve.ts).
export const ports = {
  /** The store, reading the stand-in API: every page as a visitor sees it. */
  store: 4173,
  /** The same build of the store, reading an API that is down: its error page. */
  storeApiDown: 4174,
  /** The way a visitor comes to the first store, HTTPS and compressed as on the server (screens/door.ts). */
  door: 4443,
  /** The stand-in API, answering from the sample catalog. */
  api: 4180,
  /** An API that answers 503 to everything: the store fails on it as on an API that does not answer. */
  apiDown: 4181,
};

/** The store whose API is down, for a test that opens it by its whole address. */
export const storeApiDown = `http://127.0.0.1:${ports.storeApiDown}`;

/** Where a test changes a bag's price or stock at the stand-in API (screens/orders.ts). */
export const changeUrl = `http://127.0.0.1:${ports.api}/change`;

/** The requests the stand-in API had no answer for, as «METHOD path», read by every test. */
export const unansweredUrl = `http://127.0.0.1:${ports.api}/unanswered`;
