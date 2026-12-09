import type * as React from 'react';
import { cn } from '@/shared/lib/cn';

/** Base classes of text-like controls (also used by Textarea and NativeSelect). 1rem font: no iOS zoom. */
export const controlClasses =
  'w-full min-w-0 rounded-[var(--radius-md)] border border-[var(--card-border)] bg-input-background px-4 text-base text-foreground shadow-[inset_0_1px_2px_oklch(0_0_0/0.06)] backdrop-blur-md transition-[color,box-shadow,border-color] outline-none placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/40 disabled:cursor-not-allowed disabled:opacity-60 aria-invalid:border-destructive aria-invalid:ring-destructive/25';

function Input({ className, type, ...props }: React.ComponentProps<'input'>) {
  return (
    <input
      type={type}
      data-slot="input"
      className={cn(controlClasses, 'h-11 py-2', className)}
      {...props}
    />
  );
}

export { Input };
