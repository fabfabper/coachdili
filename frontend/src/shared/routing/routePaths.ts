/** All URL paths of the app. Use these instead of string literals (also from features). */
export const routePaths = {
  home: '/',
  login: '/login',
  forgotPassword: '/forgot-password',
  /** Linked from the reset email (backend `PasswordResetEmailTemplate`): `?email=…&token=…&lang=…`. */
  resetPassword: '/reset-password',
  trainerHome: '/trainer',
  trainerSettings: '/trainer/settings',
  clientHome: '/client',
} as const;
