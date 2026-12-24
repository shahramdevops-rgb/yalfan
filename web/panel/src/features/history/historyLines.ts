import { formatDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { formatMobile } from '@yalfan/shared/format/mobile';
import { formatRial } from '@yalfan/shared/format/money';
import { t, type MessageKey } from '../../shared/i18n/fa';
import { measureNames } from '../catalog/measures';
import type { HistoryChange, HistoryField, HistoryFieldName } from './historyApi';

/** One line of a save in the history, in the workshop's words. */
export interface HistoryLine {
  text: string;
  /** A Rial amount, shown under the line with its words (ADR 0002 point 9). */
  amount?: string;
  /** The Rial amount it was before, smaller and quieter after the new one. */
  oldAmount?: string;
  /** What a new model or person was made with, or the bags folded under one line. */
  details?: string[];
  /** The details stay closed until tapped: a new model can bring hundreds of bags in one save. */
  folded?: boolean;
}

/** More bag lines than this in one save are folded under one line. */
export const foldBagsAfter = 6;

/**
 * Kept left to right inside a Persian line, as the model's and the lists' pages show them: a bag's
 * code or a mobile would otherwise read in reverse groups («۲۲۳۳ ۱۱۱ ۰۹۱۲»). A Unicode isolate,
 * because the lines are text.
 */
export const leftToRight = (text: string) => `\u2066${text}\u2069`;

const fieldLabels: Record<HistoryFieldName, MessageKey> = {
  name: 'history.field.name',
  description: 'model.description',
  category: 'model.category',
  active: 'history.field.active',
  position: 'history.field.position',
  fabric: 'history.field.fabric',
  colour: 'history.field.colour',
  size: 'history.field.size',
  amount: 'history.field.amount',
  startsOn: 'history.field.startsOn',
  fullName: 'parties.fullName',
  mobileNumber: 'parties.mobile',
  notes: 'parties.notes',
  startDate: 'parties.startDate',
  iban: 'history.field.iban',
  place: 'history.field.place',
  stage: 'history.field.stage',
  inStore: 'history.field.inStore',
  removed: 'history.field.removed',
  colours: 'history.field.colours',
  price: 'history.field.price',
  width: 'measures.width',
  height: 'measures.height',
  depth: 'measures.depth',
  strap: 'measures.strap',
};

type RecordPart = 'model' | 'contractor' | 'worker';

/** A line, and whether it is about a bag or the order of the sizes, parts or photos, to fold or merge afterwards. */
interface Drafted extends HistoryLine {
  about?: 'bag' | 'sizeOrder' | 'partOrder' | 'photoOrder';
}

/**
 * The lines of one save, in the API's order: the record itself, then its sizes, bags, photos, parts,
 * rates and stages. The sizes, parts or photos dragged into a new order become one line each; more
 * than a few bags fold under one.
 */
export function describeSave(changes: readonly HistoryChange[]): HistoryLine[] {
  const drafted = changes.flatMap(describeChange);

  const lines: HistoryLine[] = [];
  const bags = drafted.filter((line) => line.about === 'bag');
  const foldBags = bags.length > foldBagsAfter;
  const ordersShown = new Set<Drafted['about']>();
  let bagsShown = false;

  for (const { about, ...line } of drafted) {
    if (about === 'sizeOrder' || about === 'partOrder' || about === 'photoOrder') {
      if (!ordersShown.has(about)) {
        lines.push(line);
        ordersShown.add(about);
      }
    } else if (about === 'bag' && foldBags) {
      if (!bagsShown) {
        lines.push({ text: bagsSummary(changes, bags.length), details: bags.map((bag) => bag.text), folded: true });
        bagsShown = true;
      }
    } else {
      lines.push(line);
    }
  }

  return lines;
}

function describeChange(change: HistoryChange): Drafted[] {
  switch (change.part) {
    case 'model':
    case 'contractor':
    case 'worker':
      return describeRecord(change.part, change);
    case 'size':
      return describeSize(change);
    case 'bag':
      return describeBag(change).map((text) => ({ text, about: 'bag' }));
    case 'pattern':
      return describePattern(change);
    case 'photo':
      return describePhoto(change);
    case 'part':
      return describePart(change);
    case 'rate':
      return [describeRate(change)];
    case 'stage':
      return [
        {
          text: t(change.action === 'deleted' ? 'history.stageRemoved' : 'history.stageAdded', {
            name: change.label ?? '',
          }),
        },
      ];
  }
}

function describeRecord(part: RecordPart, change: HistoryChange): Drafted[] {
  if (change.action === 'created') {
    return [
      {
        text: t(`history.created.${part}`),
        details: change.fields.map((field) => (field.name === 'iban' ? t('history.ibanSet') : valued(field))),
      },
    ];
  }

  return change.fields.map((field) => {
    if (field.name === 'active') {
      return { text: t(field.new === 'true' ? `history.on.${part}` : `history.off.${part}`) };
    }

    // The store's switch, a model's only (ADR 0060).
    if (field.name === 'inStore') {
      return { text: t(field.new === 'true' ? 'history.storeOn' : 'history.storeOff') };
    }

    if (field.name === 'price') {
      return priceLine(field);
    }

    if (field.name === 'iban') {
      return { text: ibanLine(field) };
    }

    return { text: changed(field) };
  });
}

function describeSize(change: HistoryChange): Drafted[] {
  const name = (field: HistoryFieldName) => change.fields.find((f) => f.name === field);

  if (change.action === 'created') {
    // A model's first size takes the measures it had (ADR 0081), so the owner reads where they went.
    const measures = change.fields.filter((field) => isMeasure(field.name));
    return [
      {
        text: t('history.sizeAdded', { name: name('name')?.new ?? change.label ?? '' }),
        ...(measures.length > 0 && { details: measures.map(valued) }),
      },
    ];
  }

  return change.fields.map((field) => {
    if (field.name === 'position') {
      return { text: t('history.sizesReordered'), about: 'sizeOrder' };
    }

    if (field.name === 'name') {
      return { text: t('history.sizeRenamed', { old: field.old ?? '', new: field.new ?? '' }) };
    }

    return { text: t('history.ofSize', { name: change.label ?? '', change: changed(field) }) };
  });
}

function describeBag(change: HistoryChange): string[] {
  const code = leftToRight(toPersianDigits(change.label ?? ''));

  if (change.action === 'created') {
    // Fabric, colour and the size if it has one, in that order, as the bag is named on its page.
    const made = (['fabric', 'colour', 'size'] as const)
      .map((name) => change.fields.find((field) => field.name === name)?.new)
      .filter((value): value is string => Boolean(value));
    return [t('history.bagAdded', { code, made: made.join('، ') })];
  }

  return change.fields.map((field) => {
    if (field.name === 'active') {
      return t(field.new === 'true' ? 'history.on.bag' : 'history.off.bag', { code });
    }

    if (field.name === 'size' && field.old === null) {
      return t('history.bagSized', { code, size: field.new ?? '' });
    }

    return t('history.ofBag', { code, change: changed(field) });
  });
}

/** A bag of the store (task 11.4i), named by its number in the model: made by its first photo, or said to be of a fabric. */
function describePattern(change: HistoryChange): Drafted[] {
  const name = toPersianDigits(change.label ?? '');

  if (change.action === 'created') {
    return [{ text: t('history.patternAdded', { name }) }];
  }

  return change.fields.map((field) => ({ text: t('history.ofPattern', { name, change: changed(field) }) }));
}

/** A photo (ADR 0067), named by the number of its bag in the store: put in, taken off, or dragged with the others. */
function describePhoto(change: HistoryChange): Drafted[] {
  const name = toPersianDigits(change.label ?? '');

  if (change.action === 'created') {
    return [{ text: t('history.photoAdded', { name }) }];
  }

  return change.fields.map((field) =>
    field.name === 'removed'
      ? { text: t('history.photoRemoved', { name }) }
      : { text: t('history.photosReordered', { name }), about: 'photoOrder' },
  );
}

/** A part of the model's making (ADR 0033): added on its side, renamed, moved, switched, given another kind of work. */
function describePart(change: HistoryChange): Drafted[] {
  const name = change.label ?? '';

  if (change.action === 'created') {
    const value = (field: HistoryFieldName) => change.fields.find((f) => f.name === field)?.new;
    const partName = value('name') ?? name;
    return [
      {
        text:
          value('place') === 'Inside'
            ? t('history.partAddedInside', { name: partName })
            : t('history.partAddedOutside', { name: partName, stage: value('stage') ?? t('history.none') }),
      },
    ];
  }

  return change.fields.map((field) => {
    if (field.name === 'position') {
      return { text: t('history.partsReordered'), about: 'partOrder' };
    }

    if (field.name === 'name') {
      return { text: t('history.partRenamed', { old: field.old ?? '', new: field.new ?? '' }) };
    }

    if (field.name === 'active') {
      return { text: t(field.new === 'true' ? 'history.on.part' : 'history.off.part', { name }) };
    }

    return { text: t('history.ofPart', { name, change: changed(field) }) };
  });
}

function describeRate(change: HistoryChange): Drafted {
  const startsOn = change.fields.find((field) => field.name === 'startsOn')?.new;
  const amount = change.fields.find((field) => field.name === 'amount')?.new;
  const text = t('history.rateAdded', {
    part: change.label ?? '',
    date: startsOn ? formatDay(startsOn) : '',
  });

  return amount ? { text, amount } : { text };
}

/** The store's price of a model (ADR 0079), typed, changed or taken off, each amount with its words. */
function priceLine({ old, new: price }: HistoryField): Drafted {
  const text = t(price === null ? 'history.priceRemoved' : old === null ? 'history.priceSet' : 'history.priceChanged');
  return { text, ...(price !== null && { amount: price }), ...(old !== null && { oldAmount: old }) };
}

/** Set, replaced or removed; an entry from before ADR 0027 knows only that it changed. */
function ibanLine(field: HistoryField): string {
  if (field.old === 'false') {
    return t('history.ibanSet');
  }

  if (field.new === 'false') {
    return t('history.ibanRemoved');
  }

  return t('history.ibanChanged');
}

function bagsSummary(changes: readonly HistoryChange[], count: number): string {
  const bags = changes.filter((change) => change.part === 'bag');
  const allNew = bags.every((change) => change.action === 'created');
  return t(allNew ? 'history.bagsAdded' : 'history.bagsChanged', { count: toPersianDigits(String(count)) });
}

/** «نام: کیف دستی ← کیف دستی چرمی»: the old value, then the new, read from the right. */
function changed(field: HistoryField): string {
  return t('history.changed', {
    field: label(field.name),
    old: shown(field.name, field.old),
    new: shown(field.name, field.new),
  });
}

/** «پهنا: ۴۰ سانتی‌متر»: what something was made with. */
function valued(field: HistoryField): string {
  return t('history.value', { field: label(field.name), value: shown(field.name, field.new) });
}

const isMeasure = (name: HistoryFieldName) => measureNames.some((measure) => measure === name);

function label(name: HistoryFieldName): string {
  return t(fieldLabels[name]);
}

/** A value as the panel shows it elsewhere; nothing is «—». */
function shown(name: HistoryFieldName, value: string | null): string {
  // A bag's colours (ADR 0071): none put right is its first photo's guess, an empty list none of the thirteen.
  if (name === 'colours' && value) {
    return value
      .split(',')
      .map((code) => t(`colourFamily.${code.toLowerCase()}` as MessageKey))
      .join('، ');
  }

  if (name === 'colours' && value === null) {
    return t('history.coloursGuessed');
  }

  if (value === null || value === '') {
    return t('history.none');
  }

  switch (name) {
    case 'mobileNumber':
      return leftToRight(formatMobile(value));
    case 'startDate':
    case 'startsOn':
      return formatDay(value);
    case 'amount':
      return formatRial(value as `${number}`);
    case 'active':
      return t(value === 'true' ? 'list.columnActive' : 'list.inactive');
    case 'position':
      return toPersianDigits(value);
    case 'width':
    case 'height':
    case 'depth':
    case 'strap':
      return t('history.centimetres', { value: toPersianDigits(value) });
    case 'place':
      return t(value === 'Inside' ? 'parts.inside' : 'parts.outside');
    default:
      return value;
  }
}
