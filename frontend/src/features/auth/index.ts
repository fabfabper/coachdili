export { RequireRole } from './RequireRole';
export { LogoutButton } from './LogoutButton';
export { clearSession, invalidateCurrentUser, useCurrentUser } from './api';
export type { CurrentUser } from './api';
export type { Role } from './roles';

/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const authPages = {
  login: () => import('./LoginPage'),
  forgotPassword: () => import('./ForgotPasswordPage'),
  resetPassword: () => import('./ResetPasswordPage'),
  invitation: () => import('./InvitationPage'),
};
