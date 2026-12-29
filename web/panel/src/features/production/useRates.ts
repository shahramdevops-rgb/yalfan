import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useOnlyKept } from '../../shared/api/reading';
import { rateCardKey, rateHistoryKey, ratesApi, type RateEntry } from './ratesApi';

/** The part whose form is open, and the start date it opens with when it corrects an entry. */
export interface Editing {
  partId: string;
  startsOn?: string;
}

/**
 * What the rows of one model's outside parts share about their rates: the rate card and the
 * history, read once for the model, the one form open on the page, the histories open, and the
 * start date of the last new rate saved while the page is open, which the next new rate opens on
 * (a raise is entered part after part on one date, ADR 0031).
 */
export interface Rates {
  /** The workshop's today, as the API answered it. */
  on: string;
  /** Each outside part's rate in force today, by part id. */
  current: ReadonlyMap<string, { amount: number; startsOn: string }>;
  history: RateEntry[];
  editing: Editing | null;
  setEditing: (editing: Editing | null) => void;
  lastStartsOn?: string;
  setLastStartsOn: (startsOn: string) => void;
  historyOpen: (partId: string) => boolean;
  toggleHistory: (partId: string, open?: boolean) => void;
}

/** The model's rates for the parts card (ADR 0033): the queries, and once both answered, what the rows share. */
export function useRates(productId: string) {
  const card = useQuery({ queryKey: rateCardKey(productId), queryFn: () => ratesApi.card(productId) });
  const history = useQuery({ queryKey: rateHistoryKey(productId), queryFn: () => ratesApi.history(productId) });
  const cardOnlyKept = useOnlyKept(card, productId);
  const historyOnlyKept = useOnlyKept(history, productId);
  const [editing, setEditing] = useState<Editing | null>(null);
  const [lastStartsOn, setLastStartsOn] = useState<string>();
  const [openHistories, setOpenHistories] = useState<ReadonlySet<string>>(new Set());

  const toggleHistory = (partId: string, open?: boolean) =>
    setOpenHistories((before) => {
      const after = new Set(before);
      if (open ?? !after.has(partId)) {
        after.add(partId);
      } else {
        after.delete(partId);
      }

      return after;
    });

  const rates: Rates | undefined =
    card.data && history.data && !cardOnlyKept && !historyOnlyKept
      ? {
          on: card.data.on,
          current: new Map(
            card.data.parts.flatMap((rate) =>
              rate.amount != null && rate.startsOn != null
                ? [[rate.part.id, { amount: rate.amount, startsOn: rate.startsOn }] as const]
                : [],
            ),
          ),
          history: history.data,
          editing,
          setEditing,
          lastStartsOn,
          setLastStartsOn,
          historyOpen: (partId) => openHistories.has(partId),
          toggleHistory,
        }
      : undefined;

  return {
    rates,
    isPending: card.isPending || history.isPending,
    error: card.error ?? history.error,
    refetch: () => {
      void card.refetch();
      void history.refetch();
    },
  };
}
