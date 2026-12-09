import { forwardRef, useId, type TextareaHTMLAttributes } from 'react';
import { describedBy } from './describedBy';
import { FieldMessages } from './FieldMessages';
import { Label } from './shadcn/label';
import { Textarea } from './shadcn/textarea';

interface TextAreaFieldProps extends Omit<TextareaHTMLAttributes<HTMLTextAreaElement>, 'id'> {
  label: string;
  /** Already translated error message. */
  error?: string;
  hint?: string;
}

/** Labelled multi-line input with hint and error message wired up via aria-describedby. */
export const TextAreaField = forwardRef<HTMLTextAreaElement, TextAreaFieldProps>(
  function TextAreaField({ label, error, hint, rows = 4, ...textareaProps }, ref) {
    const id = useId();
    const ids = { hintId: `${id}-hint`, errorId: `${id}-error` };

    return (
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={id}>{label}</Label>
        <Textarea
          ref={ref}
          id={id}
          rows={rows}
          aria-invalid={error ? true : undefined}
          aria-describedby={describedBy(ids, hint, error)}
          {...textareaProps}
        />
        <FieldMessages {...ids} hint={hint} error={error} />
      </div>
    );
  },
);
