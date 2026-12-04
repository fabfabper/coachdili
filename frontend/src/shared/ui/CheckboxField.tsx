import { forwardRef, useId, type InputHTMLAttributes } from 'react';
import styles from './Form.module.css';

interface CheckboxFieldProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'id' | 'type'> {
  label: string;
}

export const CheckboxField = forwardRef<HTMLInputElement, CheckboxFieldProps>(
  function CheckboxField({ label, ...inputProps }, ref) {
    const id = useId();
    return (
      <div className={styles.checkbox}>
        <input ref={ref} id={id} type="checkbox" {...inputProps} />
        <label htmlFor={id}>{label}</label>
      </div>
    );
  },
);
