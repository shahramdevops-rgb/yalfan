'use client';

import { Icon } from './Icon';
import { useSearchField, type SearchProps } from './useSearchField';

/** The search on a computer, as drawn: a rounded field always open in the header, its sign the button that searches. */
export function SearchField(props: SearchProps) {
  const { form, field, pending } = useSearchField(props);
  return (
    <form
      {...form}
      className="flex h-10 w-[clamp(11rem,20vw,16rem)] items-center rounded-full border border-hair-strong transition-colors duration-300 ease-store focus-within:border-accent has-[input:focus-visible]:outline-1 has-[input:focus-visible]:outline-accent"
    >
      <button
        type="submit"
        aria-label={props.label}
        className="grid h-full flex-none cursor-pointer place-items-center rounded-full ps-[0.9rem] pe-2 text-muted transition-colors duration-300 ease-store hover:text-ink"
      >
        <Icon
          name="search"
          className={`size-5 transition-opacity duration-300 ${pending ? 'opacity-40 delay-150' : ''}`}
        />
      </button>
      <input
        {...field}
        className="h-full w-full min-w-0 rounded-e-full bg-transparent pe-4 text-sm text-ink outline-none placeholder:text-muted pointer-coarse:text-base"
      />
    </form>
  );
}
