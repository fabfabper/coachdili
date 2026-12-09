import { forwardRef, useId, type InputHTMLAttributes } from 'react';
import { describedBy } from './describedBy';
import { FieldMessages } from './FieldMessages';
import { Input } from './shadcn/input';
import { Label } from './shadcn/label';

interface TextFieldProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'id'> {
  label: string;
  /** Already translated error message. */
  error?: string;
  hint?: string;
}

/** Labelled input with hint and error message wired up via aria-describedby. */
export const TextField = forwardRef<HTMLInputElement, TextFieldProps>(function TextField(
  { label, error, hint, ...inputProps },
  ref,
) {
  const id = useId();
  const ids = { hintId: `${id}-hint`, errorId: `${id}-error` };

  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      <Input
        ref={ref}
        id={id}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(ids, hint, error)}
        {...inputProps}
      />
      <FieldMessages {...ids} hint={hint} error={error} />
    </div>
  );
});
