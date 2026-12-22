import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type Appointment = components['schemas']['AppointmentDto'];
type ClientPackage = components['schemas']['ClientPackageDto'];

// Wednesday 2026-12-09, 09:00 in Zurich (UTC+1).
const NOW = new Date('2026-12-09T08:00:00Z');

function appointment(overrides: Partial<Appointment> = {}): Appointment {
  return {
    id: 'appointment-1',
    clientId: 'client-1',
    clientName: 'Anna Muster',
    clientPackageId: 'cp-1',
    packageName: '10er-Abo',
    start: '2026-12-09T09:00:00Z',
    end: '2026-12-09T10:00:00Z',
    status: 'Scheduled',
    holdExpiresAt: null,
    bookedBy: 'Trainer',
    location: null,
    cancelledAt: null,
    cancelledBy: null,
    cancellationReason: null,
    version: 7,
    ...overrides,
  };
}

function clientPackage(overrides: Partial<ClientPackage> = {}): ClientPackage {
  return {
    id: 'cp-1',
    clientId: 'client-1',
    packageId: 'product-1',
    kind: 'Package',
    name: '10er-Abo',
    sessionCount: 10,
    sessionDurationMinutes: 60,
    price: { amount: 1200, currency: 'CHF' },
    paidAmount: { amount: 1200, currency: 'CHF' },
    outstandingAmount: { amount: 0, currency: 'CHF' },
    source: 'TrainerSale',
    soldAt: '2026-11-01T09:00:00Z',
    validFrom: '2026-11-01',
    validUntil: '2027-05-01',
    usedCredits: 2,
    remainingCredits: 8,
    status: 'Active',
    cancelledAt: null,
    version: 1,
    ...overrides,
  };
}

function mockCalendarApi(
  items: Appointment[],
  toReviewCount = 0,
  windows: { start: string; end: string }[] = [],
) {
  const queries: Record<string, string>[] = [];
  server.use(
    http.get('/api/trainer/availability/windows', () => HttpResponse.json(windows)),
    http.get('/api/trainer/appointments', ({ request }) => {
      queries.push(Object.fromEntries(new URL(request.url).searchParams));
      return HttpResponse.json(items);
    }),
    http.get('/api/trainer/appointments/to-review', () =>
      HttpResponse.json({ items: [], page: 1, pageSize: 25, totalCount: toReviewCount }),
    ),
  );
  return { queries };
}

function mockSlots(starts: string[]) {
  const queries: Record<string, string>[] = [];
  server.use(
    http.get('/api/trainer/slots', ({ request }) => {
      queries.push(Object.fromEntries(new URL(request.url).searchParams));
      return HttpResponse.json(
        starts.map((start) => ({
          start,
          end: new Date(Date.parse(start) + 3_600_000).toISOString(),
        })),
      );
    }),
  );
  return { queries };
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(NOW);
  signInAs('Trainer');
});

afterEach(() => {
  vi.useRealTimers();
});

describe('Trainer calendar', () => {
  it('is linked in the navigation and lists the current week per day with payment holds', async () => {
    const api = mockCalendarApi(
      [
        appointment(),
        appointment({
          id: 'appointment-2',
          clientName: 'Bea Beispiel',
          clientPackageId: null,
          packageName: null,
          start: '2026-12-11T15:00:00Z',
          end: '2026-12-11T16:00:00Z',
          status: 'PendingPayment',
          holdExpiresAt: '2026-12-09T08:30:00Z',
          bookedBy: 'Client',
        }),
      ],
      2,
    );
    const { user } = renderApp('/trainer');

    await user.click(await screen.findByRole('link', { name: 'Kalender' }));

    const wednesday = await screen.findByRole('region', { name: 'Mittwoch, 9. Dezember 2026' });
    expect(api.queries.at(-1)).toEqual({ from: '2026-12-07', to: '2026-12-13' });
    expect(
      screen.getByRole('heading', { level: 2, name: '07.12.2026 – 13.12.2026' }),
    ).toBeVisible();
    expect(within(wednesday).getByText('Heute')).toBeInTheDocument();
    expect(within(wednesday).getByRole('button')).toHaveTextContent(
      '10:00 – 11:00Anna Muster10er-AboGeplant',
    );
    const friday = screen.getByRole('region', { name: 'Freitag, 11. Dezember 2026' });
    expect(within(friday).getByRole('button')).toHaveTextContent(
      '16:00 – 17:00Bea BeispielOhne PaketZahlung ausstehendReserviert bis 09:30',
    );
    expect(screen.getByText('1 Termin wartet auf die Zahlung.')).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Montag, 7. Dezember 2026' })).getByText(
        'Keine Termine.',
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Zu prüfen (2)' })).toHaveAttribute(
      'href',
      '/trainer/appointments/to-review',
    );
  });

  it('shows the available times per day in the list and as a tinted grid background', async () => {
    mockCalendarApi([appointment()], 0, [
      { start: '2026-12-09T07:00:00Z', end: '2026-12-09T11:00:00Z' },
      { start: '2026-12-09T13:00:00Z', end: '2026-12-09T17:00:00Z' },
    ]);
    const { user } = renderApp('/trainer/calendar?layout=list');

    const wednesday = await screen.findByRole('region', { name: 'Mittwoch, 9. Dezember 2026' });
    expect(
      await within(wednesday).findByText('Verfügbar: 08:00–12:00, 14:00–18:00'),
    ).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Montag, 7. Dezember 2026' })).queryByText(
        /Verfügbar/,
      ),
    ).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Zeitraster' }));
    const grid = await screen.findByRole('group', { name: 'Zeitraster' });
    expect(within(grid).getByText('Verfügbare Zeiten')).toBeInTheDocument();
    expect(grid.querySelectorAll('[data-available]')).toHaveLength(2);
  });

  it('moves between weeks and switches to the day view through the URL', async () => {
    const api = mockCalendarApi([]);
    const { user, router } = renderApp('/trainer/calendar');
    await screen.findByRole('region', { name: 'Montag, 7. Dezember 2026' });

    await user.click(screen.getByRole('button', { name: 'Nächste Woche' }));
    expect(router.state.location.search).toBe('?date=2026-12-16');
    await screen.findByRole('region', { name: 'Montag, 14. Dezember 2026' });

    await user.click(screen.getByRole('button', { name: 'Tag' }));
    expect(router.state.location.search).toBe('?view=day&date=2026-12-16');
    expect(
      await screen.findByRole('heading', { level: 2, name: 'Mittwoch, 16. Dezember 2026' }),
    ).toBeVisible();
    expect(api.queries.at(-1)).toEqual({ from: '2026-12-16', to: '2026-12-16' });

    await user.click(screen.getByRole('button', { name: 'Heute' }));
    expect(router.state.location.search).toBe('?view=day');
  });

  it('shows the time grid and creates an appointment from a free cell', async () => {
    mockCalendarApi([appointment()]);
    server.use(
      http.get('/api/trainer/clients', () =>
        HttpResponse.json({ items: [], page: 1, pageSize: 100, totalCount: 0 }),
      ),
    );
    const { user } = renderApp('/trainer/calendar?layout=grid');

    const grid = await screen.findByRole('group', { name: 'Zeitraster' });
    const wednesday = within(grid).getByRole('group', { name: 'Mittwoch, 9. Dezember 2026' });
    await user.click(within(wednesday).getByRole('button', { name: /^10:00–11:00Anna Muster/ }));
    expect(screen.getByRole('dialog', { name: 'Termin' })).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Schliessen' }));

    await user.click(
      within(grid).getByRole('button', {
        name: 'Neuer Termin am Donnerstag, 10. Dezember 2026 um 14:30',
      }),
    );
    const dialog = screen.getByRole('dialog', { name: 'Neuer Termin' });
    expect(within(dialog).getByLabelText('Datum')).toHaveValue('2026-12-10');
    expect(within(dialog).getByLabelText('Uhrzeit')).toHaveValue('14:30');
  });

  it('jumps to a date picked in the month calendar', async () => {
    mockCalendarApi([]);
    const { user, router } = renderApp('/trainer/calendar');

    await user.click(await screen.findByRole('button', { name: 'Gehe zu Datum 09.12.2026' }));
    const dialog = screen.getByRole('dialog', { name: 'Gehe zu Datum' });
    await user.click(within(dialog).getByRole('button', { name: /18\. Dezember 2026/ }));

    expect(router.state.location.search).toBe('?date=2026-12-18');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('marks a started appointment as completed from the dialog', async () => {
    mockCalendarApi([appointment({ start: '2026-12-08T09:00:00Z', end: '2026-12-08T10:00:00Z' })]);
    let body: unknown;
    server.use(
      http.post('/api/trainer/appointments/:id/complete', async ({ request, params }) => {
        expect(params.id).toBe('appointment-1');
        body = await request.json();
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp('/trainer/calendar');

    await user.click(await screen.findByRole('button', { name: /Anna Muster/ }));
    const dialog = screen.getByRole('dialog', { name: 'Termin' });
    expect(within(dialog).getByRole('link', { name: 'Anna Muster' })).toHaveAttribute(
      'href',
      '/trainer/clients/client-1',
    );
    await user.click(within(dialog).getByRole('button', { name: 'Erledigt' }));

    expect(await screen.findByText('Der Termin wurde als erledigt markiert.')).toBeInTheDocument();
    expect(body).toEqual({ version: 7 });
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('cancels late with a reason, and offers no completion before the start', async () => {
    mockCalendarApi([appointment()]);
    let body: unknown;
    server.use(
      http.post('/api/trainer/appointments/:id/late-cancel', async ({ request }) => {
        body = await request.json();
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp('/trainer/calendar');

    await user.click(await screen.findByRole('button', { name: /Anna Muster/ }));
    const dialog = screen.getByRole('dialog', { name: 'Termin' });
    expect(within(dialog).queryByRole('button', { name: 'Erledigt' })).not.toBeInTheDocument();
    await user.click(within(dialog).getByRole('button', { name: 'Absagen' }));
    await user.type(within(dialog).getByLabelText('Grund'), 'Krank');
    await user.click(
      within(dialog).getByRole('button', { name: 'Kurzfristig absagen (Guthaben verbraucht)' }),
    );

    expect(await screen.findByText(/kurzfristig abgesagt/)).toBeInTheDocument();
    expect(body).toEqual({ reason: 'Krank', version: 7 });
  });

  it('reschedules to a free slot', async () => {
    mockCalendarApi([appointment()]);
    const slots = mockSlots(['2026-12-10T13:00:00Z', '2026-12-10T14:00:00Z']);
    let body: unknown;
    server.use(
      http.post('/api/trainer/appointments/:id/reschedule', async ({ request }) => {
        body = await request.json();
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp('/trainer/calendar');

    await user.click(await screen.findByRole('button', { name: /Anna Muster/ }));
    const dialog = screen.getByRole('dialog', { name: 'Termin' });
    await user.click(within(dialog).getByRole('button', { name: 'Verschieben' }));
    expect(within(dialog).getByLabelText('Uhrzeit')).toHaveValue('10:00');
    const date = within(dialog).getByLabelText('Datum');
    await user.clear(date);
    await user.type(date, '2026-12-10');
    await user.click(await within(dialog).findByRole('button', { name: '15:00' }));
    expect(slots.queries.at(-1)).toEqual({
      from: '2026-12-10',
      to: '2026-12-10',
      durationMinutes: '60',
    });
    await user.click(within(dialog).getByRole('button', { name: 'Verschieben' }));

    expect(await screen.findByText('Der Termin wurde verschoben.')).toBeInTheDocument();
    expect(body).toEqual({
      start: '2026-12-10T14:00:00.000Z',
      version: 7,
      allowRuleOverride: false,
    });
  });

  it('creates an appointment and lets the trainer override a buffer conflict', async () => {
    mockCalendarApi([]);
    mockSlots(['2026-12-10T08:00:00Z']);
    server.use(
      http.get('/api/trainer/clients', () =>
        HttpResponse.json({
          items: [
            {
              id: 'client-1',
              firstName: 'Anna',
              lastName: 'Muster',
              email: 'anna@test.local',
              phone: null,
              status: 'Active',
              invitationStatus: 'Accepted',
            },
          ],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        }),
      ),
      http.get('/api/trainer/clients/:clientId/packages', () =>
        HttpResponse.json([
          clientPackage(),
          clientPackage({ id: 'cp-2', status: 'Exhausted', remainingCredits: 0 }),
        ]),
      ),
    );
    const bodies: unknown[] = [];
    server.use(
      http.post('/api/trainer/appointments', async ({ request }) => {
        bodies.push(await request.json());
        return bodies.length === 1
          ? HttpResponse.json({ code: 'Appointments.BufferConflict' }, { status: 409 })
          : HttpResponse.json({ id: 'new-appointment' }, { status: 201 });
      }),
    );
    const { user, router } = renderApp('/trainer/calendar');

    await user.click(await screen.findByRole('button', { name: 'Neuer Termin' }));
    const dialog = screen.getByRole('dialog', { name: 'Neuer Termin' });
    await user.selectOptions(
      within(dialog).getByLabelText('Kundin/Kunde'),
      await within(dialog).findByRole('option', { name: 'Muster, Anna' }),
    );
    const packageSelect = within(dialog).getByLabelText('Paket');
    await user.selectOptions(
      packageSelect,
      await within(dialog).findByRole('option', { name: /^10er-Abo · 8 Termine übrig/ }),
    );
    expect(within(packageSelect).getAllByRole('option')).toHaveLength(3);
    expect(within(dialog).getByText('Dauer: 60 Minuten (aus dem Paket).')).toBeInTheDocument();
    const date = within(dialog).getByLabelText('Datum');
    expect(date).toHaveValue('2026-12-09');
    await user.clear(date);
    await user.type(date, '2026-12-10');
    await user.click(await within(dialog).findByRole('button', { name: '09:00' }));
    await user.click(within(dialog).getByRole('button', { name: 'Termin eintragen' }));

    expect(
      await within(dialog).findByText(
        'Dieser Termin liegt zu nahe an einem anderen Termin (Pufferzeit).',
      ),
    ).toBeInTheDocument();
    await user.click(within(dialog).getByRole('button', { name: 'Trotzdem eintragen' }));

    expect(await screen.findByText('Der Termin wurde erstellt.')).toBeInTheDocument();
    expect(router.state.location.search).toBe('?date=2026-12-10');
    const expected = {
      clientId: 'client-1',
      start: '2026-12-10T08:00:00.000Z',
      durationMinutes: 60,
      clientPackageId: 'cp-1',
      withoutPackage: false,
      location: null,
    };
    expect(bodies).toEqual([
      { ...expected, allowRuleOverride: false },
      { ...expected, allowRuleOverride: true },
    ]);
  });

  it('requires a client and a duration before creating', async () => {
    mockCalendarApi([]);
    server.use(
      http.get('/api/trainer/clients', () =>
        HttpResponse.json({ items: [], page: 1, pageSize: 100, totalCount: 0 }),
      ),
    );
    const { user } = renderApp('/trainer/calendar');

    await user.click(await screen.findByRole('button', { name: 'Neuer Termin' }));
    const dialog = screen.getByRole('dialog', { name: 'Neuer Termin' });
    await user.click(within(dialog).getByRole('button', { name: 'Termin eintragen' }));

    expect(within(dialog).getByLabelText('Kundin/Kunde')).toHaveAccessibleDescription(
      'Dieses Feld ist erforderlich.',
    );
    expect(within(dialog).getByLabelText('Dauer')).toHaveAccessibleDescription(
      'Dieses Feld ist erforderlich.',
    );
  });
});
