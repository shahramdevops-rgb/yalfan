import { quotedParts } from './help';

/** A sentence whose quoted words, a button's or a page's name, stand out from the rest. */
export function HelpText({ children }: { children: string }) {
  return (
    <p className="leading-7 text-body">
      {quotedParts(children).map(({ part, quoted }, index) =>
        quoted ? (
          <span key={index} className="font-medium text-ink">
            {part}
          </span>
        ) : (
          part
        ),
      )}
    </p>
  );
}
