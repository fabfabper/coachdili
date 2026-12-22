import { Link, type LinkProps } from 'react-router';
import { cn } from '@/shared/lib/cn';
import { buttonVariants } from './shadcn/button';

const variantMap = { primary: 'default', secondary: 'glass', highlight: 'highlight' } as const;

interface ButtonLinkProps extends LinkProps {
  /** `highlight` (pink) is reserved for the few most important actions, e.g. "Book" on the client start page. */
  variant?: 'primary' | 'secondary' | 'highlight';
}

/** A navigation link that looks like a button (e.g. "New client"). */
export function ButtonLink({ variant = 'primary', className, ...props }: ButtonLinkProps) {
  return (
    <Link
      className={cn(
        buttonVariants({ variant: variantMap[variant] }),
        'w-full sm:w-auto sm:self-start',
        className,
      )}
      {...props}
    />
  );
}
