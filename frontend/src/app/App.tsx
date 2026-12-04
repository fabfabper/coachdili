import { QueryClientProvider } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { createBrowserRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { clearSession } from '@/features/auth';
import { onUnauthorized } from '@/shared/api/client';
import { createQueryClient } from './queryClient';
import { routePaths } from '@/shared/routing/routePaths';
import { routes } from './router';

const router = createBrowserRouter(routes);

export function App() {
  const [queryClient] = useState(createQueryClient);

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
