export { publicSettingsQuery, useAvailabilityWindows, usePublicSettings } from './api';
export type { AvailabilityWindow, PublicSettings } from './api';

/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const settingsPages = {
  settings: () => import('./SettingsPage'),
  profile: () => import('./ProfilePage'),
  availability: () => import('./AvailabilityPage'),
};
