import { forwardRef, useId, type InputHTMLAttributes } from 'react';
import styles from './Form.module.css';

interface CheckboxFieldProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'id' | 'type'> {
  label: string;
  hint?: string;
}

export const CheckboxField = forwardRef<HTMLInputElement, CheckboxFieldProps>(
  function CheckboxField({ label, hint, ...inputProps }, ref) {
    const id = useId();
    const hintId = `${id}-hint`;
    return (
      <div className={styles.field}>
        <div className={styles.checkbox}>
          <input
            ref={ref}
            id={id}
            type="checkbox"
            aria-describedby={hint ? hintId : undefined}
            {...inputProps}
          />
          <label htmlFor={id}>{label}</label>
        </div>
        {hint && (
          <p id={hintId} className={styles.hint}>
            {hint}
          </p>
        )}
      </div>
    );
  },
);
