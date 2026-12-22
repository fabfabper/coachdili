import { cva, type VariantProps } from 'class-variance-authority';
import type * as React from 'react';
import { cn } from '@/shared/lib/cn';

const badgeVariants = cva(
  'inline-flex w-fit shrink-0 items-center justify-center gap-1 rounded-[var(--radius-sm)] border px-2 py-0.5 text-xs leading-5 font-semibold tracking-[var(--letter-spacing-caps)] whitespace-nowrap uppercase',
  {
    variants: {
      variant: {
        neutral: 'border-primary/30 bg-primary/10 text-primary',
        success: 'border-success/30 bg-success/12 text-success',
        warning: 'border-warning/35 bg-warning/12 text-warning',
        muted: 'border-border bg-muted/60 text-muted-foreground',
      },
    },
    defaultVariants: {
      variant: 'neutral',
    },
  },
);

function Badge({
  className,
  variant,
  ...props
}: React.ComponentProps<'span'> & VariantProps<typeof badgeVariants>) {
  return (
    <span data-slot="badge" className={cn(badgeVariants({ variant }), className)} {...props} />
  );
}

export { Badge };
