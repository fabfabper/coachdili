import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type Appointment = components['schemas']['AppointmentDto'];

const appointment: Appointment = {
  id: 'appointment-1',
  clientId: 'client-1',
  clientName: 'Anna Muster',
  clientPackageId: null,
  packageName: null,
  start: '2026-12-01T09:00:00Z',
  end: '2026-12-01T10:00:00Z',
  status: 'Scheduled',
  holdExpiresAt: null,
  bookedBy: 'Trainer',
  location: null,
  cancelledAt: null,
  cancelledBy: null,
  cancellationReason: null,
  version: 3,
};

describe('Appointments to review', () => {
  it('marks a past appointment as no-show and refreshes the list', async () => {
    let items = [appointment];
    let body: unknown;
    server.use(
      http.get('/api/trainer/appointments/to-review', () =>
        HttpResponse.json({ items, page: 1, pageSize: 25, totalCount: items.length }),
      ),
      http.post('/api/trainer/appointments/:id/no-show', async ({ request }) => {
        body = await request.json();
        items = [];
        return new HttpResponse(null, { status: 204 });
      }),
    );
    signInAs('Trainer');
    const { user } = renderApp('/trainer/appointments/to-review');

    const list = await screen.findByRole('list', { name: 'Zu prüfende Termine' });
    expect(within(list).getByRole('listitem')).toHaveTextContent('01.12.2026, 10:00');
    await user.click(
      within(list).getByRole('button', {
        name: 'Nicht erschienen: Anna Muster, 01.12.2026, 10:00',
      }),
    );

    expect(
      await screen.findByText('Der Termin wurde als nicht erschienen markiert.'),
    ).toBeInTheDocument();
    expect(body).toEqual({ version: 3 });
    expect(
      await screen.findByText('Alles erledigt – keine Termine zu prüfen.'),
    ).toBeInTheDocument();
  });
});
