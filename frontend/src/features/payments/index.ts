export { ClientPaymentsSection } from './ClientPaymentsSection';
export { paymentKeys } from './api';

/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const paymentsPages = {
  orders: () => import('./OrdersPage'),
};
