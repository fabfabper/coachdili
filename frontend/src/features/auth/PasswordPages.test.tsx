import { screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

function problem(status: number, code: string, errors?: Record<string, string[]>) {
  return HttpResponse.json({ status, code, errors }, { status });
}

describe('ForgotPasswordPage', () => {
  it('requests the link in the current language and confirms without revealing the account', async () => {
    let body: unknown;
    server.use(
      http.post('/api/auth/password/forgot', async ({ request }) => {
        body = await request.json();
        return new HttpResponse(null, { status: 202 });
      }),
    );
    const { user } = renderApp('/forgot-password');

    await user.type(await screen.findByLabelText('E-Mail-Adresse'), 'anna@test.local');
    await user.click(screen.getByRole('button', { name: 'Link senden' }));

    expect(await screen.findByRole('status')).toHaveTextContent('Falls ein Konto');
    expect(body).toEqual({ email: 'anna@test.local', language: 'de' });
  });

  it('is reachable from the login page', async () => {
    const { user } = renderApp('/login');

    await user.click(await screen.findByRole('link', { name: 'Passwort vergessen?' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Passwort vergessen' }),
    ).toBeInTheDocument();
  });
});

describe('ResetPasswordPage', () => {
  const resetUrl = '/reset-password?email=anna%40test.local&token=abc-123&lang=de';

  async function submit(
    user: ReturnType<typeof renderApp>['user'],
    password: string,
    confirm = password,
  ) {
    await user.type(await screen.findByLabelText('Neues Passwort'), password);
    await user.type(screen.getByLabelText('Neues Passwort bestätigen'), confirm);
    await user.click(screen.getByRole('button', { name: 'Passwort speichern' }));
  }

  it('sets the new password with email and token from the link', async () => {
    let body: unknown;
    server.use(
      http.post('/api/auth/password/reset', async ({ request }) => {
        body = await request.json();
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp(resetUrl);

    await submit(user, 'a brand new passphrase');

    expect(await screen.findByRole('status')).toHaveTextContent('Dein Passwort wurde geändert.');
    expect(screen.getByRole('link', { name: 'Zurück zur Anmeldung' })).toBeInTheDocument();
    expect(body).toEqual({
      email: 'anna@test.local',
      token: 'abc-123',
      newPassword: 'a brand new passphrase',
    });
  });

  it('checks length and confirmation before calling the API', async () => {
    const { user } = renderApp(resetUrl);

    await submit(user, 'short', 'different');

    expect(
      await screen.findByText('Das Passwort muss mindestens 10 Zeichen lang sein.'),
    ).toBeInTheDocument();
    expect(screen.getByText('Die Passwörter stimmen nicht überein.')).toBeInTheDocument();
  });

  it('shows the server password error at the field', async () => {
    server.use(
      http.post('/api/auth/password/reset', () =>
        problem(400, 'Common.ValidationFailed', { newPassword: ['Auth.PasswordInvalid'] }),
      ),
    );
    const { user } = renderApp(resetUrl);

    await submit(user, 'a brand new passphrase');

    expect(
      await screen.findByText(
        'Dieses Passwort kann nicht verwendet werden. Bitte wähle ein anderes.',
      ),
    ).toBeInTheDocument();
  });

  it('offers a new link when the token is rejected', async () => {
    server.use(
      http.post('/api/auth/password/reset', () =>
        problem(400, 'Common.ValidationFailed', { token: ['Auth.InvalidToken'] }),
      ),
    );
    const { user } = renderApp(resetUrl);

    await submit(user, 'a brand new passphrase');

    expect(await screen.findByRole('alert')).toHaveTextContent('ungültig oder abgelaufen');
    expect(screen.getByRole('link', { name: 'Neuen Link anfordern' })).toBeInTheDocument();
  });

  it('explains an incomplete link', async () => {
    renderApp('/reset-password?email=anna%40test.local');

    expect(await screen.findByRole('alert')).toHaveTextContent('ungültig oder abgelaufen');
  });
});
