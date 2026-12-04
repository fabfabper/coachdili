import { QueryClientProvider } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { createBrowserRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { clearSession } from '@/features/auth';
import { publicSettingsQuery } from '@/features/settings';
import { onUnauthorized } from '@/shared/api/client';
import { createQueryClient } from './queryClient';
import { routePaths } from '@/shared/routing/routePaths';
import { routes } from './router';

const router = createBrowserRouter(routes);

export function App() {
  const [queryClient] = useState(() => {
    const client = createQueryClient();
    // Practice name and feature flags are needed on every page: start loading them right away.
    // Errors are handled where the data is used.
    client.query(publicSettingsQuery).catch(() => undefined);
    return client;
  });

  useEffect(
    () =>
      onUnauthorized(() => {
        clearSession(queryClient);
        const { pathname, search } = router.state.location;
        if (pathname !== routePaths.login) {
          void router.navigate(
            `${routePaths.login}?returnUrl=${encodeURIComponent(pathname + search)}`,
          );
        }
      }),
    [queryClient],
  );

  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  );
}
