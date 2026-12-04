import type { ReactNode } from 'react';
import styles from './Form.module.css';

interface FormSectionProps {
  legend: string;
  children: ReactNode;
}

/** A titled group of fields within a form. */
export function FormSection({ legend, children }: FormSectionProps) {
  return (
    <fieldset className={styles.section}>
      <legend className={styles.legend}>{legend}</legend>
      {children}
    </fieldset>
  );
}
