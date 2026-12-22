import type { ButtonHTMLAttributes } from 'react';
import { cn } from '@/shared/lib/cn';
import { Button as UiButton } from './shadcn/button';

const variantMap = { primary: 'default', secondary: 'glass', highlight: 'highlight' } as const;

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  /** `highlight` (pink) is reserved for the few most important actions, e.g. "Book" on the client start page. */
  variant?: 'primary' | 'secondary' | 'highlight';
}

/** Full width on phones (easy to tap), content width from `sm`. */
export function Button({ variant = 'primary', type = 'button', className, ...props }: ButtonProps) {
  return (
    <UiButton
      type={type}
      variant={variantMap[variant]}
      className={cn('w-full sm:w-auto sm:self-start', className)}
      {...props}
    />
  );
}
