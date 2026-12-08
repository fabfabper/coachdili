export { ClientPackagesSection } from './ClientPackagesSection';
export { ProductSummary } from './ProductSummary';
export { clientPackageKeys, useClientPackages } from './api';
export type { ClientPackage } from './api';

/** Lazy route modules (app/router.tsx loads pages only through this public API). */
export const packagesPages = {
  list: () => import('./ProductsPage'),
  create: () => import('./ProductCreatePage'),
  edit: () => import('./ProductEditPage'),
};
