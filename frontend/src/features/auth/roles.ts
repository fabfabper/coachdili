import { routePaths } from '@/shared/routing/routePaths';
import type { CurrentUser } from './api';

export type Role = 'Trainer' | 'Client';

export function hasRole(user: CurrentUser, role: Role): boolean {
  return user.roles.includes(role);
}

/** Where a signed-in user starts. */
export function homePathFor(user: CurrentUser): string {
  if (hasRole(user, 'Trainer')) {
    return routePaths.trainerHome;
  }
  if (hasRole(user, 'Client')) {
    return routePaths.clientHome;
  }
  return routePaths.home;
}

/** Only same-origin paths are followed after login (no open redirect via `returnUrl`). */
export function safeReturnUrl(value: string | null): string | undefined {
  if (value === null || !value.startsWith('/') || value.startsWith('//') || value.includes('\\')) {
    return undefined;
  }
  return value;
}
