import type { ComponentType } from 'react';
import type { RouteObject } from 'react-router';
import { authPages, RequireRole } from '@/features/auth';
import { settingsPages } from '@/features/settings';
import { InitialLoadingFallback } from './InitialLoadingFallback';
import { ClientLayout } from './layouts/ClientLayout';
import { PublicLayout } from './layouts/PublicLayout';
import { TrainerLayout } from './layouts/TrainerLayout';
import { RouteErrorBoundary } from './RouteErrorBoundary';
import { routePaths } from '@/shared/routing/routePaths';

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
        element: <RequireRole requires="Trainer" />,
        children: [
          {
            Component: TrainerLayout,
            children: [
              {
                path: routePaths.trainerHome,
                lazy: page(() => import('./pages/TrainerHomePage')),
              },
              { path: routePaths.trainerSettings, lazy: page(settingsPages.settings) },
            ],
          },
        ],
      },
      {
        element: <RequireRole requires="Client" />,
        children: [
          {
            Component: ClientLayout,
            children: [
              { path: routePaths.clientHome, lazy: page(() => import('./pages/ClientHomePage')) },
            ],
          },
        ],
      },
      {
        Component: PublicLayout,
        children: [
          { index: true, lazy: page(() => import('./pages/HomePage')) },
          { path: routePaths.login, lazy: page(authPages.login) },
          { path: routePaths.forgotPassword, lazy: page(authPages.forgotPassword) },
          { path: routePaths.resetPassword, lazy: page(authPages.resetPassword) },
          { path: '*', lazy: page(() => import('./pages/NotFoundPage')) },
        ],
      },
    ],
  },
];
