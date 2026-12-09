import { ChevronDownIcon } from 'lucide-react';
import type * as React from 'react';
import { cn } from '@/shared/lib/cn';
import { controlClasses } from './input';

// A native <select>: the phone's own picker is the best mobile UX.
function NativeSelect({ className, ...props }: React.ComponentProps<'select'>) {
  return (
    <div
      className="group/native-select relative w-full has-[select:disabled]:opacity-60"
      data-slot="native-select-wrapper"
    >
      <select
        data-slot="native-select"
        className={cn(controlClasses, 'h-11 appearance-none py-2 pr-10', className)}
        {...props}
      />
      <ChevronDownIcon
        className="pointer-events-none absolute top-1/2 right-3.5 size-4 -translate-y-1/2 text-muted-foreground select-none"
        aria-hidden="true"
        data-slot="native-select-icon"
      />
    </div>
  );
}

function NativeSelectOption({ className, ...props }: React.ComponentProps<'option'>) {
  return (
    <option
      data-slot="native-select-option"
      className={cn('bg-[Canvas] text-[CanvasText]', className)}
      {...props}
    />
  );
}

export { NativeSelect, NativeSelectOption };
