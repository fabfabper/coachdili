import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type Product = components['schemas']['PackageDto'];
type CreateRequest = components['schemas']['CreatePackageRequest'];
type UpdateRequest = components['schemas']['UpdatePackageRequest'];

const aboId = '0193a6c4-0000-7000-8000-0000000000p1';

function product(overrides: Partial<Product> = {}): Product {
  return {
    id: aboId,
    kind: 'Package',
    name: '10er-Abo',
    description: null,
    sessionCount: 10,
    sessionDurationMinutes: 60,
    price: { amount: 1200, currency: 'CHF' },
    validityDays: 180,
    isActive: true,
    isAvailableOnline: true,
    sortOrder: 0,
    createdAt: '2026-12-01T10:00:00Z',
    ...overrides,
  };
}

/** In-memory products API that records commands. */
function mockProductsApi(initial: Product[] = [product()]) {
  const store = new Map(initial.map((p) => [p.id, p]));
  const commands: { method: string; path: string; body?: unknown }[] = [];
  server.use(
    http.get('/api/trainer/packages', ({ request }) => {
      const status = new URL(request.url).searchParams.get('status');
      const items = [...store.values()].filter(
        (p) => status === 'All' || (status === 'Active' ? p.isActive : !p.isActive),
      );
      return HttpResponse.json(items);
    }),
    http.get('/api/trainer/packages/:id', ({ params }) => {
      const found = store.get(params.id as string);
      return found
        ? HttpResponse.json(found)
        : HttpResponse.json({ status: 404, code: 'Packages.NotFound' }, { status: 404 });
    }),
    http.post('/api/trainer/packages', async ({ request }) => {
      const body = (await request.json()) as CreateRequest;
      commands.push({ method: 'POST', path: '/api/trainer/packages', body });
      if (body.name === 'Taken') {
        return HttpResponse.json(
          { status: 409, code: 'Packages.NameAlreadyInUse' },
          { status: 409 },
        );
      }
      const id = 'new-product';
      store.set(id, product({ ...body, id, price: { amount: body.price, currency: 'CHF' } }));
      return HttpResponse.json({ id }, { status: 201 });
    }),
    http.put('/api/trainer/packages/:id', async ({ request, params }) => {
      const body = (await request.json()) as UpdateRequest;
      commands.push({ method: 'PUT', path: `/api/trainer/packages/${String(params.id)}`, body });
      return new HttpResponse(null, { status: 204 });
    }),
    http.post('/api/trainer/packages/:id/:action', ({ params }) => {
      const id = params.id as string;
      commands.push({
        method: 'POST',
        path: `/api/trainer/packages/${id}/${String(params.action)}`,
      });
      const current = store.get(id);
      if (current) {
        store.set(id, { ...current, isActive: params.action === 'activate' });
      }
      return new HttpResponse(null, { status: 204 });
    }),
  );
  return { commands };
}

describe('Products', () => {
  it('is linked in the trainer navigation and lists products with their key facts', async () => {
    mockProductsApi([
      product(),
      product({
        id: 'single',
        kind: 'SingleSession',
        name: 'Einzeltraining',
        sessionCount: 1,
        validityDays: null,
        isAvailableOnline: false,
        isActive: false,
      }),
    ]);
    signInAs('Trainer');
    const { user } = renderApp('/trainer');

    await user.click(await screen.findByRole('link', { name: 'Angebote' }));

    const abo = await screen.findByRole('link', { name: /10er-Abo/ });
    expect(abo).toHaveTextContent('10 × 60 min · CHF 1’200.00 · 180 Tage gültig');
    expect(within(abo).getByText('Online kaufbar')).toBeInTheDocument();
    const single = screen.getByRole('link', { name: /Einzeltraining/ });
    expect(single).toHaveTextContent('1 × 60 min · CHF 1’200.00 · ohne Ablauf');
    expect(within(single).getByText('Inaktiv')).toBeInTheDocument();
    expect(within(single).getByText('Nur Verkauf durch dich')).toBeInTheDocument();
  });

  it('filters by status through the URL', async () => {
    mockProductsApi([product(), product({ id: 'old', name: 'Altes Abo', isActive: false })]);
    signInAs('Trainer');
    const { user, router } = renderApp('/trainer/products');
    await screen.findByRole('link', { name: /Altes Abo/ });

    await user.selectOptions(screen.getByLabelText('Anzeigen'), 'Aktive');

    expect(router.state.location.search).toBe('?status=Active');
    expect(await screen.findByRole('link', { name: /10er-Abo/ })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Altes Abo/ })).not.toBeInTheDocument();
  });

  it('creates a single session with one session and the suggested validity', async () => {
    const api = mockProductsApi([]);
    signInAs('Trainer');
    const { user, router } = renderApp('/trainer/products/new');

    await user.selectOptions(await screen.findByLabelText('Art'), 'Einzeltraining');
    expect(screen.queryByLabelText('Anzahl Einheiten')).not.toBeInTheDocument();
    expect(screen.getByLabelText('Gültigkeit (Tage)')).toHaveValue(90);
    await user.type(screen.getByLabelText('Name'), 'Einzeltraining 60');
    await user.type(screen.getByLabelText('Preis (CHF)'), '130,50');
    await user.click(screen.getByRole('button', { name: 'Erfassen' }));

    await screen.findByRole('heading', { level: 1, name: 'Angebote' });
    expect(router.state.location.pathname).toBe('/trainer/products');
    expect(api.commands).toEqual([
      {
        method: 'POST',
        path: '/api/trainer/packages',
        body: {
          kind: 'SingleSession',
          name: 'Einzeltraining 60',
          description: null,
          sessionCount: 1,
          sessionDurationMinutes: 60,
          price: 130.5,
          validityDays: 90,
          isAvailableOnline: true,
          sortOrder: 0,
        },
      },
    ]);
  });

  it('validates the form before sending', async () => {
    const api = mockProductsApi([]);
    signInAs('Trainer');
    const { user } = renderApp('/trainer/products/new');

    await user.clear(await screen.findByLabelText('Dauer pro Einheit (Minuten)'));
    await user.type(screen.getByLabelText('Dauer pro Einheit (Minuten)'), '50');
    await user.type(screen.getByLabelText('Preis (CHF)'), '0');
    await user.click(screen.getByRole('button', { name: 'Erfassen' }));

    expect(await screen.findByText('Bitte gib einen Namen ein.')).toBeInTheDocument();
    expect(
      screen.getByText('Die Dauer muss 15–240 Minuten in 15-Minuten-Schritten betragen.'),
    ).toBeInTheDocument();
    expect(screen.getByLabelText('Preis (CHF)')).toHaveAccessibleDescription(/grösser als 0/);
    expect(api.commands).toEqual([]);
  });

  it('shows a duplicate name on the name field', async () => {
    mockProductsApi([]);
    signInAs('Trainer');
    const { user } = renderApp('/trainer/products/new');

    await user.type(await screen.findByLabelText('Name'), 'Taken');
    await user.type(screen.getByLabelText('Preis (CHF)'), '100');
    await user.click(screen.getByRole('button', { name: 'Erfassen' }));

    await screen.findByText('Ein anderes aktives Angebot verwendet diesen Namen bereits.');
    expect(screen.getByLabelText('Name')).toHaveAccessibleDescription(
      /Ein anderes aktives Angebot verwendet diesen Namen bereits/,
    );
  });

  it('edits a product with the kind locked and deactivates it', async () => {
    const api = mockProductsApi();
    signInAs('Trainer');
    const { user } = renderApp('/trainer/products');

    await user.click(await screen.findByRole('link', { name: /10er-Abo/ }));
    expect(await screen.findByLabelText('Art')).toBeDisabled();
    expect(screen.getByLabelText('Preis (CHF)')).toHaveValue('1200.00');

    await user.click(screen.getByRole('button', { name: 'Deaktivieren' }));

    expect(await screen.findByRole('button', { name: 'Aktivieren' })).toBeInTheDocument();
    expect(api.commands).toContainEqual({
      method: 'POST',
      path: `/api/trainer/packages/${aboId}/deactivate`,
    });

    await user.clear(screen.getByLabelText('Name'));
    await user.type(screen.getByLabelText('Name'), '10er-Abo neu');
    await user.click(screen.getByRole('button', { name: 'Speichern' }));

    await screen.findByRole('heading', { level: 1, name: 'Angebote' });
    expect(api.commands.at(-1)).toMatchObject({
      method: 'PUT',
      body: { name: '10er-Abo neu', price: 1200, sessionCount: 10, validityDays: 180 },
    });
  });
});
