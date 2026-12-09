import type { ButtonHTMLAttributes } from 'react';
import { cn } from '@/shared/lib/cn';
import { Button as UiButton } from './shadcn/button';

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'secondary';
}

/** Full width on phones (easy to tap), content width from `sm`. */
export function Button({ variant = 'primary', type = 'button', className, ...props }: ButtonProps) {
  return (
    <UiButton
      type={type}
      variant={variant === 'primary' ? 'default' : 'glass'}
      className={cn('w-full sm:w-auto sm:self-start', className)}
      {...props}
    />
  );
}
