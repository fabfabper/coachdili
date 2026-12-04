import type { ReactNode } from 'react';
import styles from './Form.module.css';

interface AlertProps {
  tone: 'error' | 'info';
  children: ReactNode;
}

/** Errors are announced immediately (role=alert), info messages politely (role=status). */
export function Alert({ tone, children }: AlertProps) {
  return (
    <div
      role={tone === 'error' ? 'alert' : 'status'}
      className={`${styles.alert} ${tone === 'error' ? styles.alertError : styles.alertInfo}`}
    >
      {children}
    </div>
  );
}
