import type { FormHTMLAttributes } from 'react';
import styles from './Form.module.css';

/** Single-column form layout. Pass `noValidate`-style props through; validation messages come from zod. */
export function Form(props: FormHTMLAttributes<HTMLFormElement>) {
  return <form noValidate className={styles.form} {...props} />;
}
