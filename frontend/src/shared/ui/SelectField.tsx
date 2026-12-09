import { forwardRef, useId, type SelectHTMLAttributes } from 'react';
import { describedBy } from './describedBy';
import { FieldMessages } from './FieldMessages';
import { Label } from './shadcn/label';
import { NativeSelect, NativeSelectOption } from './shadcn/native-select';

export interface SelectOption {
  value: string;
  label: string;
}

interface SelectFieldProps extends Omit<SelectHTMLAttributes<HTMLSelectElement>, 'id'> {
  label: string;
  options: readonly SelectOption[];
  /** Already translated error message. */
  error?: string;
  hint?: string;
}

export const SelectField = forwardRef<HTMLSelectElement, SelectFieldProps>(function SelectField(
  { label, options, error, hint, ...selectProps },
  ref,
) {
  const id = useId();
  const ids = { hintId: `${id}-hint`, errorId: `${id}-error` };

  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      <NativeSelect
        ref={ref}
        id={id}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(ids, hint, error)}
        {...selectProps}
      >
        {options.map((option) => (
          <NativeSelectOption key={option.value} value={option.value}>
            {option.label}
          </NativeSelectOption>
        ))}
      </NativeSelect>
      <FieldMessages {...ids} hint={hint} error={error} />
    </div>
  );
});
