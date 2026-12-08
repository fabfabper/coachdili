export { publicSettingsQuery, usePublicSettings } from './api';
export type { PublicSettings } from './api';

/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const settingsPages = {
  settings: () => import('./SettingsPage'),
  profile: () => import('./ProfilePage'),
  availability: () => import('./AvailabilityPage'),
};
