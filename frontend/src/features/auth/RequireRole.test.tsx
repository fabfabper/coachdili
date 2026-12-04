import { screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

describe('RequireRole', () => {
  it('sends anonymous users to the login page and remembers where they wanted to go', async () => {
    const { router } = renderApp('/trainer?tab=1');

    expect(await screen.findByRole('heading', { level: 1, name: 'Anmelden' })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/login');
    expect(new URLSearchParams(router.state.location.search).get('returnUrl')).toBe(
      '/trainer?tab=1',
    );
  });

  it.each([
    ['Client', '/trainer', '/client'],
    ['Trainer', '/client', '/trainer'],
  ] as const)('sends a %s from %s to their own area', async (role, route, home) => {
    signInAs(role);

    const { router } = renderApp(route);

    await waitFor(() => {
      expect(router.state.location.pathname).toBe(home);
    });
  });

  it('applies the language stored for the user', async () => {
    signInAs('Trainer', { language: 'en' });

    renderApp('/trainer');

    expect(await screen.findByRole('button', { name: 'Sign out' })).toBeInTheDocument();
  });

  it('shows an error with retry when the user cannot be loaded', async () => {
    server.use(http.get('/api/auth/me', () => new HttpResponse(null, { status: 500 })));
    const { user } = renderApp('/trainer');

    expect(await screen.findByRole('alert')).toHaveTextContent('Ein unerwarteter Fehler');
    signInAs('Trainer');
    await user.click(screen.getByRole('button', { name: 'Nochmals versuchen' }));

    expect(await screen.findByRole('heading', { level: 1, name: 'Übersicht' })).toBeInTheDocument();
  });
});
