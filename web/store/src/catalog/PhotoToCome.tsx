interface PhotoToComeProps {
  /** On a bag's own page, where the frame is the page's largest thing. */
  large?: boolean;
}

/**
 * Where a bag's photo goes, in the 4:5 frame every photo of the store has, so nothing moves when one
 * comes (the brief). Until the workshop has put one in (11.4, 11.4b), the frame carries the small
 * label sewn on every Yalfan bag, rather than a grey box or a drawing of some other bag.
 */
export function PhotoToCome({ large = false }: PhotoToComeProps) {
  const [label, stitches] = large
    ? ['rounded-[5px] p-[6px] text-[2.5rem]', 'rounded-[2px] px-7 pt-2 pb-[0.9rem]']
    : ['rounded-[3px] p-[3px] text-lg', 'rounded-[1px] px-3 pt-1 pb-[0.4rem]'];
  return (
    <div aria-hidden="true" className="grid aspect-[4/5] place-items-center bg-canvas-deep">
      <span
        dir="ltr"
        translate="no"
        className={`border border-gold font-mark leading-none font-semibold text-olive-deep ${label}`}
      >
        <span className={`block border border-dashed border-gold ${stitches}`}>Yalfan</span>
      </span>
    </div>
  );
}
