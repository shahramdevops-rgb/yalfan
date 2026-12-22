import type { ReactNode } from 'react';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { links } from '../shell/links';
import type { BagCard } from './cards';
import type { StoreCatalog } from './catalog';
import { Chip, ChoiceLink } from './Chip';
import { ChipRow } from './ChipRow';
import { coloursToChoose, groupsToChoose, relOf, withColour, withGroup, withoutFilters, type Choice } from './choice';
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
 * to take every choice off once there is one. Colours by name and not as dots, since the workshop's list
 * has their names alone, and a name is read by everyone. The drawing's row of prints (tile, kilim,
 * leopard) comes with the field that names them (11.5), its order by price with the price. How many bags
 * they leave stands beside the list's title.
 */
export function Filters({ locale, words, catalog, cards, choice, count }: FiltersProps) {
  const groups = groupsToChoose(cards, choice, catalog);
  const colours = coloursToChoose(cards, choice, locale);
  const chosen = new Set(choice.colours.map((colour) => colour.id));
  // One colour is no choice, unless it is the one chosen, which can be taken off.
  const colourRow = colours.length > 1 || chosen.size > 0;
  const clearable = count > 0 && (choice.group !== null || chosen.size > 0);
  if (groups.length === 0 && !colourRow) {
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
              key={colour.id}
              to={withColour(catalog, choice, colour)}
              locale={locale}
              chosen={chosen.has(colour.id)}
              stay
            >
              <LocalText value={colour.name} locale={locale} />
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
