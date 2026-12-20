import type { ComponentProps } from 'react';
import { Icon } from './Icon';

interface RoundButtonProps extends Omit<ComponentProps<'button'>, 'children' | 'aria-label'> {
  icon: ComponentProps<typeof Icon>['name'];
  /** What it does, in the page's language: it shows only its sign. */
  label: string;
}

/** A sign in a round button, 44 pixels across for a finger: the header's and the sheets'. */
export function RoundButton({ icon, label, type = 'button', className = '', ...rest }: RoundButtonProps) {
  return (
    <button
      type={type}
      aria-label={label}
      className={`inline-grid size-11 flex-none place-items-center rounded-full text-ink transition-[background-color,opacity] duration-300 ease-store hover:bg-canvas-deep ${className}`}
      {...rest}
    >
      <Icon name={icon} />
    </button>
  );
}
