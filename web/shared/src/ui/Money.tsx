import { formatRial, tomanLine, type RialAmount } from '../format/money';

interface MoneyProps {
  amount: RialAmount;
  /** The amount a row is about, larger; a second amount in the same row is shown smaller. */
  large?: boolean;
  /** The one amount a whole screen is about, largest: the contractor's balance on his app's home. */
  hero?: boolean;
  muted?: boolean;
}

/**
 * Every amount an app shows: the Rial figure, which is the amount, and under it a quieter line
 * with the Toman in words, so a Rial figure read as Toman, or the other way round, is seen at once
 * (ADR 0002 point 9, ADR 0024).
 */
export function Money({ amount, large = false, hero = false, muted = false }: MoneyProps) {
  const figure = hero ? 'text-3xl font-bold' : large ? 'text-lg font-bold' : 'font-medium';
  return (
    <span className="flex flex-col">
      <span className={`${figure} ${muted ? 'text-faint' : 'text-ink'}`}>{formatRial(amount)}</span>
      <span className={`${hero ? 'text-sm' : 'text-xs'} ${muted ? 'text-faint' : 'text-muted'}`}>
        {tomanLine(amount)}
      </span>
    </span>
  );
}
