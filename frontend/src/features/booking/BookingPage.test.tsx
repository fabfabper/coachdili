import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { components } from '@/shared/api/schema';
import { redirectTo } from '@/shared/lib/redirect';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

vi.mock('@/shared/lib/redirect', () => ({ redirectTo: vi.fn() }));

type MyPackage = components['schemas']['MyPackageDto'];
type ShopItem = components['schemas']['ShopItemDto'];

// Wednesday 2026-12-09, 09:00 in Zurich (UTC+1).
const NOW = new Date('2026-12-09T08:00:00Z');
const chf = (amount: number) => ({ amount, currency: 'CHF' });

function myPackage(overrides: Partial<MyPackage> = {}): MyPackage {
  return {
    id: 'cp-1',
    kind: 'Package',
    name: '10er-Abo',
    sessionCount: 10,
    sessionDurationMinutes: 60,
    validFrom: '2026-11-01',
    validUntil: '2027-05-01',
    usedCredits: 7,
    remainingCredits: 3,
    status: 'Active',
    price: chf(1200),
    paidAmount: chf(1200),
    outstandingAmount: chf(0),
    soldAt: '2026-11-01T09:00:00Z',
    ...overrides,
  };
}

const singleSession: ShopItem = {
  id: 'single',
  kind: 'SingleSession',
  name: 'Einzeltraining',
  description: null,
  sessionCount: 1,
  sessionDurationMinutes: 90,
  price: chf(150),
  validityDays: null,
};

function mockOffers(packages: MyPackage[], shop: ShopItem[] = [singleSession]) {
  server.use(
    http.get('/api/me/packages', () => HttpResponse.json(packages)),
    http.get('/api/me/shop', () => HttpResponse.json(shop)),
  );
}

function mockSlots(starts: string[], durationMinutes = 60) {
  const queries: Record<string, string>[] = [];
  server.use(
    http.get('/api/me/slots', ({ request }) => {
      queries.push(Object.fromEntries(new URL(request.url).searchParams));
      return HttpResponse.json(
        starts.map((start) => ({
          start,
          end: new Date(Date.parse(start) + durationMinutes * 60_000).toISOString(),
        })),
      );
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

describe('Booking', () => {
  it('books a slot with a credit: choose credit → slot → confirm', async () => {
    mockOffers([
      myPackage(),
      myPackage({ id: 'cp-2', name: 'Altes Abo', status: 'Exhausted', remainingCredits: 0 }),
    ]);
    const slots = mockSlots(['2026-12-11T09:00:00Z', '2026-12-11T10:00:00Z']);
    let body: unknown;
    server.use(
      http.post('/api/me/appointments', async ({ request }) => {
        body = await request.json();
        return HttpResponse.json({ id: 'appointment-1' }, { status: 201 });
      }),
    );
    const { user } = renderApp('/client');

    await user.click(await screen.findByRole('link', { name: 'Termin buchen' }));
    const credits = await screen.findByRole('region', { name: 'Mit deinem Guthaben buchen' });
    expect(within(credits).getAllByRole('link')).toHaveLength(1);
    expect(
      screen.getByRole('region', { name: 'Einzeltermin buchen & online bezahlen' }),
    ).toHaveTextContent('Einzeltraining90 Minuten · CHF 150.00');
    await user.click(within(credits).getByRole('link', { name: /^10er-Abo/ }));

    await user.click(
      await screen.findByRole('button', { name: 'Freitag, 11. Dezember 2026, 11:00' }),
    );
    expect(slots.queries.at(-1)).toEqual({
      from: '2026-12-09',
      to: '2026-12-31',
      clientPackageId: 'cp-1',
    });
    expect(screen.getByText('Schritt 3 von 3')).toBeInTheDocument();
    expect(screen.getByText('11.12.2026, 11:00 – 12:00')).toBeInTheDocument();
    expect(
      screen.getByText('Kostenlose Absage bis 24 Stunden vorher, also bis 10.12.2026, 11:00.'),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Verbindlich buchen' }));

    expect(await screen.findByText(/Dein Termin ist gebucht/)).toBeInTheDocument();
    expect(body).toEqual({ start: '2026-12-11T10:00:00Z', clientPackageId: 'cp-1' });
    expect(
      within(screen.getByRole('main')).getByRole('link', { name: 'Meine Termine' }),
    ).toHaveAttribute('href', '/client/appointments');
  });

  it('reserves the slot and redirects to the payment for a single session', async () => {
    mockOffers([]);
    mockSlots(['2026-12-11T09:00:00Z', '2026-12-16T13:00:00Z'], 90);
    let body: unknown;
    server.use(
      http.post('/api/me/appointments/checkout', async ({ request }) => {
        body = await request.json();
        return HttpResponse.json(
          {
            orderId: 'order-1',
            appointmentId: 'appointment-1',
            checkoutUrl: 'https://checkout.stripe.com/c/pay/cs_2',
            holdExpiresAt: '2026-12-09T08:30:00Z',
          },
          { status: 201 },
        );
      }),
    );
    const { user, router } = renderApp('/client/book?packageId=single');

    const calendar = await screen.findByRole('group', { name: 'Tage mit freien Zeiten' });
    expect(
      await within(calendar).findByRole('button', { name: /10\. Dezember 2026/ }),
    ).toBeDisabled();
    await user.click(within(calendar).getByRole('button', { name: /16\. Dezember 2026/ }));
    expect(router.state.location.search).toBe('?packageId=single&day=2026-12-16');
    await user.click(
      await screen.findByRole('button', { name: 'Mittwoch, 16. Dezember 2026, 14:00' }),
    );
    expect(screen.getByText('CHF 150.00', { selector: 'dd' })).toBeInTheDocument();
    expect(
      screen.getByText('Der Termin wird 30 Minuten für dich reserviert, während du bezahlst.'),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Reservieren & bezahlen' }));

    expect(await screen.findByText('Du wirst zur Zahlung weitergeleitet …')).toBeInTheDocument();
    expect(body).toEqual({ start: '2026-12-16T13:00:00Z', packageId: 'single' });
    expect(vi.mocked(redirectTo)).toHaveBeenCalledWith('https://checkout.stripe.com/c/pay/cs_2');
  });

  it('shows why a booking failed and lets the client choose another time', async () => {
    mockOffers([myPackage()]);
    mockSlots(['2026-12-11T09:00:00Z']);
    server.use(
      http.post('/api/me/appointments', () =>
        HttpResponse.json({ code: 'Appointments.Overlap' }, { status: 409 }),
      ),
    );
    const { user, router } = renderApp(
      '/client/book?clientPackageId=cp-1&start=2026-12-11T09%3A00%3A00Z',
    );

    await user.click(await screen.findByRole('button', { name: 'Verbindlich buchen' }));
    expect(
      await screen.findByText('Dieser Termin überschneidet sich mit einem anderen Termin.'),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Andere Zeit wählen' }));

    expect(router.state.location.search).toBe('?clientPackageId=cp-1');
    expect(await screen.findByText('Schritt 2 von 3')).toBeInTheDocument();
  });

  it('explains that the trainer books while self-booking is off', async () => {
    server.use(
      http.get('/api/public/settings', () =>
        HttpResponse.json({
          practiceName: 'CoachDili',
          defaultLanguage: 'de',
          timeZone: 'Europe/Zurich',
          currency: 'CHF',
          onlinePaymentsEnabled: true,
          clientSelfBookingEnabled: false,
          cancellationDeadlineHours: 24,
          checkoutTimeoutMinutes: 30,
        }),
      ),
    );
    renderApp('/client/book');

    expect(
      await screen.findByText('Termine bucht im Moment dein Trainer für dich.'),
    ).toBeInTheDocument();
  });
});
