import { useState } from 'react';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { attempt } from '../../shared/api/refusal';
import type { Write } from '../../shared/api/serialWrites';
import { t } from '../../shared/i18n/fa';
import { Switch } from '../../shared/ui/Switch';
import { patternsApi, type Pattern } from './patternsApi';

interface SoldOutSwitchProps {
  productId: string;
  pattern: Pattern;
  /** The bag's name, «کیف ۲», for the switch's own name. */
  name: string;
  write: Write<Pattern[]>;
}

/**
 * Whether the bag is sold out (task 11.7b, ADR 0098), at the end of its heading: the store still shows it, says
 * «تمام شد» and lets nobody put it in the cart. What that does is said only while it is on, when it matters.
 */
export function SoldOutSwitch({ productId, pattern, name, write }: SoldOutSwitchProps) {
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string>();

  async function turn(isSoldOut: boolean) {
    setSaving(true);
    setError(
      await attempt(
        () => write(() => patternsApi.setSoldOut(productId, pattern.id, isSoldOut)),
        () => undefined,
      ),
    );
    setSaving(false);
  }

  return (
    <>
      <div className="ms-auto flex items-center gap-2 self-center">
        <span aria-hidden="true" className="text-sm font-medium text-label">
          {t('patterns.soldOut')}
        </span>
        <Switch
          checked={pattern.isSoldOut}
          onChange={(isSoldOut) => void turn(isSoldOut)}
          label={t('patterns.soldOutLabel', { name })}
          disabled={saving}
        />
      </div>
      {pattern.isSoldOut && <p className="basis-full text-sm text-muted">{t('patterns.soldOutNote')}</p>}
      {error && (
        <div className="basis-full">
          <FieldError>{error}</FieldError>
        </div>
      )}
    </>
  );
}
