import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type Order = components['schemas']['OrderListItemDto'];

function order(overrides: Partial<Order> = {}): Order {
  return {
    id: 'order-1',
    clientId: 'client-1',
    clientFirstName: 'Anna',
    clientLastName: 'Muster',
    purpose: 'BuyProduct',
    productName: '10er-Abo',
    amount: { amount: 1200, currency: 'CHF' },
    status: 'Paid',
    createdAt: '2026-12-08T09:00:00Z',
    expiresAt: '2026-12-08T09:30:00Z',
    paidAt: '2026-12-08T09:05:00Z',
    ...overrides,
  };
}

function mockOrdersApi(items: Order[], totalCount = items.length) {
  const queries: URLSearchParams[] = [];
  server.use(
    http.get('/api/trainer/orders', ({ request }) => {
      const query = new URL(request.url).searchParams;
      queries.push(query);
      const status = query.get('status');
      const filtered = status ? items.filter((item) => item.status === status) : items;
      return HttpResponse.json({
        items: filtered,
        page: Number(query.get('page') ?? 1),
        pageSize: 25,
        totalCount: status ? filtered.length : totalCount,
      });
    }),
  );
  return { queries };
}

describe('Online orders', () => {
  it('is linked in the trainer navigation and lists orders with client, amount and status', async () => {
    mockOrdersApi([
      order(),
      order({ id: 'order-2', status: 'Pending', paidAt: null, clientFirstName: 'Bea' }),
    ]);
    signInAs('Trainer');
    const { user } = renderApp('/trainer');

    await user.click(await screen.findByRole('link', { name: 'Bestellungen' }));

    expect(await screen.findByText('2 Bestellungen')).toBeInTheDocument();
    const list = screen.getByRole('list', { name: 'Online-Bestellungen' });
    const [paid, pending] = within(list).getAllByRole('listitem');
    if (!paid || !pending) throw new Error('Expected two orders.');
    expect(paid).toHaveTextContent('10er-Abo · CHF 1’200.00');
    expect(within(paid).getByRole('link', { name: 'Muster, Anna' })).toHaveAttribute(
      'href',
      '/trainer/clients/client-1',
    );
    expect(paid).toHaveTextContent('Bezahlt am 08.12.2026, 10:05');
    expect(within(pending).getByText('Offen')).toBeInTheDocument();
    expect(pending).toHaveTextContent('Bestellt am 08.12.2026, 10:00');
  });

  it('filters by status and pages through the URL', async () => {
    const api = mockOrdersApi([order()], 60);
    signInAs('Trainer');
    const { user, router } = renderApp('/trainer/orders');
    await screen.findByText('60 Bestellungen');

    await user.click(screen.getByRole('button', { name: 'Weiter' }));
    expect(await screen.findByText('Seite 2 von 3')).toBeInTheDocument();
    await user.selectOptions(screen.getByLabelText('Status'), 'Bezahlt');

    expect(router.state.location.search).toBe('?status=Paid');
    expect(await screen.findByText('1 Bestellung')).toBeInTheDocument();
    expect(Object.fromEntries(api.queries.at(-1) ?? [])).toEqual({
      status: 'Paid',
      page: '1',
      pageSize: '25',
    });
  });

  it('shows an empty state', async () => {
    mockOrdersApi([]);
    signInAs('Trainer');
    renderApp('/trainer/orders');

    expect(await screen.findByText('Noch keine Online-Bestellungen.')).toBeInTheDocument();
  });
});
