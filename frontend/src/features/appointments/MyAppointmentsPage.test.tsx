import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type MyAppointment = components['schemas']['MyAppointmentDto'];

// Wednesday 2026-12-09, 09:00 in Zurich (UTC+1).
const NOW = new Date('2026-12-09T08:00:00Z');

function myAppointment(overrides: Partial<MyAppointment> = {}): MyAppointment {
  return {
    id: 'appointment-1',
    start: '2026-12-11T09:00:00Z',
    end: '2026-12-11T10:00:00Z',
    status: 'Scheduled',
    packageName: '10er-Abo',
    location: 'Studio',
    holdExpiresAt: null,
    freeCancellationUntil: '2026-12-10T09:00:00Z',
    cancelledAt: null,
    cancelledBy: null,
    cancellationReason: null,
    ...overrides,
  };
}

function mockMyAppointments(upcoming: MyAppointment[], past: MyAppointment[] = []) {
  const queries: Record<string, string>[] = [];
  server.use(
    http.get('/api/me/appointments', ({ request }) => {
      const query = Object.fromEntries(new URL(request.url).searchParams);
      queries.push(query);
      const items = query.upcoming === 'false' ? past : upcoming;
      return HttpResponse.json({ items, page: 1, pageSize: 10, totalCount: items.length });
    }),
  );
  return { queries };
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(NOW);
  signInAs('Client');
});

afterEach(() => {
  vi.useRealTimers();
});

describe('My appointments', () => {
  it('is linked in the navigation and cancels free of charge before the deadline', async () => {
    mockMyAppointments([
      myAppointment(),
      myAppointment({
        id: 'appointment-2',
        start: '2026-12-16T13:00:00Z',
        end: '2026-12-16T14:30:00Z',
        status: 'PendingPayment',
        packageName: null,
        location: null,
        holdExpiresAt: '2026-12-09T08:30:00Z',
      }),
    ]);
    let body: unknown;
    server.use(
      http.post('/api/me/appointments/:id/cancel', async ({ request, params }) => {
        expect(params.id).toBe('appointment-1');
        body = await request.json();
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp('/client');

    await user.click(
      within(await screen.findByRole('navigation')).getByRole('link', { name: 'Meine Termine' }),
    );

    expect(
      await screen.findByText(/Du kannst bis 24 Stunden vor dem Termin kostenlos absagen/),
    ).toBeInTheDocument();
    const [scheduled, pending] = within(
      await screen.findByRole('list', { name: 'Bevorstehend' }),
    ).getAllByRole('listitem');
    if (!scheduled || !pending) throw new Error('Expected two appointments.');
    expect(scheduled).toHaveTextContent('11.12.2026, 10:00 – 11:00');
    expect(scheduled).toHaveTextContent('Kostenlos absagen bis 10.12.2026, 10:00');
    expect(pending).toHaveTextContent('Zahlung ausstehend');
    expect(pending).toHaveTextContent(
      'Wartet auf deine Zahlung, reserviert bis 09.12.2026, 09:30.',
    );
    expect(within(pending).queryByRole('button')).not.toBeInTheDocument();

    await user.click(
      within(scheduled).getByRole('button', { name: 'Termin am 11.12.2026, 10:00 absagen' }),
    );
    const dialog = screen.getByRole('dialog', { name: 'Termin absagen' });
    expect(dialog).toHaveTextContent('Die Absage ist kostenlos');
    await user.type(within(dialog).getByLabelText('Grund'), 'Ferien');
    await user.click(within(dialog).getByRole('button', { name: 'Termin absagen' }));

    expect(
      await screen.findByText('Der Termin wurde abgesagt. Dein Guthaben wurde zurückgebucht.'),
    ).toBeInTheDocument();
    expect(body).toEqual({ reason: 'Ferien' });
  });

  it('warns that the credit is used when cancelling after the deadline', async () => {
    mockMyAppointments([
      myAppointment({
        start: '2026-12-09T20:00:00Z',
        end: '2026-12-09T21:00:00Z',
        freeCancellationUntil: '2026-12-08T20:00:00Z',
      }),
    ]);
    const { user } = renderApp('/client/appointments');

    const item = within(await screen.findByRole('list', { name: 'Bevorstehend' })).getByRole(
      'listitem',
    );
    expect(item).toHaveTextContent('Die kostenlose Absage ist vorbei');
    await user.click(within(item).getByRole('button', { name: /absagen$/ }));

    const dialog = screen.getByRole('dialog', { name: 'Termin absagen' });
    expect(within(dialog).getByRole('alert')).toHaveTextContent(
      'Die kostenlose Absage war bis 08.12.2026, 21:00 möglich.',
    );
    expect(within(dialog).getByRole('button', { name: 'Trotzdem absagen' })).toBeInTheDocument();
  });

  it('shows past and cancelled appointments in their own tab', async () => {
    const api = mockMyAppointments(
      [],
      [
        myAppointment({
          start: '2026-12-01T09:00:00Z',
          end: '2026-12-01T10:00:00Z',
          status: 'Cancelled',
          cancelledAt: '2026-11-28T09:00:00Z',
          cancelledBy: 'Trainer',
          cancellationReason: 'Krank',
        }),
      ],
    );
    const { user, router } = renderApp('/client/appointments');
    expect(await screen.findByText('Du hast keine bevorstehenden Termine.')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Vergangen & abgesagt' }));

    expect(router.state.location.search).toBe('?past=1');
    const item = within(
      await screen.findByRole('list', { name: 'Vergangen & abgesagt' }),
    ).getByRole('listitem');
    expect(item).toHaveTextContent('Abgesagt');
    expect(item).toHaveTextContent('Grund: Krank');
    expect(within(item).queryByRole('button')).not.toBeInTheDocument();
    expect(api.queries.at(-1)).toEqual({ upcoming: 'false', page: '1', pageSize: '10' });
  });
});
