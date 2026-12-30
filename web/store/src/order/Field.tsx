import type { ComponentProps, ReactNode } from 'react';

interface FieldProps extends Omit<ComponentProps<'input'>, 'className'> {
  name: string;
  label: string;
  /** Said beside its name: it may be left empty. */
  optional?: string;
  /** What it is for, under it. */
  hint?: ReactNode;
  /** What is wrong with it, under it. */
  fault?: string;
  /** Several lines to write in. */
  lines?: number;
  /** Where it stands in the form's grid. */
  place?: string;
}

/**
 * One field of the order's form: its name over it, always in sight, and what is wrong with it under it. A box with the small
 * corners of a card and not a pill, as the login's one number is: these are written in, from the start of the line, one
 * under the other.
 */
export function Field({ name, label, optional, hint, fault, lines, place = '', ...input }: FieldProps) {
  const described = [fault && `${name}-fault`, hint && `${name}-hint`].filter(Boolean).join(' ');
  const shared = {
    id: name,
    name,
    required: !optional,
    'aria-invalid': fault ? true : undefined,
    'aria-describedby': described || undefined,
    // 1rem at least, or an iPhone brings the page closer as a field is written in.
    className: `w-full rounded-card border bg-canvas px-4 text-base text-ink transition-colors duration-300 ease-store outline-none focus:border-accent focus-visible:outline-1 focus-visible:outline-accent ${fault ? 'border-ink' : 'border-hair-strong'} ${lines ? 'py-3 leading-[1.8]' : 'h-12'}`,
  };
  return (
    <div className={`grid content-start gap-2 ${place}`}>
      <label htmlFor={name} className="font-medium">
        {label}
        {/* The space is needed: without it the last letter of the one joins the first of the other. */}
        {optional && <span className="text-sm font-normal text-muted"> {optional}</span>}
      </label>
      {lines ? (
        <textarea {...(input as ComponentProps<'textarea'>)} {...shared} rows={lines} />
      ) : (
        <input type="text" {...input} {...shared} />
      )}
      {fault && (
        <p id={`${name}-fault`} className="text-sm font-medium text-pretty">
          {fault}
        </p>
      )}
      {hint && (
        <p id={`${name}-hint`} className="text-sm text-pretty text-ink-soft">
          {hint}
        </p>
      )}
    </div>
  );
}
