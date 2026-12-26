// How a row of a material's stock is named (task 6.2b): what it is, and its day.
import { formatDate, formatDay } from '@yalfan/shared/format/dates';
import { t } from '../../shared/i18n/fa';
import type { Movement } from './stock';

export const movementTitle = (movement: Pick<Movement, 'kind'>) =>
  t(movement.kind === 'count' ? 'movements.count' : 'movements.purchase');

/** The day a purchase came or a count was made; of a row that takes one back, the day it was written. */
export const movementDay = (movement: Pick<Movement, 'reverses' | 'occurredOn' | 'recordedAt'>) =>
  movement.reverses === null ? formatDay(movement.occurredOn) : formatDate(movement.recordedAt);
