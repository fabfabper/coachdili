import type { ReactNode } from 'react';
import { Badge as UiBadge } from './shadcn/badge';

interface BadgeProps {
  tone?: 'neutral' | 'success' | 'warning' | 'muted';
  children: ReactNode;
}

/** A short status label, e.g. "Archived". Information is in the text, never only in the colour. */
export function Badge({ tone = 'neutral', children }: BadgeProps) {
  return <UiBadge variant={tone}>{children}</UiBadge>;
}
