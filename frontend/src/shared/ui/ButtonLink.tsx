import { Link, type LinkProps } from 'react-router';
import styles from './Form.module.css';

interface ButtonLinkProps extends LinkProps {
  variant?: 'primary' | 'secondary';
}

/** A navigation link that looks like a button (e.g. "New client"). */
export function ButtonLink({ variant = 'primary', className, ...props }: ButtonLinkProps) {
  return (
    <Link
      className={[styles.button, styles.buttonLink, styles[variant], className]
        .filter(Boolean)
        .join(' ')}
      {...props}
    />
  );
}
