import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type ClientDetails = components['schemas']['ClientDetailsDto'];
type CreateRequest = components['schemas']['CreateClientRequest'];
type UpdateRequest = components['schemas']['UpdateClientRequest'];

const annaId = '0193a6c4-0000-7000-8000-0000000000a1';

function client(overrides: Partial<ClientDetails> = {}): ClientDetails {
  return {
    id: annaId,
    firstName: 'Anna',
    lastName: 'Muster',
    email: 'anna@example.com',
    phone: '+41 79 123 45 67',
    dateOfBirth: '1990-05-17',
    preferredLanguage: 'de',
    trainerNotes: 'Knie links',
    status: 'Active',
    invitationStatus: 'NotInvited',
    invitedAt: null,
    createdAt: '2026-12-01T10:00:00Z',
    outstandingAmount: { amount: 0, currency: 'CHF' },
    ...overrides,
  };
}

function listItem(details: ClientDetails) {
  const { id, firstName, lastName, email, phone, status, invitationStatus } = details;
  return { id, firstName, lastName, email, phone, status, invitationStatus };
}

function problem(status: number, code: string, errors?: Record<string, string[]>) {
  return HttpResponse.json({ status, code, errors }, { status });
}

/** A tiny in-memory clients API. Records list queries and command requests. */
function mockClientsApi(initial: ClientDetails[] = [client()], totalCount?: number) {
  const store = new Map(initial.map((c) => [c.id, c]));
  const listQueries: URLSearchParams[] = [];
  const commands: { method: string; path: string; body?: unknown }[] = [];
  const stored = (id: string) => {
    const found = store.get(id);
    if (!found) throw new Error(`Unknown client ${id}`);
    return found;
  };
  server.use(
    // The detail page also shows packages and payments (covered by ClientDetailMoney.test.tsx).
    http.get('/api/trainer/clients/:id/packages', () => HttpResponse.json([])),
    http.get('/api/trainer/clients/:id/payments', () =>
      HttpResponse.json({ items: [], page: 1, pageSize: 10, totalCount: 0 }),
    ),
    http.get('/api/trainer/clients', ({ request }) => {
      const query = new URL(request.url).searchParams;
      listQueries.push(query);
      const items = [...store.values()].map(listItem);
      return HttpResponse.json({
        items,
        page: Number(query.get('page') ?? 1),
        pageSize: 25,
        totalCount: totalCount ?? items.length,
      });
    }),
    http.get('/api/trainer/clients/:id', ({ params }) => {
      const found = store.get(params.id as string);
      return found ? HttpResponse.json(found) : problem(404, 'Clients.NotFound');
    }),
    http.post('/api/trainer/clients', async ({ request }) => {
      const body = (await request.json()) as CreateRequest;
      commands.push({ method: 'POST', path: '/api/trainer/clients', body });
      const id = '0193a6c4-0000-7000-8000-0000000000b2';
      store.set(id, client({ ...body, id, preferredLanguage: body.preferredLanguage ?? 'de' }));
      return HttpResponse.json({ id }, { status: 201 });
    }),
    http.put('/api/trainer/clients/:id', async ({ request, params }) => {
      const body = (await request.json()) as UpdateRequest;
      const id = params.id as string;
      commands.push({ method: 'PUT', path: `/api/trainer/clients/${id}`, body });
      store.set(id, { ...stored(id), ...body });
      return new HttpResponse(null, { status: 204 });
    }),
    http.post('/api/trainer/clients/:id/:action', ({ params }) => {
      const id = params.id as string;
      const action = params.action as string;
      commands.push({ method: 'POST', path: `/api/trainer/clients/${id}/${action}` });
      const current = stored(id);
      const changes: Partial<ClientDetails> =
        action === 'archive'
          ? { status: 'Archived' }
          : action === 'reactivate'
            ? { status: 'Active' }
            : { invitationStatus: 'Pending', invitedAt: '2026-12-04T09:30:00Z' };
      store.set(id, { ...current, ...changes });
      return new HttpResponse(null, { status: 204 });
    }),
  );
  return { listQueries, commands };
}

describe('Clients list', () => {
  it('is linked in the trainer navigation and lists clients with their state', async () => {
    mockClientsApi([client(), client({ id: 'b', firstName: 'Bea', invitationStatus: 'Accepted' })]);
    signInAs('Trainer');
    const { user } = renderApp('/trainer');

    await user.click(await screen.findByRole('link', { name: 'Kunden' }));

    expect(await screen.findByRole('heading', { level: 1, name: 'Kunden' })).toBeInTheDocument();
    expect(await screen.findByText('2 Personen')).toBeInTheDocument();
    const anna = screen.getByRole('link', { name: /Muster, Anna/ });
    expect(within(anna).getByText('Nicht eingeladen')).toBeInTheDocument();
    expect(
      within(screen.getByRole('link', { name: /Muster, Bea/ })).getByText('Konto aktiv'),
    ).toBeInTheDocument();
  });

  it('keeps search, status filter and page in the URL and sends them to the API', async () => {
    const api = mockClientsApi([client()], 60);
    signInAs('Trainer');
    const { user, router } = renderApp('/trainer/clients');
    await screen.findByText('60 Personen');

    await user.type(screen.getByRole('searchbox', { name: 'Kunden suchen' }), 'anna');
    await user.click(screen.getByRole('button', { name: 'Suchen' }));
    await user.selectOptions(screen.getByLabelText('Anzeigen'), 'Archivierte');
    await user.click(await screen.findByRole('button', { name: 'Weiter' }));

    expect(await screen.findByText('Seite 2 von 3')).toBeInTheDocument();
    expect(router.state.location.search).toBe('?search=anna&status=Archived&page=2');
    expect(Object.fromEntries(api.listQueries.at(-1) ?? [])).toEqual({
      search: 'anna',
      status: 'Archived',
      page: '2',
      pageSize: '25',
    });
  });

  it('shows an empty state', async () => {
    mockClientsApi([]);
    signInAs('Trainer');
    renderApp('/trainer/clients');

    expect(await screen.findByText('Noch keine Kunden erfasst.')).toBeInTheDocument();
  });

  it('shows an error with a retry button when loading fails', async () => {
    server.use(http.get('/api/trainer/clients', () => problem(500, 'Common.Unexpected')));
    signInAs('Trainer');
    renderApp('/trainer/clients');

    expect(await screen.findByRole('alert')).toHaveTextContent('unerwarteter Fehler');
    expect(screen.getByRole('button', { name: 'Nochmals versuchen' })).toBeInTheDocument();
  });
});

describe('Create client', () => {
  it('creates the client with the practice default language and opens it', async () => {
    const api = mockClientsApi([]);
    signInAs('Trainer');
    const { user, router } = renderApp('/trainer/clients/new');

    await user.type(await screen.findByLabelText('Vorname'), ' Carla ');
    await user.type(screen.getByLabelText('Nachname'), 'Beispiel');
    await user.type(screen.getByLabelText('E-Mail'), 'carla@example.com');
    expect(screen.getByLabelText('Bevorzugte Sprache')).toHaveValue('de');
    await user.click(screen.getByRole('button', { name: 'Erfassen' }));

    expect(
      await screen.findByText(/Erfasst\. Du kannst die Person jetzt einladen/),
    ).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(
      '/trainer/clients/0193a6c4-0000-7000-8000-0000000000b2',
    );
    expect(api.commands[0]?.body).toEqual({
      firstName: 'Carla',
      lastName: 'Beispiel',
      email: 'carla@example.com',
      phone: null,
      dateOfBirth: null,
      preferredLanguage: 'de',
      trainerNotes: null,
    });
  });

  it('validates the input before sending it', async () => {
    const api = mockClientsApi([]);
    signInAs('Trainer');
    const { user } = renderApp('/trainer/clients/new');

    await user.type(await screen.findByLabelText('E-Mail'), 'not-an-email');
    await user.type(screen.getByLabelText('Telefon'), 'call me');
    await user.click(screen.getByRole('button', { name: 'Erfassen' }));

    expect(await screen.findByLabelText('Vorname')).toHaveAccessibleDescription(
      'Bitte gib einen Vornamen ein.',
    );
    expect(screen.getByLabelText('E-Mail')).toHaveAccessibleDescription(/ungültig/);
    expect(screen.getByLabelText('Telefon')).toHaveAccessibleDescription(/gültige Telefonnummer/);
    expect(api.commands).toHaveLength(0);
  });

  it('shows an email conflict at the email field', async () => {
    mockClientsApi([]);
    server.use(http.post('/api/trainer/clients', () => problem(409, 'Clients.EmailAlreadyInUse')));
    signInAs('Trainer');
    const { user } = renderApp('/trainer/clients/new');

    await user.type(await screen.findByLabelText('Vorname'), 'Anna');
    await user.type(screen.getByLabelText('Nachname'), 'Muster');
    await user.type(screen.getByLabelText('E-Mail'), 'anna@example.com');
    await user.click(screen.getByRole('button', { name: 'Erfassen' }));

    expect(
      await screen.findByText(/wird bereits von einer anderen Person verwendet/),
    ).toBeInTheDocument();
    expect(screen.getByLabelText('E-Mail')).toHaveFocus();
  });

  it('shows server validation errors at the fields', async () => {
    mockClientsApi([]);
    server.use(
      http.post('/api/trainer/clients', () =>
        problem(400, 'Common.ValidationFailed', { dateOfBirth: ['Clients.DateOfBirthInvalid'] }),
      ),
    );
    signInAs('Trainer');
    const { user } = renderApp('/trainer/clients/new');

    await user.type(await screen.findByLabelText('Vorname'), 'Anna');
    await user.type(screen.getByLabelText('Nachname'), 'Muster');
    await user.type(screen.getByLabelText('E-Mail'), 'anna@example.com');
    await user.click(screen.getByRole('button', { name: 'Erfassen' }));

    expect(await screen.findByLabelText(/Geburtsdatum/)).toHaveAccessibleDescription(
      /gültiges Geburtsdatum/,
    );
  });
});

describe('Client detail', () => {
  it('shows contact data and notes', async () => {
    mockClientsApi();
    signInAs('Trainer');
    renderApp(`/trainer/clients/${annaId}`);

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Anna Muster' }),
    ).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'anna@example.com' })).toHaveAttribute(
      'href',
      'mailto:anna@example.com',
    );
    expect(screen.getByRole('link', { name: '+41 79 123 45 67' })).toHaveAttribute(
      'href',
      'tel:+41791234567',
    );
    expect(screen.getByText('17.05.1990')).toBeInTheDocument();
    expect(screen.getByText('Knie links')).toBeInTheDocument();
  });

  it('invites the client and then offers to resend the invitation', async () => {
    const api = mockClientsApi();
    signInAs('Trainer');
    const { user } = renderApp(`/trainer/clients/${annaId}`);

    await user.click(await screen.findByRole('button', { name: 'Einladen' }));

    expect(await screen.findByText('Einladung an anna@example.com gesendet.')).toBeInTheDocument();
    expect(api.commands).toEqual([
      { method: 'POST', path: `/api/trainer/clients/${annaId}/invite` },
    ]);
    expect(
      await screen.findByRole('button', { name: 'Einladung erneut senden' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Eingeladen am 04\.12\.2026, 10:30/)).toBeInTheDocument();
  });

  it('offers no invitation once the account is active', async () => {
    mockClientsApi([client({ invitationStatus: 'Accepted' })]);
    signInAs('Trainer');
    renderApp(`/trainer/clients/${annaId}`);

    expect(await screen.findByText(/hat ihr Konto aktiviert/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Einlad/ })).not.toBeInTheDocument();
  });

  it('shows an invitation error from the API', async () => {
    mockClientsApi();
    server.use(
      http.post('/api/trainer/clients/:id/invite', () =>
        problem(409, 'Clients.EmailUsedByAnotherAccount'),
      ),
    );
    signInAs('Trainer');
    const { user } = renderApp(`/trainer/clients/${annaId}`);

    await user.click(await screen.findByRole('button', { name: 'Einladen' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'gehört bereits zu einem anderen Benutzerkonto',
    );
  });

  it('archives only after confirmation and can reactivate', async () => {
    const api = mockClientsApi();
    signInAs('Trainer');
    const { user } = renderApp(`/trainer/clients/${annaId}`);

    await user.click(await screen.findByRole('button', { name: 'Archivieren' }));
    await user.click(screen.getByRole('button', { name: 'Abbrechen' }));
    expect(api.commands).toHaveLength(0);

    await user.click(screen.getByRole('button', { name: 'Archivieren' }));
    await user.click(screen.getByRole('button', { name: 'Ja, archivieren' }));

    expect(await screen.findByText('Archiviert. Die Anmeldung ist gesperrt.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Einladen' })).not.toBeInTheDocument();
    await user.click(await screen.findByRole('button', { name: 'Reaktivieren' }));

    expect(await screen.findByText('Reaktiviert.')).toBeInTheDocument();
    expect(api.commands.map((c) => c.path)).toEqual([
      `/api/trainer/clients/${annaId}/archive`,
      `/api/trainer/clients/${annaId}/reactivate`,
    ]);
  });

  it('shows not found for an unknown client', async () => {
    mockClientsApi([]);
    signInAs('Trainer');
    renderApp(`/trainer/clients/${annaId}`);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Diese Person wurde nicht gefunden.',
    );
  });
});

describe('Edit client', () => {
  it('starts from the stored values and saves all fields', async () => {
    const api = mockClientsApi();
    signInAs('Trainer');
    const { user, router } = renderApp(`/trainer/clients/${annaId}/edit`);

    const phone = await screen.findByLabelText('Telefon');
    expect(screen.getByLabelText('Vorname')).toHaveValue('Anna');
    expect(screen.getByLabelText(/Geburtsdatum/)).toHaveValue('1990-05-17');
    await user.clear(phone);
    await user.selectOptions(screen.getByLabelText('Bevorzugte Sprache'), 'Englisch');
    await user.clear(screen.getByLabelText(/Notizen/));
    await user.click(screen.getByRole('button', { name: 'Speichern' }));

    expect(await screen.findByText('Gespeichert.')).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/trainer/clients/${annaId}`);
    expect(api.commands[0]?.body).toEqual({
      firstName: 'Anna',
      lastName: 'Muster',
      email: 'anna@example.com',
      phone: null,
      dateOfBirth: '1990-05-17',
      preferredLanguage: 'en',
      trainerNotes: null,
    });
  });
});
