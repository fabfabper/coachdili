import type * as React from 'react';
import { cn } from '@/shared/lib/cn';
import { controlClasses } from './input';

function Textarea({ className, ...props }: React.ComponentProps<'textarea'>) {
  return (
    <textarea
      data-slot="textarea"
      className={cn(controlClasses, 'min-h-24 resize-y py-3', className)}
      {...props}
    />
  );
}

export { Textarea };
