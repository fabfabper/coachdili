import type { ComponentType } from 'react';
import type { RouteObject } from 'react-router';
import { appointmentsPages } from '@/features/appointments';
import { authPages, RequireRole } from '@/features/auth';
import { bookingPages } from '@/features/booking';
import { clientsPages } from '@/features/clients';
import { packagesPages } from '@/features/packages';
import { paymentsPages } from '@/features/payments';
import { settingsPages } from '@/features/settings';
import { shopPages } from '@/features/shop';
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
              { path: routePaths.trainerClients, lazy: page(clientsPages.list) },
              { path: routePaths.trainerClientNew, lazy: page(clientsPages.create) },
              { path: routePaths.trainerClient, lazy: page(clientsPages.detail) },
              { path: routePaths.trainerClientEdit, lazy: page(clientsPages.edit) },
              { path: routePaths.trainerProducts, lazy: page(packagesPages.list) },
              { path: routePaths.trainerProductNew, lazy: page(packagesPages.create) },
              { path: routePaths.trainerProductEdit, lazy: page(packagesPages.edit) },
              { path: routePaths.trainerOrders, lazy: page(paymentsPages.orders) },
              { path: routePaths.trainerCalendar, lazy: page(appointmentsPages.calendar) },
              {
                path: routePaths.trainerAppointmentsToReview,
                lazy: page(appointmentsPages.toReview),
              },
              { path: routePaths.trainerAvailability, lazy: page(settingsPages.availability) },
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
              { path: routePaths.clientProfile, lazy: page(settingsPages.profile) },
              { path: routePaths.clientShop, lazy: page(shopPages.shop) },
              { path: routePaths.clientPackages, lazy: page(shopPages.myPackages) },
              { path: routePaths.clientAppointments, lazy: page(appointmentsPages.mine) },
              { path: routePaths.clientBook, lazy: page(bookingPages.book) },
              { path: routePaths.checkoutSuccess, lazy: page(shopPages.checkoutSuccess) },
              { path: routePaths.checkoutCancelled, lazy: page(shopPages.checkoutCancelled) },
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
          { path: routePaths.invitation, lazy: page(authPages.invitation) },
          { path: '*', lazy: page(() => import('./pages/NotFoundPage')) },
        ],
      },
    ],
  },
];
