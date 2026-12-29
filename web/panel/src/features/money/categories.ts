// The expense categories as the panel shows them (task 7.3, ADR 0096): in which order, and which of them has to be
// explained, kept apart from the components so it is tested without a browser.
import type { components } from '../../shared/api/schema';
import { byPersianName } from '../../shared/format/persianOrder';
import { moneyAddress } from './money';

export type ExpenseCategory = components['schemas']['ExpenseCategoryDetails'];

export const expenseCategoriesAddress = `${moneyAddress}/categories`;

/** The two that are no ordinary expense stand after them, where the eye does not look for one: «متفرقه», «برداشت شخصی». */
const place: Readonly<Record<ExpenseCategory['kind'], number>> = { expense: 0, other: 1, personal: 2 };

/** In the order of the alphabet, the two that are no ordinary expense last. */
export const inOrder = (categories: readonly ExpenseCategory[]): ExpenseCategory[] =>
  byPersianName(categories).sort((a, b) => place[a.kind] - place[b.kind]);

/** «متفرقه» says nothing by itself, so its row says what it was in words; any other says enough (ADR 0096 point 3). */
export const needsWords = ({ kind }: Pick<ExpenseCategory, 'kind'>) => kind === 'other';

/** The longest name, as the API takes it. */
export const categoryNameMaxLength = 40;
