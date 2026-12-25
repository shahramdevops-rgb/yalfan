import type { ReactNode } from 'react';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { links } from '../shell/links';
import { upperFirst, type BagCard } from './cards';
import type { StoreCatalog } from './catalog';
import { Chip, ChoiceLink } from './Chip';
import { ChipRow } from './ChipRow';
import {
  coloursToChoose,
  groupsToChoose,
  offersOrder,
  priceOrders,
  printsToChoose,
  relOf,
  withColour,
  withGroup,
  withOrder,
  withPrint,
  withoutFilters,
  type Choice,
} from './choice';
import { LocalText } from './LocalText';

interface FiltersProps {
  locale: Locale;
  words: Messages;
  catalog: StoreCatalog;
  /** Every card of the store, or those a search has found, whatever group, prints and colours are chosen. */
  cards: readonly BagCard[];
  choice: Choice;
  /** How many bags the choice leaves: with none, the page's own way to clear it stands in the box's place. */
  count: number;
}

/**
 * The list's filters, always in view, in one tinted box as drawn in the second look (11.0c): a row for
 * the groups, one at a time, one for the prints and one for the colours, any number of each, each row named
 * at its start, and the way to take every choice off once there is one. The prints (tile, kilim, leopard;
 * ADR 0085) are the workshop's own list, said here and found by the search, never written on a bag: no row
 * until a bag has one. Colours by name and not as dots (the second look), the thirteen guessed from the
 * bags' photos in the page's words (ADR 0069). Under them the order (task 11.5), a row like theirs rather
 * than a menu, so its three choices are seen and are links as the rest are; none where there are no two
 * prices to order by. How many bags they leave stands beside the list's title.
 */
export function Filters({ locale, words, catalog, cards, choice, count }: FiltersProps) {
  const groups = groupsToChoose(cards, choice, catalog);
  const prints = printsToChoose(cards, choice, catalog);
  const chosenPrints = new Set(choice.prints.map((print) => print.number));
  const colours = coloursToChoose(cards, choice, catalog);
  const chosen = new Set(choice.colours);
  // One colour is no choice, unless it is the one chosen, which can be taken off.
  const colourRow = colours.length > 1 || chosen.size > 0;
  const orderRow = offersOrder(cards, choice);
  const clearable = count > 0 && (choice.group !== null || chosenPrints.size > 0 || chosen.size > 0);
  if (groups.length === 0 && prints.length === 0 && !colourRow && !orderRow) {
    return null;
  }
  const last = orderRow ? 'order' : colourRow ? 'colours' : prints.length > 0 ? 'prints' : 'groups';
  const clear = clearable && (
    <ChoiceLink href={links.bags(locale, withoutFilters(choice))} rel={relOf(withoutFilters(choice))} stay outlined>
      {words.list.clear}
    </ChoiceLink>
  );
  return (
    <div className="mb-[clamp(1.75rem,3.5vw,2.75rem)] grid grid-cols-[minmax(0,1fr)] gap-[1.1rem] rounded-card bg-tint p-(--bleed) [--bleed:clamp(1rem,2.5vw,1.5rem)]">
      {groups.length > 0 && (
        <Row label={words.list.groups} end={last === 'groups' && clear}>
          <Chip to={withGroup(cards, choice, null)} locale={locale} chosen={!choice.group} stay>
            {words.shell.all}
          </Chip>
          {groups.map((group) => (
            <Chip
              key={group.number}
              to={withGroup(cards, choice, group)}
              locale={locale}
              chosen={group.number === choice.group?.number}
              stay
            >
              <LocalText value={group.name} locale={locale} />
            </Chip>
          ))}
        </Row>
      )}
      {prints.length > 0 && (
        <Row label={words.list.print} end={last === 'prints' && clear}>
          {prints.map((print) => (
            <Chip
              key={print.number}
              to={withPrint(cards, catalog, choice, print)}
              locale={locale}
              chosen={chosenPrints.has(print.number)}
              stay
            >
              <LocalText value={print.name} locale={locale} />
            </Chip>
          ))}
        </Row>
      )}
      {colourRow && (
        <Row label={words.list.colour} end={last === 'colours' && clear}>
          {colours.map((colour) => (
            <Chip
              key={colour}
              to={withColour(catalog, choice, colour)}
              locale={locale}
              chosen={chosen.has(colour)}
              stay
            >
              {upperFirst(words.colours[colour])}
            </Chip>
          ))}
        </Row>
      )}
      {orderRow && (
        <Row label={words.list.order} end={last === 'order' && clear}>
          {[null, ...priceOrders].map((sort) => (
            <Chip
              key={sort ?? 'newest'}
              to={withOrder(choice, sort)}
              locale={locale}
              chosen={sort === choice.sort}
              stay
            >
              {words.list[sort ?? 'newest']}
            </Chip>
          ))}
        </Row>
      )}
    </div>
  );
}

interface RowProps {
  label: string;
  children: ReactNode;
  /**
   * The way to take every choice off, on the last row: at its far end on a computer, as drawn, so the first
   * choice does not push the bags down; on a phone, whose rows are swiped across the whole box, a line under it.
   */
  end?: ReactNode;
}

/** A row of the box: its name at its start, as drawn, then its chips. */
function Row({ label, children, end }: RowProps) {
  return (
    <div className="flex flex-wrap items-center gap-x-3 gap-y-[1.1rem] wide:flex-nowrap">
      <span aria-hidden="true" className="min-w-[4.25rem] flex-none text-caption font-semibold text-muted">
        {label}
      </span>
      <ChipRow label={label}>{children}</ChipRow>
      {end && <div className="basis-full wide:basis-auto wide:self-end">{end}</div>}
    </div>
  );
}
