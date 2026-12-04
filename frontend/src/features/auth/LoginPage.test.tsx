import { screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { XSRF_HEADER_NAME } from '@/shared/api/client';
import { signInAs, testUser } from '@/test/auth';
import { TEST_XSRF_TOKEN } from '@/test/handlers';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

function problem(status: number, code: string, errors?: Record<string, string[]>) {
  return HttpResponse.json({ status, code, errors }, { status });
}

/** The API signs the user in on a successful login; `/me` reflects it afterwards. */
function acceptLogin(role: 'Trainer' | 'Client') {
  const requests: { body: unknown; xsrf: string | null }[] = [];
  let signedIn = false;
  server.use(
    http.post('/api/auth/login', async ({ request }) => {
      requests.push({ body: await request.json(), xsrf: request.headers.get(XSRF_HEADER_NAME) });
      signedIn = true;
      return new HttpResponse(null, { status: 204 });
    }),
    http.get('/api/auth/me', () =>
      signedIn ? HttpResponse.json(testUser(role)) : problem(401, 'Auth.NotAuthenticated'),
    ),
  );
  return requests;
}

async function fillAndSubmit(
  user: ReturnType<typeof renderApp>['user'],
  email = 'anna@test.local',
  password = 'correct horse battery',
) {
  await user.type(await screen.findByLabelText('E-Mail-Adresse'), email);
  await user.type(screen.getByLabelText('Passwort'), password);
  await user.click(screen.getByRole('button', { name: 'Anmelden' }));
}

describe('LoginPage', () => {
  it('signs in with the XSRF token and returns to the requested page', async () => {
    const requests = acceptLogin('Trainer');
    const { user, router } = renderApp('/login?returnUrl=%2Ftrainer%3Ftab%3D1');

    await user.click(await screen.findByLabelText('Angemeldet bleiben'));
    await fillAndSubmit(user);

    await waitFor(() => {
      expect(router.state.location.pathname + router.state.location.search).toBe('/trainer?tab=1');
    });
    expect(requests).toEqual([
      {
        body: { email: 'anna@test.local', password: 'correct horse battery', rememberMe: true },
        xsrf: TEST_XSRF_TOKEN,
      },
    ]);
  });

  it.each([
    ['without returnUrl', '/login'],
    ['with a returnUrl to another site', '/login?returnUrl=%2F%2Fevil.example'],
  ])('goes to the home of the user role %s', async (_, route) => {
    acceptLogin('Client');
    const { user, router } = renderApp(route);

    await fillAndSubmit(user);

    await waitFor(() => {
      expect(router.state.location.pathname).toBe('/client');
    });
  });

  it.each([
    [401, 'Auth.InvalidCredentials', 'E-Mail-Adresse oder Passwort ist falsch.'],
    [423, 'Auth.LockedOut', 'Zu viele fehlgeschlagene Anmeldeversuche.'],
    [429, 'Common.RateLimited', 'Zu viele Anfragen.'],
  ])('shows the message for a %i response', async (status, code, message) => {
    server.use(http.post('/api/auth/login', () => problem(status, code)));
    const { user, router } = renderApp('/login');

    await fillAndSubmit(user);

    expect(await screen.findByRole('alert')).toHaveTextContent(message);
    expect(router.state.location.pathname).toBe('/login');
  });

  it('validates required fields before calling the API', async () => {
    let called = false;
    server.use(
      http.post('/api/auth/login', () => {
        called = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp('/login');

    await user.click(await screen.findByRole('button', { name: 'Anmelden' }));

    expect(await screen.findByText('Bitte gib eine E-Mail-Adresse ein.')).toBeInTheDocument();
    expect(screen.getByText('Bitte gib dein Passwort ein.')).toBeInTheDocument();
    expect(screen.getByLabelText('E-Mail-Adresse')).toHaveAttribute('aria-invalid', 'true');
    expect(called).toBe(false);
  });

  it('redirects users who are already signed in', async () => {
    signInAs('Trainer');

    const { router } = renderApp('/login');

    await waitFor(() => {
      expect(router.state.location.pathname).toBe('/trainer');
    });
  });
});
