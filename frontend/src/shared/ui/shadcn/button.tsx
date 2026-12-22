import { cva, type VariantProps } from 'class-variance-authority';
import { Slot } from 'radix-ui';
import type * as React from 'react';
import { cn } from '@/shared/lib/cn';

// Flat, nearly square editorial buttons with uppercase display type; `glass` is the outlined secondary style,
// `highlight` the Candy Pink style reserved for the few most important actions.
const buttonVariants = cva(
  "inline-flex min-h-11 shrink-0 cursor-pointer items-center justify-center gap-2 rounded-[var(--radius-sm)] px-5 py-2 text-center font-[family-name:var(--font-display)] text-base leading-tight font-semibold tracking-[var(--letter-spacing-caps)] uppercase no-underline transition-[filter,background-color,color] outline-none select-none hover:no-underline focus-visible:ring-[3px] focus-visible:ring-ring/50 active:scale-[0.98] disabled:pointer-events-none disabled:opacity-55 aria-invalid:ring-destructive/20 [&_svg]:pointer-events-none [&_svg]:shrink-0 [&_svg:not([class*='size-'])]:size-5",
  {
    variants: {
      variant: {
        default: 'bg-primary text-primary-foreground hover:bg-[var(--color-primary-strong)]',
        highlight:
          'bg-[var(--color-highlight)] text-[var(--color-highlight-contrast)] hover:bg-[var(--color-highlight-strong)]',
        glass: 'border border-primary bg-transparent text-primary hover:bg-primary/8',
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
