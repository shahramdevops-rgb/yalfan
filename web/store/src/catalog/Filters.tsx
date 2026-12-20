import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { countIn } from '../i18n/numbers';
import type { BagCard } from './cards';
import type { StoreCatalog } from './catalog';
import { Chip } from './Chip';
import { ChipRow } from './ChipRow';
import { coloursToChoose, groupsToChoose, withColour, withGroup, type Choice } from './choice';
import { LocalText } from './LocalText';

interface FiltersProps {
  locale: Locale;
  words: Messages;
  catalog: StoreCatalog;
  /** Every card of the store, or those a search has found, whatever group and colours are chosen. */
  cards: readonly BagCard[];
  choice: Choice;
  /** How many bags the choice leaves. */
  count: number;
}

/**
 * The list's filters, always in view as drawn: the groups, one at a time, and the colours, any number.
 * Colours by name and not as dots, since the workshop's list has their names alone, and a name is read
 * by everyone. The drawing's patterns (tile, kilim, leopard) come with the field that names them
 * (11.5), its order by price with the price.
 */
export function Filters({ locale, words, catalog, cards, choice, count }: FiltersProps) {
  const groups = groupsToChoose(cards, choice, catalog);
  const colours = coloursToChoose(cards, choice, locale);
  const chosen = new Set(choice.colours.map((colour) => colour.id));
  // One colour is no choice, unless it is the one chosen, which can be taken off.
  const colourRow = colours.length > 1 || chosen.size > 0;
  return (
    <div className="grid grid-cols-[minmax(0,1fr)] gap-x-3 gap-y-[0.6rem] py-6 wide:grid-cols-[minmax(0,1fr)_auto]">
      {groups.length > 0 && (
        <div className={colourRow ? 'wide:col-span-2' : undefined}>
          <ChipRow label={words.list.groups}>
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
          </ChipRow>
        </div>
      )}
      {colourRow && (
        <div className="flex items-center gap-x-3">
          <span aria-hidden="true" className="text-caption text-muted">
            {words.list.colour}
          </span>
          <ChipRow label={words.list.colour}>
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
          </ChipRow>
        </div>
      )}
      {/* Read out when a choice changes it, so one element wherever it stands: on a computer at the end
          of the last row of chips, on a phone a line of its own, where the chips need theirs. */}
      <p role="status" className="self-center text-caption whitespace-nowrap text-muted wide:col-start-2">
        {countIn(locale, words.counts.bags, count)}
      </p>
    </div>
  );
}
