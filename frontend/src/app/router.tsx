import type { ComponentType } from 'react';
import type { RouteObject } from 'react-router';
import { InitialLoadingFallback } from './InitialLoadingFallback';
import { ClientLayout } from './layouts/ClientLayout';
import { PublicLayout } from './layouts/PublicLayout';
import { TrainerLayout } from './layouts/TrainerLayout';
import { RouteErrorBoundary } from './RouteErrorBoundary';
import { routePaths } from './routePaths';

/** Lazy route module: the page is code-split and loaded on first navigation. */
function page(load: () => Promise<{ default: ComponentType }>) {
  return async () => ({ Component: (await load()).default });
}

export const routes: RouteObject[] = [
  {
    ErrorBoundary: RouteErrorBoundary,
    HydrateFallback: InitialLoadingFallback,
    children: [
      {
        Component: TrainerLayout,
        children: [
          { path: routePaths.trainerHome, lazy: page(() => import('./pages/TrainerHomePage')) },
        ],
      },
      {
        Component: ClientLayout,
        children: [
          { path: routePaths.clientHome, lazy: page(() => import('./pages/ClientHomePage')) },
        ],
      },
      {
        Component: PublicLayout,
        children: [
          { index: true, lazy: page(() => import('./pages/HomePage')) },
          { path: '*', lazy: page(() => import('./pages/NotFoundPage')) },
        ],
      },
    ],
  },
];
