import { Link, type LinkProps } from 'react-router';
import { cn } from '@/shared/lib/cn';
import { buttonVariants } from './shadcn/button';

interface ButtonLinkProps extends LinkProps {
  variant?: 'primary' | 'secondary';
}

/** A navigation link that looks like a button (e.g. "New client"). */
export function ButtonLink({ variant = 'primary', className, ...props }: ButtonLinkProps) {
  return (
    <Link
      className={cn(
        buttonVariants({ variant: variant === 'primary' ? 'default' : 'glass' }),
        'w-full sm:w-auto sm:self-start',
        className,
      )}
      {...props}
    />
  );
}
