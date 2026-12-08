import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type ClientDetails = components['schemas']['ClientDetailsDto'];
type ClientPackage = components['schemas']['ClientPackageDto'];
type Payment = components['schemas']['PaymentDto'];
type Product = components['schemas']['PackageDto'];

const clientId = '0193a6c4-0000-7000-8000-0000000000a1';
const packageId = '0193a6c4-0000-7000-8000-0000000000k1';
const chf = (amount: number) => ({ amount, currency: 'CHF' });
/** Intl puts a non-breaking space between the currency code and the amount. */
const money = (text: string) => text.replaceAll('CHF ', 'CHF\u00a0');

function clientPackage(overrides: Partial<ClientPackage> = {}): ClientPackage {
  return {
    id: packageId,
    clientId,
    packageId: 'product-1',
    kind: 'Package',
    name: '10er-Abo',
    sessionCount: 10,
    sessionDurationMinutes: 60,
    price: chf(1200),
    paidAmount: chf(200),
    outstandingAmount: chf(1000),
    source: 'TrainerSale',
    soldAt: '2026-12-01T10:00:00Z',
    validFrom: '2026-12-01',
    validUntil: '2027-05-30',
    usedCredits: 3,
    remainingCredits: 7,
    status: 'Active',
    cancelledAt: null,
    version: 42,
    ...overrides,
  };
}

function payment(overrides: Partial<Payment> = {}): Payment {
  return {
    id: 'payment-1',
    clientId,
    clientPackageId: packageId,
    clientPackageName: '10er-Abo',
    amount: chf(200),
    refundedAmount: chf(0),
    method: 'Twint',
    paidAt: '2026-12-02',
    note: null,
    isVoided: false,
    voidReason: null,
    voidedAt: null,
    createdAt: '2026-12-02T10:00:00Z',
    ...overrides,
  };
}

const product: Product = {
  id: 'product-1',
  kind: 'Package',
  name: '10er-Abo',
  description: null,
  sessionCount: 10,
  sessionDurationMinutes: 60,
  price: chf(1200),
  validityDays: 180,
  isActive: true,
  isAvailableOnline: true,
  sortOrder: 0,
  createdAt: '2026-12-01T10:00:00Z',
};

/** Client, its packages and payments, and the active products; records all commands. */
function mockClientMoneyApi({
  packages = [clientPackage()],
  payments = [payment()],
}: { packages?: ClientPackage[]; payments?: Payment[] } = {}) {
  const commands: { path: string; body: unknown }[] = [];
  let outstanding = packages.reduce((sum, p) => sum + p.outstandingAmount.amount, 0);
  const details = (): ClientDetails => ({
    id: clientId,
    firstName: 'Anna',
    lastName: 'Muster',
    email: 'anna@example.com',
    phone: null,
    dateOfBirth: null,
    preferredLanguage: 'de',
    trainerNotes: null,
    status: 'Active',
    invitationStatus: 'Accepted',
    invitedAt: null,
    createdAt: '2026-12-01T10:00:00Z',
    outstandingAmount: chf(outstanding),
  });
  const record = async (request: Request, path: string) => {
    commands.push({ path, body: await request.json() });
  };
  server.use(
    http.get(`/api/trainer/clients/${clientId}`, () => HttpResponse.json(details())),
    http.get(`/api/trainer/clients/${clientId}/packages`, () => HttpResponse.json(packages)),
    http.get(`/api/trainer/clients/${clientId}/payments`, () =>
      HttpResponse.json({ items: payments, page: 1, pageSize: 10, totalCount: payments.length }),
    ),
    http.get('/api/trainer/packages', () => HttpResponse.json([product])),
    http.post(`/api/trainer/clients/${clientId}/packages`, async ({ request }) => {
      await record(request, 'sell');
      return HttpResponse.json({ id: 'sold' }, { status: 201 });
    }),
    http.post(`/api/trainer/clients/${clientId}/payments`, async ({ request }) => {
      await record(request, 'payment');
      outstanding = 0;
      return HttpResponse.json({ id: 'payment-2' }, { status: 201 });
    }),
    http.post('/api/trainer/client-packages/:id/:action', async ({ request, params }) => {
      await record(request, String(params.action));
      return new HttpResponse(null, { status: 204 });
    }),
    http.post('/api/trainer/payments/:id/void', async ({ request }) => {
      await record(request, 'void');
      return new HttpResponse(null, { status: 204 });
    }),
  );
  return { commands };
}

describe('Client detail: packages and payments', () => {
  beforeEach(() => {
    // "Today" in the practice time zone (Europe/Zurich) is the default payment date.
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-12-08T12:00:00Z') });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('shows the outstanding amount, credits, validity and payments', async () => {
    mockClientMoneyApi({
      payments: [payment(), payment({ id: 'p2', isVoided: true, voidReason: 'Tippfehler' })],
    });
    signInAs('Trainer');
    renderApp(`/trainer/clients/${clientId}`);

    expect(await screen.findByText('Offener Betrag: CHF 1’000.00')).toBeInTheDocument();
    const card = await screen.findByRole('article', { name: '10er-Abo' });
    expect(within(card).getByText('7 von 10 übrig (60 min)')).toBeInTheDocument();
    expect(within(card).getByText('01.12.2026 bis 30.05.2027')).toBeInTheDocument();
    expect(within(card).getByText('Offener Betrag')).toBeInTheDocument();
    const payments = await screen.findAllByRole('article', {
      name: money('CHF 200.00 · TWINT (vor Ort)'),
    });
    expect(payments).toHaveLength(2);
    const voided = payments[1];
    if (!voided) throw new Error('Expected a voided payment.');
    expect(within(voided).getByText('Storniert')).toBeInTheDocument();
    expect(within(voided).getByText('Grund: Tippfehler')).toBeInTheDocument();
  });

  it('sells a product with a discount', async () => {
    const api = mockClientMoneyApi({ packages: [] });
    signInAs('Trainer');
    const { user } = renderApp(`/trainer/clients/${clientId}`);

    await user.click(await screen.findByRole('button', { name: 'Angebot verkaufen' }));
    await user.selectOptions(await screen.findByLabelText('Angebot'), 'product-1');
    expect(screen.getByLabelText('Angebot')).toHaveDisplayValue(money('10er-Abo (CHF 1’200.00)'));
    expect(screen.getByLabelText('Preis (optional)')).toHaveAccessibleDescription(
      /normalen Preis von CHF\s1’200\.00/,
    );
    await user.type(screen.getByLabelText('Preis (optional)'), '1000');
    await user.click(screen.getByRole('button', { name: 'Verkaufen' }));

    expect(await screen.findByText(/Das Angebot wurde verkauft/)).toBeInTheDocument();
    expect(api.commands).toEqual([
      { path: 'sell', body: { packageId: 'product-1', price: 1000, validFrom: null } },
    ]);
  });

  it('records a payment for the package with the outstanding amount and refreshes the client', async () => {
    const api = mockClientMoneyApi();
    signInAs('Trainer');
    const { user } = renderApp(`/trainer/clients/${clientId}`);
    await screen.findByText('Offener Betrag: CHF 1’000.00');

    await user.click(screen.getByRole('button', { name: 'Zahlung erfassen' }));
    expect(screen.getByLabelText('Betrag (CHF)')).toHaveValue('1000.00');
    expect(screen.getByLabelText('Für')).toHaveDisplayValue(
      money('10er-Abo (offen: CHF 1’000.00)'),
    );
    expect(screen.getByLabelText('Bezahlt am')).toHaveValue('2026-12-08');
    await user.selectOptions(screen.getByLabelText('Zahlungsart'), 'Bar');
    await user.click(screen.getByRole('button', { name: 'Erfassen' }));

    expect(await screen.findByText('Die Zahlung wurde erfasst.')).toBeInTheDocument();
    expect(api.commands).toEqual([
      {
        path: 'payment',
        body: {
          amount: 1000,
          method: 'Cash',
          paidAt: '2026-12-08',
          clientPackageId: packageId,
          note: null,
        },
      },
    ]);
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Anna Muster' }),
    ).toBeInTheDocument();
    expect(screen.queryByText(/Offener Betrag: /)).not.toBeInTheDocument();
  });

  it('voids a payment only with a reason', async () => {
    const api = mockClientMoneyApi();
    signInAs('Trainer');
    const { user } = renderApp(`/trainer/clients/${clientId}`);
    const card = await screen.findByRole('article', {
      name: money('CHF 200.00 · TWINT (vor Ort)'),
    });

    await user.click(within(card).getByRole('button', { name: 'Stornieren' }));
    await user.click(within(card).getByRole('button', { name: 'Zahlung stornieren' }));
    expect(within(card).getByText('Bitte gib einen Grund ein.')).toBeInTheDocument();
    await user.type(within(card).getByLabelText('Grund'), 'Falscher Betrag');
    await user.click(within(card).getByRole('button', { name: 'Zahlung stornieren' }));

    await screen.findByRole('button', { name: 'Zahlung erfassen' });
    expect(api.commands).toEqual([{ path: 'void', body: { reason: 'Falscher Betrag' } }]);
  });

  it('extends and cancels a package with its version', async () => {
    const api = mockClientMoneyApi();
    signInAs('Trainer');
    const { user } = renderApp(`/trainer/clients/${clientId}`);
    const card = await screen.findByRole('article', { name: '10er-Abo' });

    await user.click(within(card).getByRole('button', { name: 'Verlängern' }));
    const date = within(card).getByLabelText('Neu gültig bis');
    await user.clear(date);
    await user.type(date, '2027-08-31');
    await user.click(within(card).getByRole('button', { name: 'Verlängern' }));
    await user.click(await within(card).findByRole('button', { name: 'Stornieren' }));
    await user.click(within(card).getByRole('button', { name: 'Ja, stornieren' }));

    await within(card).findByRole('button', { name: 'Verlängern' });
    expect(api.commands).toEqual([
      { path: 'extend', body: { validUntil: '2027-08-31', version: 42 } },
      { path: 'cancel', body: { version: 42 } },
    ]);
  });

  it('shows API errors of package actions', async () => {
    mockClientMoneyApi();
    server.use(
      http.post('/api/trainer/client-packages/:id/cancel', () =>
        HttpResponse.json({ status: 409, code: 'Common.ConcurrencyConflict' }, { status: 409 }),
      ),
    );
    signInAs('Trainer');
    const { user } = renderApp(`/trainer/clients/${clientId}`);
    const card = await screen.findByRole('article', { name: '10er-Abo' });

    await user.click(within(card).getByRole('button', { name: 'Stornieren' }));
    await user.click(within(card).getByRole('button', { name: 'Ja, stornieren' }));

    expect(await within(card).findByRole('alert')).toHaveTextContent(
      'Die Daten wurden inzwischen geändert. Bitte lade die Seite neu.',
    );
  });
});
