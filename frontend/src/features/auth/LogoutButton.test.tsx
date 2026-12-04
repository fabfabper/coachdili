import { screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

describe('LogoutButton', () => {
  it.each([
    ['succeeds', 204],
    ['fails', 500],
  ])('ends on the login page without returnUrl when the request %s', async (_, status) => {
    signInAs('Trainer');
    let calls = 0;
    server.use(
      http.post('/api/auth/logout', () => {
        calls++;
        return new HttpResponse(null, { status });
      }),
    );
    const { user, router } = renderApp('/trainer');

    await user.click(await screen.findByRole('button', { name: 'Abmelden' }));

    await waitFor(() => {
      expect(router.state.location.pathname).toBe('/login');
    });
    expect(router.state.location.search).toBe('');
    expect(await screen.findByRole('heading', { level: 1, name: 'Anmelden' })).toBeInTheDocument();
    expect(calls).toBe(1);
  });
});
