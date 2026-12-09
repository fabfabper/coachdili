export { useMyPackages, useShop } from './api';
export type { MyPackage, ShopItem } from './api';

/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const shopPages = {
  shop: () => import('./ShopPage'),
  myPackages: () => import('./MyPackagesPage'),
  checkoutSuccess: () => import('./CheckoutSuccessPage'),
  checkoutCancelled: () => import('./CheckoutCancelledPage'),
};
