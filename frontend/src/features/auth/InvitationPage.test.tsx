import { screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { testUser } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

const userId = '0193a6c4-0000-7000-8000-000000000001';
const link = `/invitation?userId=${userId}&token=abc-token&lang=de`;

function problem(status: number, code: string, errors?: Record<string, string[]>) {
  return HttpResponse.json({ status, code, errors }, { status });
}

/** Accepting signs the client in: afterwards /api/auth/me returns the client. */
function mockAccept(respond?: () => Response) {
  const bodies: unknown[] = [];
  let signedIn = false;
  server.use(
    http.post('/api/auth/invitations/accept', async ({ request }) => {
      bodies.push(await request.json());
      const response = respond?.() ?? new HttpResponse(null, { status: 204 });
      signedIn = response.ok;
      return response;
    }),
    http.get('/api/auth/me', () =>
      signedIn
        ? HttpResponse.json(testUser('Client', { userId, displayName: 'Anna Muster' }))
        : problem(401, 'Auth.NotAuthenticated'),
    ),
    http.get('/api/me/profile', () =>
      HttpResponse.json({
        firstName: 'Anna',
        lastName: 'Muster',
        email: 'a@b.ch',
        phone: null,
        preferredLanguage: 'de',
      }),
    ),
  );
  return bodies;
}

async function choosePassword(
  user: ReturnType<typeof renderApp>['user'],
  password: string,
  confirm = password,
) {
  await user.type(await screen.findByLabelText('Passwort wählen'), password);
  await user.type(screen.getByLabelText('Passwort bestätigen'), confirm);
  await user.click(screen.getByRole('button', { name: 'Konto aktivieren' }));
}

describe('InvitationPage', () => {
  it('sets the password from the link and opens the client area', async () => {
    const bodies = mockAccept();
    const { user, router } = renderApp(link);

    await choosePassword(user, 'correct horse battery');

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Mein Bereich' }),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/client');
    expect(bodies).toEqual([{ userId, token: 'abc-token', password: 'correct horse battery' }]);
  });

  it('checks the password before sending it', async () => {
    const bodies = mockAccept();
    const { user } = renderApp(link);

    await choosePassword(user, 'short', 'other');

    expect(await screen.findByLabelText('Passwort wählen')).toHaveAccessibleDescription(
      /mindestens 10 Zeichen/,
    );
    expect(screen.getByLabelText('Passwort bestätigen')).toHaveAccessibleDescription(
      'Die Passwörter stimmen nicht überein.',
    );
    expect(bodies).toHaveLength(0);
  });

  it('explains an invalid, expired or used link', async () => {
    mockAccept(() => problem(400, 'Common.ValidationFailed', { token: ['Auth.InvalidToken'] }));
    const { user } = renderApp(link);

    await choosePassword(user, 'correct horse battery');

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Bitte deinen Trainer um eine neue Einladung',
    );
    expect(screen.getByRole('link', { name: /Zur Anmeldung/ })).toHaveAttribute('href', '/login');
  });

  it('shows a password rejected by the server at the field', async () => {
    mockAccept(() =>
      problem(400, 'Common.ValidationFailed', { password: ['Auth.PasswordInvalid'] }),
    );
    const { user } = renderApp(link);

    await choosePassword(user, 'correct horse battery');

    expect(await screen.findByLabelText('Passwort wählen')).toHaveAccessibleDescription(
      /kann nicht verwendet werden/,
    );
  });

  it.each(['/invitation', '/invitation?userId=not-a-guid&token=x', `/invitation?userId=${userId}`])(
    'rejects an incomplete link (%s)',
    async (url) => {
      renderApp(url);

      expect(await screen.findByRole('alert')).toHaveTextContent('Einladungslink ist ungültig');
      expect(screen.queryByLabelText('Passwort wählen')).not.toBeInTheDocument();
    },
  );
});
