/** How far along its steps a page is, drawn as one bar a step; the sentence above says it in words. */
export function StepBar({ index, count }: { index: number; count: number }) {
  return (
    <div className="-mt-3 flex gap-1.5" aria-hidden>
      {Array.from({ length: count }, (_, at) => (
        <span key={at} className={`h-1.5 flex-1 rounded-full ${at <= index ? 'bg-brand' : 'bg-fill'}`} />
      ))}
    </div>
  );
}
