import type { RialAmount } from '@yalfan/shared/format/money';
import { Money } from '@yalfan/shared/ui/Money';
import { balanceWord } from './account';
import { magnitude } from '@yalfan/shared/format/balance';

/** A balance under the word that says whose it is, so the amount needs no minus. */
export function Balance({ name, balance, large = true }: { name: string; balance: RialAmount; large?: boolean }) {
  return (
    <div className="flex flex-col gap-1">
      <span className="text-sm text-body">{balanceWord(name, balance)}</span>
      <Money amount={magnitude(balance)} large={large} />
    </div>
  );
}
