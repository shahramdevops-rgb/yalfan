import { codeIn } from '../i18n/numbers';
import { mobileShown } from './answer';

/** A sentence with his number in it, in Persian digits, grouped as the workshop's own numbers are, to be looked over. */
export function Mobile({ text, mobile }: { text: string; mobile: string }) {
  const [before, after] = text.split('{mobile}');
  return (
    <>
      {before}
      <bdi dir="ltr" className="whitespace-nowrap">
        {codeIn('fa', mobileShown(mobile))}
      </bdi>
      {after}
    </>
  );
}
