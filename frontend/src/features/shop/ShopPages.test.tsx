import { act, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { components } from '@/shared/api/schema';
import { redirectTo } from '@/shared/lib/redirect';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

vi.mock('@/shared/lib/redirect', () => ({ redirectTo: vi.fn() }));

type ShopItem = components['schemas']['ShopItemDto'];
type MyOrder = components['schemas']['MyOrderDto'];
type MyPackage = components['schemas']['MyPackageDto'];
type MyPayment = components['schemas']['MyPaymentDto'];

const chf = (amount: number) => ({ amount, currency: 'CHF' });
const orderId = '0193a6c4-0000-7000-8000-0000000000o1';

const abo: ShopItem = {
  id: 'abo',
  kind: 'Package',
  name: '10er-Abo',
  description: 'Zehn Trainings à 60 Minuten',
  sessionCount: 10,
  sessionDurationMinutes: 60,
  price: chf(1200),
  validityDays: 180,
};

function order(status: MyOrder['status'], overrides: Partial<MyOrder> = {}): MyOrder {
  return {
    id: orderId,
    purpose: 'BuyProduct',
    productName: '10er-Abo',
    amount: chf(1200),
    status,
    createdAt: '2026-12-08T09:00:00Z',
    expiresAt: '2026-12-08T09:30:00Z',
    paidAt: status === 'Paid' ? '2026-12-08T09:05:00Z' : null,
    clientPackageId: status === 'Paid' ? 'cp-1' : null,
    appointmentId: null,
    appointmentStatus: null,
    ...overrides,
  };
}

const bookAndPay = (status: MyOrder['status'], appointmentStatus: MyOrder['appointmentStatus']) =>
  order(status, {
    purpose: 'BookAndPay',
    productName: 'Einzeltraining',
    appointmentId: 'appointment-1',
    appointmentStatus,
  });

function useOnlinePayments(enabled: boolean) {
  server.use(
    http.get('/api/public/settings', () =>
      HttpResponse.json({
        practiceName: 'CoachDili',
        defaultLanguage: 'de',
        timeZone: 'Europe/Zurich',
        currency: 'CHF',
        onlinePaymentsEnabled: enabled,
        clientSelfBookingEnabled: true,
        cancellationDeadlineHours: 24,
        checkoutTimeoutMinutes: 30,
      }),
    ),
  );
}

function mockMine(packages: MyPackage[] = [], payments: MyPayment[] = []) {
  server.use(
    http.get('/api/me/packages', () => HttpResponse.json(packages)),
    http.get('/api/me/payments', () =>
      HttpResponse.json({ items: payments, page: 1, pageSize: 10, totalCount: payments.length }),
    ),
  );
}

afterEach(() => {
  vi.useRealTimers();
});

describe('Shop', () => {
  it('is linked in the client navigation and redirects to the checkout when buying', async () => {
    const requests: unknown[] = [];
    server.use(
      http.get('/api/me/shop', () => HttpResponse.json([abo])),
      http.post('/api/me/orders', async ({ request }) => {
        requests.push(await request.json());
        return HttpResponse.json(
          { orderId, checkoutUrl: 'https://checkout.stripe.com/c/pay/cs_1' },
          { status: 201 },
        );
      }),
    );
    signInAs('Client');
    const { user } = renderApp('/client');

    const nav = await screen.findByRole('navigation', { name: 'Hauptnavigation' });
    await user.click(await within(nav).findByRole('link', { name: 'Shop' }));
    const card = await screen.findByRole('article', { name: '10er-Abo' });
    expect(card).toHaveTextContent('Zehn Trainings à 60 Minuten');
    expect(within(card).getByText('10 × 60 min · 180 Tage gültig')).toBeInTheDocument();
    expect(within(card).getByText('CHF 1’200.00')).toBeInTheDocument();
    await user.click(within(card).getByRole('button', { name: 'Kaufen' }));

    expect(
      await screen.findByText(/zur sicheren Zahlungsseite weitergeleitet/),
    ).toBeInTheDocument();
    expect(requests).toEqual([{ packageId: 'abo' }]);
    expect(vi.mocked(redirectTo)).toHaveBeenCalledWith('https://checkout.stripe.com/c/pay/cs_1');
    expect(within(card).getByRole('button', { name: 'Weiterleitung …' })).toBeDisabled();
  });

  it('shows provider errors and lets the client try again', async () => {
    server.use(
      http.get('/api/me/shop', () => HttpResponse.json([abo])),
      http.post('/api/me/orders', () =>
        HttpResponse.json({ status: 503, code: 'Payments.ProviderUnavailable' }, { status: 503 }),
      ),
    );
    signInAs('Client');
    const { user } = renderApp('/client/shop');

    await user.click(await screen.findByRole('button', { name: 'Kaufen' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Online-Zahlung ist gerade nicht verfügbar.',
    );
    expect(screen.getByRole('button', { name: 'Kaufen' })).toBeEnabled();
  });

  it('is hidden while online payments are disabled', async () => {
    useOnlinePayments(false);
    signInAs('Client');
    renderApp('/client/shop');

    expect(await screen.findByText(/Online-Käufe sind zurzeit nicht möglich/)).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Shop' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Meine Abos' })).toBeInTheDocument();
  });
});

describe('Checkout success', () => {
  it('polls the order until it is paid', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    let calls = 0;
    server.use(
      http.get(`/api/me/orders/${orderId}`, () => {
        calls += 1;
        return HttpResponse.json(order(calls < 3 ? 'Pending' : 'Paid'));
      }),
    );
    mockMine();
    signInAs('Client');
    renderApp(`/checkout/success?orderId=${orderId}`);

    expect(
      await screen.findByText('Wir warten auf die Bestätigung der Zahlung …'),
    ).toBeInTheDocument();
    await act(() => vi.advanceTimersByTimeAsync(4100));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Danke für deinen Kauf' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Deine Zahlung für «10er-Abo» ist eingegangen/)).toBeInTheDocument();
    expect(calls).toBe(3);
  });

  it('stops polling after 30 seconds and explains that the payment is still processing', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    let calls = 0;
    server.use(
      http.get(`/api/me/orders/${orderId}`, () => {
        calls += 1;
        return HttpResponse.json(order('Pending'));
      }),
    );
    signInAs('Client');
    renderApp(`/checkout/success?orderId=${orderId}`);
    await screen.findByText('Wir warten auf die Bestätigung der Zahlung …');

    await act(() => vi.advanceTimersByTimeAsync(31_000));

    expect(await screen.findByText(/Die Zahlung wird noch verarbeitet/)).toBeInTheDocument();
    const callsAfterTimeout = calls;
    await act(() => vi.advanceTimersByTimeAsync(10_000));
    expect(calls).toBe(callsAfterTimeout);
    expect(callsAfterTimeout).toBeLessThanOrEqual(17);
  });

  it('explains an expired order', async () => {
    server.use(http.get(`/api/me/orders/${orderId}`, () => HttpResponse.json(order('Expired'))));
    signInAs('Client');
    renderApp(`/checkout/success?orderId=${orderId}`);

    expect(await screen.findByRole('alert')).toHaveTextContent('Die Zahlung ist abgelaufen.');
  });

  it('shows until when the slot of a book & pay is reserved while the payment is pending', async () => {
    server.use(
      http.get(`/api/me/orders/${orderId}`, () =>
        HttpResponse.json(bookAndPay('Pending', 'PendingPayment')),
      ),
    );
    signInAs('Client');
    renderApp(`/checkout/success?orderId=${orderId}`);

    expect(
      await screen.findByText('Dein Termin ist bis 10:30 für dich reserviert.'),
    ).toBeInTheDocument();
  });

  it('confirms a paid book & pay and links to the appointments', async () => {
    server.use(
      http.get(`/api/me/orders/${orderId}`, () =>
        HttpResponse.json(bookAndPay('Paid', 'Scheduled')),
      ),
    );
    signInAs('Client');
    renderApp(`/checkout/success?orderId=${orderId}`);

    expect(await screen.findByText(/Dein Termin ist gebucht/)).toBeInTheDocument();
    expect(
      within(screen.getByRole('main')).getByRole('link', { name: 'Meine Termine' }),
    ).toHaveAttribute('href', '/client/appointments');
  });

  it('explains a book & pay that was paid too late for the slot', async () => {
    server.use(
      http.get(`/api/me/orders/${orderId}`, () =>
        HttpResponse.json(bookAndPay('Paid', 'HoldExpired')),
      ),
    );
    signInAs('Client');
    renderApp(`/checkout/success?orderId=${orderId}`);

    expect(await screen.findByRole('alert')).toHaveTextContent('aber zu spät');
    expect(
      within(screen.getByRole('main')).getByRole('link', { name: 'Termin buchen' }),
    ).toHaveAttribute('href', '/client/book');
  });
});

describe('Checkout cancelled', () => {
  it('cancels the order once and offers to go back to the shop', async () => {
    let cancels = 0;
    server.use(
      http.post(`/api/me/orders/${orderId}/cancel`, () => {
        cancels += 1;
        return new HttpResponse(null, { status: 204 });
      }),
      http.get(`/api/me/orders/${orderId}`, () => HttpResponse.json(order('Cancelled'))),
    );
    signInAs('Client');
    renderApp(`/checkout/cancelled?orderId=${orderId}`);

    expect(
      await screen.findByText('Du hast die Zahlung abgebrochen. Es wurde nichts belastet.'),
    ).toBeInTheDocument();
    expect(cancels).toBe(1);
    expect(screen.getByRole('link', { name: 'Zurück zum Shop' })).toHaveAttribute(
      'href',
      '/client/shop',
    );
  });

  it('explains an order that is no longer pending', async () => {
    server.use(
      http.post(`/api/me/orders/${orderId}/cancel`, () =>
        HttpResponse.json({ status: 409, code: 'Orders.NotPending' }, { status: 409 }),
      ),
      http.get(`/api/me/orders/${orderId}`, () => HttpResponse.json(order('Paid'))),
    );
    signInAs('Client');
    renderApp(`/checkout/cancelled?orderId=${orderId}`);

    expect(await screen.findByText(/bereits abgeschlossen oder abgelaufen/)).toBeInTheDocument();
  });

  it('offers to choose a new time after a cancelled book & pay', async () => {
    server.use(
      http.post(`/api/me/orders/${orderId}/cancel`, () => new HttpResponse(null, { status: 204 })),
      http.get(`/api/me/orders/${orderId}`, () =>
        HttpResponse.json(bookAndPay('Cancelled', 'HoldExpired')),
      ),
    );
    signInAs('Client');
    renderApp(`/checkout/cancelled?orderId=${orderId}`);

    expect(await screen.findByRole('link', { name: 'Neuen Termin wählen' })).toHaveAttribute(
      'href',
      '/client/book',
    );
  });
});

describe('My packages and payments', () => {
  it('shows credits, validity, open amounts and payments', async () => {
    mockMine(
      [
        {
          id: 'cp-1',
          kind: 'Package',
          name: '10er-Abo',
          sessionCount: 10,
          sessionDurationMinutes: 60,
          validFrom: '2026-12-01',
          validUntil: '2027-05-30',
          usedCredits: 3,
          remainingCredits: 7,
          status: 'Active',
          price: chf(1200),
          paidAmount: chf(1000),
          outstandingAmount: chf(200),
          soldAt: '2026-12-01T10:00:00Z',
        },
      ],
      [
        {
          id: 'p-1',
          clientPackageId: 'cp-1',
          clientPackageName: '10er-Abo',
          amount: chf(1000),
          refundedAmount: chf(0),
          method: 'Stripe',
          paidAt: '2026-12-01',
        },
      ],
    );
    signInAs('Client');
    const { user } = renderApp('/client');

    const nav = await screen.findByRole('navigation', { name: 'Hauptnavigation' });
    await user.click(within(nav).getByRole('link', { name: 'Meine Abos' }));

    const card = await screen.findByRole('article', { name: '10er-Abo' });
    expect(card).toHaveTextContent('7 von 10 Einheiten übrig');
    expect(card).toHaveTextContent('Gültig bis 30.05.2027 · 60 min pro Einheit');
    expect(card).toHaveTextContent('Noch offen: CHF 200.00');
    const payments = await screen.findByRole('list', { name: 'Zahlungen' });
    expect(payments).toHaveTextContent('CHF 1’000.00');
    expect(payments).toHaveTextContent('01.12.2026 · Online · 10er-Abo');
  });

  it('shows empty states', async () => {
    mockMine();
    signInAs('Client');
    renderApp('/client/packages');

    expect(
      await screen.findByText('Du hast noch keine Abos oder Einzeltrainings.'),
    ).toBeInTheDocument();
    expect(await screen.findByText('Noch keine Zahlungen.')).toBeInTheDocument();
  });
});
