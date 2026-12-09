import type { ReactNode } from 'react';
import { CircleAlertIcon, InfoIcon } from './icons';
import { AlertDescription, Alert as UiAlert } from './shadcn/alert';

interface AlertProps {
  tone: 'error' | 'info';
  children: ReactNode;
}

/** Errors are announced immediately (role=alert), info messages politely (role=status). */
export function Alert({ tone, children }: AlertProps) {
  const Icon = tone === 'error' ? CircleAlertIcon : InfoIcon;
  return (
    <UiAlert
      role={tone === 'error' ? 'alert' : 'status'}
      variant={tone === 'error' ? 'destructive' : 'info'}
    >
      <Icon aria-hidden="true" />
      <AlertDescription>{children}</AlertDescription>
    </UiAlert>
  );
}
