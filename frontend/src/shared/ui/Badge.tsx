import type { ReactNode } from 'react';
import styles from './Badge.module.css';

interface BadgeProps {
  tone?: 'neutral' | 'success' | 'warning' | 'muted';
  children: ReactNode;
}

/** A short status label, e.g. "Archived". Information is in the text, never only in the colour. */
export function Badge({ tone = 'neutral', children }: BadgeProps) {
  return <span className={`${styles.badge} ${styles[tone]}`}>{children}</span>;
}
