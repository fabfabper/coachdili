export { useClientOptions } from './api';
export type { ClientListItem } from './api';

/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const clientsPages = {
  list: () => import('./ClientsPage'),
  create: () => import('./ClientCreatePage'),
  detail: () => import('./ClientDetailPage'),
  edit: () => import('./ClientEditPage'),
};
