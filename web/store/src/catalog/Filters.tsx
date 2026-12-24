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
  relOf,
  withColour,
  withGroup,
  withOrder,
  withoutFilters,
  type Choice,
} from './choice';
import { LocalText } from './LocalText';

interface FiltersProps {
  locale: Locale;
  words: Messages;
  catalog: StoreCatalog;
  /** Every card of the store, or those a search has found, whatever group and colours are chosen. */
  cards: readonly BagCard[];
  choice: Choice;
  /** How many bags the choice leaves: with none, the page's own way to clear it stands in the box's place. */
  count: number;
}

/**
 * The list's filters, always in view, in one tinted box as drawn in the second look (11.0c): a row for
 * the groups, one at a time, and one for the colours, any number, each named at its start, and the way
 * to take every choice off once there is one. Colours by name and not as dots (the second look), the
 * thirteen guessed from the bags' photos in the page's words (ADR 0069). Under them the order (task 11.5), a
 * row like theirs rather than a menu, so its three choices are seen and are links as the rest are; none
 * where there are no two prices to order by. The drawing's row of prints (tile, kilim, leopard) comes with
 * the field that names them (11.5d). How many bags they leave stands beside the list's title.
 */
export function Filters({ locale, words, catalog, cards, choice, count }: FiltersProps) {
  const groups = groupsToChoose(cards, choice, catalog);
  const colours = coloursToChoose(cards, choice, catalog);
  const chosen = new Set(choice.colours);
  // One colour is no choice, unless it is the one chosen, which can be taken off.
  const colourRow = colours.length > 1 || chosen.size > 0;
  const orderRow = offersOrder(cards, choice);
  const clearable = count > 0 && (choice.group !== null || chosen.size > 0);
  if (groups.length === 0 && !colourRow && !orderRow) {
    return null;
  }
  return (
    <div className="mb-[clamp(1.75rem,3.5vw,2.75rem)] grid grid-cols-[minmax(0,1fr)] gap-[1.1rem] rounded-card bg-tint p-(--bleed) [--bleed:clamp(1rem,2.5vw,1.5rem)]">
      {groups.length > 0 && (
        <Row label={words.list.groups}>
          <Chip to={withGroup(cards, choice, null)} locale={locale} chosen={!choice.group} stay>
            {words.shell.all}
          </Chip>
          {groups.map((group) => (
            <Chip
              key={group.id}
              to={withGroup(cards, choice, group)}
              locale={locale}
              chosen={group.id === choice.group?.id}
              stay
            >
              <LocalText value={group.name} locale={locale} />
            </Chip>
          ))}
        </Row>
      )}
      {colourRow && (
        <Row label={words.list.colour}>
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
        <Row label={words.list.order}>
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
      {clearable && (
        <div>
          <ChoiceLink
            href={links.bags(locale, withoutFilters(choice))}
            rel={relOf(withoutFilters(choice))}
            stay
            outlined
          >
            {words.list.clear}
          </ChoiceLink>
        </div>
      )}
    </div>
  );
}

/** A row of the box: its name at its start, as drawn, then its chips. */
function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-center gap-x-3">
      <span aria-hidden="true" className="min-w-[4.25rem] flex-none text-caption font-semibold text-muted">
        {label}
      </span>
      <ChipRow label={label}>{children}</ChipRow>
    </div>
  );
}
