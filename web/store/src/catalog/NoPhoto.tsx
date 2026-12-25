/**
 * Where a bag's photo goes before the workshop has put one in (ADR 0067), as drawn in the second look:
 * the cloth's weave in the tint, a stitched line inside its edge and the name «Yalfan», the mark sewn on
 * every bag, rather than a grey box or another bag's photo. It fills its frame, whose 4:5 keeps the page
 * from moving when a photo comes, and sizes its name by the frame's own width.
 */
export function NoPhoto() {
  return (
    <div aria-hidden="true" className="@container absolute inset-0 grid place-items-center woven">
      <span className="absolute inset-x-[6%] inset-y-[4.8%] rounded-[3cqi] border border-dashed border-gold" />
      <span
        dir="ltr"
        translate="no"
        className="font-wordmark text-[clamp(1rem,6.5cqi,2.75rem)] leading-none font-medium text-olive-deep"
      >
        Yalfan
      </span>
    </div>
  );
}
