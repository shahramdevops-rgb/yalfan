interface TelephoneProps {
  /** The number as a phone dials it (`tel:`), and as the page's visitor reads it (src/shell/contact.ts). */
  href: string;
  number: string;
  className: string;
}

/**
 * A number a tap dials. Left to right whatever the page, as it is dialled: Arabic digits are read as right to left
 * text, and `dir` alone would put the groups in the opposite order (ADR 0077 point 4).
 */
export function Telephone({ href, number, className }: TelephoneProps) {
  return (
    <a href={href} className={`whitespace-nowrap lining-nums tabular-nums ${className}`}>
      <bdo dir="ltr" translate="no">
        {number}
      </bdo>
    </a>
  );
}
