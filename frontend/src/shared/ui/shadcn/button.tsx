import { cva, type VariantProps } from 'class-variance-authority';
import { Slot } from 'radix-ui';
import type * as React from 'react';
import { cn } from '@/shared/lib/cn';

// Capsule buttons; `glass` is the translucent secondary style of the liquid-glass theme (tokens.css), `highlight` the
// Candy Pink style reserved for the few most important actions.
const buttonVariants = cva(
  "inline-flex min-h-11 shrink-0 cursor-pointer items-center justify-center gap-2 rounded-full px-4 py-2 text-center text-base leading-tight font-semibold no-underline transition-[filter,background-color,box-shadow,transform] outline-none select-none hover:no-underline focus-visible:ring-[3px] focus-visible:ring-ring/50 active:scale-[0.98] disabled:pointer-events-none disabled:opacity-55 aria-invalid:ring-destructive/20 [&_svg]:pointer-events-none [&_svg]:shrink-0 [&_svg:not([class*='size-'])]:size-5",
  {
    variants: {
      variant: {
        default:
          'bg-[linear-gradient(180deg,var(--color-primary),var(--color-primary-strong))] text-primary-foreground shadow-[inset_0_1px_0_oklch(1_0_0/0.35),0_6px_18px_color-mix(in_srgb,var(--color-primary)_35%,transparent)] hover:brightness-110',
        highlight:
          'bg-[linear-gradient(180deg,var(--color-highlight),var(--color-highlight-strong))] text-[var(--color-highlight-contrast)] shadow-[inset_0_1px_0_oklch(1_0_0/0.35),0_6px_18px_color-mix(in_srgb,var(--color-highlight)_35%,transparent)] hover:brightness-110',
        glass: 'glass text-primary hover:brightness-105',
        destructive: 'bg-destructive text-white hover:bg-destructive/90',
        ghost: 'text-primary hover:bg-primary/10',
        link: 'min-h-0 px-0 text-primary underline-offset-4 hover:underline',
      },
      size: {
        default: '',
        icon: 'size-11 px-0',
      },
    },
    defaultVariants: {
      variant: 'default',
      size: 'default',
    },
  },
);

function Button({
  className,
  variant,
  size,
  asChild = false,
  ...props
}: React.ComponentProps<'button'> &
  VariantProps<typeof buttonVariants> & {
    asChild?: boolean;
  }) {
  const Comp = asChild ? Slot.Root : 'button';

  return (
    <Comp
      data-slot="button"
      data-variant={variant}
      className={cn(buttonVariants({ variant, size, className }))}
      {...props}
    />
  );
}

export { Button, buttonVariants };
