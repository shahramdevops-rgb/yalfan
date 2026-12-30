import { createContext } from 'react';

/** Where the form stands, for its button, which stands in the label the server draws (PlaceButton.tsx). */
export const Sending = createContext<{
  sending: boolean;
  /** Why no order was left. */
  message: string | null;
}>({ sending: false, message: null });
