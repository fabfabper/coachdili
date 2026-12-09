import { forwardRef, useId, type InputHTMLAttributes } from 'react';
import { Label } from './shadcn/label';

interface CheckboxFieldProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'id' | 'type'> {
  label: string;
  hint?: string;
}

/** A native checkbox (works with react-hook-form's register), tinted with the theme's primary colour. */
export const CheckboxField = forwardRef<HTMLInputElement, CheckboxFieldProps>(
  function CheckboxField({ label, hint, ...inputProps }, ref) {
    const id = useId();
    const hintId = `${id}-hint`;
    return (
      <div className="flex flex-col gap-1">
        <div className="flex min-h-11 items-center gap-3">
          <input
            ref={ref}
            id={id}
            type="checkbox"
            className="size-5 shrink-0 cursor-pointer accent-[var(--color-primary)]"
            aria-describedby={hint ? hintId : undefined}
            {...inputProps}
          />
          <Label htmlFor={id} className="cursor-pointer text-base font-medium">
            {label}
          </Label>
        </div>
        {hint && (
          <p id={hintId} className="text-sm text-muted-foreground">
            {hint}
          </p>
        )}
      </div>
    );
  },
);
