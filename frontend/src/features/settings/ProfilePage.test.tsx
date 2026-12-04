import { screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { components } from '@/shared/api/schema';
import { i18n } from '@/shared/i18n/i18n';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type Profile = components['schemas']['MyProfileDto'];
type UpdateRequest = components['schemas']['UpdateMyProfileRequest'];

function mockProfileApi(initial: Partial<Profile> = {}) {
  let stored: Profile = {
    firstName: 'Anna',
    lastName: 'Muster',
    email: 'anna@example.com',
    phone: '+41 79 123 45 67',
    preferredLanguage: 'de',
    ...initial,
  };
  const puts: UpdateRequest[] = [];
  server.use(
    http.get('/api/me/profile', () => HttpResponse.json(stored)),
    http.put('/api/me/profile', async ({ request }) => {
      const body = (await request.json()) as UpdateRequest;
      puts.push(body);
      stored = { ...stored, ...body };
      return new HttpResponse(null, { status: 204 });
    }),
  );
  return puts;
}

describe('ProfilePage', () => {
  it('is linked in the client navigation and shows the own data', async () => {
    mockProfileApi();
    signInAs('Client');
    const { user } = renderApp('/client');

    await user.click(await screen.findByRole('link', { name: 'Profil' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Mein Profil' }),
    ).toBeInTheDocument();
    expect(await screen.findByText('Anna Muster')).toBeInTheDocument();
    expect(screen.getByText('anna@example.com')).toBeInTheDocument();
    expect(screen.getByLabelText('Telefon')).toHaveValue('+41 79 123 45 67');
    expect(screen.getByLabelText('Bevorzugte Sprache')).toHaveValue('de');
  });

  it('saves phone and language and switches the UI language', async () => {
    const puts = mockProfileApi();
    signInAs('Client');
    const { user } = renderApp('/client/profile');

    await user.clear(await screen.findByLabelText('Telefon'));
    await user.selectOptions(screen.getByLabelText('Bevorzugte Sprache'), 'en');
    await user.click(screen.getByRole('button', { name: 'Profil speichern' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'My profile' }),
    ).toBeInTheDocument();
    expect(await screen.findByText('Saved.')).toBeInTheDocument();
    expect(puts).toEqual([{ phone: null, preferredLanguage: 'en' }]);
    await i18n.changeLanguage('de');
  });

  it('validates the phone number before saving', async () => {
    const puts = mockProfileApi();
    signInAs('Client');
    const { user } = renderApp('/client/profile');

    await user.clear(await screen.findByLabelText('Telefon'));
    await user.type(screen.getByLabelText('Telefon'), 'call me');
    await user.click(screen.getByRole('button', { name: 'Profil speichern' }));

    expect(await screen.findByLabelText('Telefon')).toHaveAccessibleDescription(
      /gültige Telefonnummer/,
    );
    expect(puts).toHaveLength(0);
  });

  it('shows an error with a retry button when loading fails', async () => {
    server.use(
      http.get('/api/me/profile', () =>
        HttpResponse.json({ status: 404, code: 'Clients.NotFound' }, { status: 404 }),
      ),
    );
    signInAs('Client');
    renderApp('/client/profile');

    expect(await screen.findByRole('alert')).toHaveTextContent('nicht gefunden');
    expect(screen.getByRole('button', { name: 'Nochmals versuchen' })).toBeInTheDocument();
  });
});
