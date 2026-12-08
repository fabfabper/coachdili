import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type Availability = components['schemas']['AvailabilityDto'];
type UpdateRequest = components['schemas']['UpdateAvailabilityRequest'];
type TimeOff = components['schemas']['TimeOffDto'];
type TimeOffRequest = components['schemas']['TimeOffRequest'];

const mondayMorning = { dayOfWeek: 'Monday', startTime: '08:00', endTime: '12:00' } as const;

function problem(status: number, code: string, errors?: Record<string, string[]>) {
  return HttpResponse.json({ status, code, errors }, { status });
}

/** GET returns the stored rules; PUT records the request and answers with `respond`. */
function mockAvailabilityApi(
  current: Availability,
  respond: (request: UpdateRequest) => Response = (request) =>
    HttpResponse.json({ version: request.version + 1, rules: request.rules }),
) {
  const puts: UpdateRequest[] = [];
  let stored = current;
  server.use(
    http.get('/api/trainer/availability', () => HttpResponse.json(stored)),
    http.put('/api/trainer/availability', async ({ request }) => {
      const body = (await request.json()) as UpdateRequest;
      puts.push(body);
      const response = respond(body);
      if (response.ok) {
        stored = (await response.clone().json()) as Availability;
      }
      return response;
    }),
  );
  return {
    puts,
    replaceStored: (next: Availability) => {
      stored = next;
    },
  };
}

function mockTimeOffApi(initial: TimeOff[] = []) {
  let items = initial;
  const posts: TimeOffRequest[] = [];
  const deletes: string[] = [];
  server.use(
    http.get('/api/trainer/time-off', () =>
      HttpResponse.json({ items, page: 1, pageSize: 100, totalCount: items.length }),
    ),
    http.post('/api/trainer/time-off', async ({ request }) => {
      const body = (await request.json()) as TimeOffRequest;
      posts.push(body);
      const id = `t-${posts.length}`;
      items = [...items, { id, start: body.start, end: body.end, reason: body.reason ?? null }];
      return HttpResponse.json({ id }, { status: 201 });
    }),
    http.delete('/api/trainer/time-off/:id', ({ params }) => {
      deletes.push(String(params.id));
      items = items.filter((item) => item.id !== params.id);
      return new HttpResponse(null, { status: 204 });
    }),
  );
  return { posts, deletes };
}

async function openAvailability() {
  signInAs('Trainer');
  const view = renderApp('/trainer/availability');
  await screen.findByRole('heading', { level: 2, name: 'Wöchentliche Zeiten' });
  return view;
}

function rule(number: number) {
  return within(screen.getByRole('group', { name: `Zeitfenster ${number}` }));
}

describe('AvailabilityPage', () => {
  it('is linked in the trainer navigation', async () => {
    mockAvailabilityApi({ version: 1, rules: [] });
    mockTimeOffApi();
    signInAs('Trainer');
    const { user } = renderApp('/trainer');

    await user.click(await screen.findByRole('link', { name: 'Verfügbarkeit' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Verfügbarkeit' }),
    ).toBeInTheDocument();
  });

  it('shows the stored rules and the practice time zone', async () => {
    mockAvailabilityApi({
      version: 3,
      rules: [mondayMorning, { dayOfWeek: 'Friday', startTime: '14:00', endTime: '18:30' }],
    });
    mockTimeOffApi();
    await openAvailability();

    expect(screen.getByText(/Zeitzone Europe\/Zurich/)).toBeInTheDocument();
    expect(rule(1).getByLabelText('Wochentag')).toHaveValue('Monday');
    expect(rule(1).getByLabelText('Von')).toHaveValue('08:00');
    expect(rule(2).getByLabelText('Wochentag')).toHaveValue('Friday');
    expect(rule(2).getByLabelText('Bis')).toHaveValue('18:30');
  });

  it('adds, removes and saves rules with the loaded version, then keeps editing with the new one', async () => {
    const api = mockAvailabilityApi({ version: 3, rules: [mondayMorning] });
    mockTimeOffApi();
    const { user } = await openAvailability();

    await user.click(screen.getByRole('button', { name: 'Zeitfenster hinzufügen' }));
    await user.selectOptions(rule(2).getByLabelText('Wochentag'), 'Wednesday');
    await user.click(screen.getByRole('button', { name: 'Zeitfenster 1 entfernen' }));
    await user.click(screen.getByRole('button', { name: 'Zeiten speichern' }));

    expect(await screen.findByText(/Gespeichert\./)).toBeInTheDocument();
    expect(api.puts).toEqual([
      { version: 3, rules: [{ dayOfWeek: 'Wednesday', startTime: '08:00', endTime: '12:00' }] },
    ]);

    await user.click(screen.getByRole('button', { name: 'Zeiten speichern' }));

    await waitFor(() => {
      expect(api.puts).toHaveLength(2);
    });
    expect(api.puts[1]?.version).toBe(4);
  });

  it('shows overlapping and reversed windows without calling the API', async () => {
    const api = mockAvailabilityApi({ version: 3, rules: [mondayMorning] });
    mockTimeOffApi();
    const { user } = await openAvailability();

    await user.click(screen.getByRole('button', { name: 'Zeitfenster hinzufügen' }));
    await user.click(screen.getByRole('button', { name: 'Zeitfenster hinzufügen' }));
    await user.selectOptions(rule(3).getByLabelText('Wochentag'), 'Tuesday');
    await user.clear(rule(3).getByLabelText('Bis'));
    await user.type(rule(3).getByLabelText('Bis'), '07:00');
    await user.click(screen.getByRole('button', { name: 'Zeiten speichern' }));

    expect(await rule(2).findByText(/überschneidet sich/)).toBeInTheDocument();
    expect(rule(3).getByText('Das Ende muss nach dem Beginn liegen.')).toBeInTheDocument();
    expect(api.puts).toHaveLength(0);
  });

  it('puts server validation errors on the matching rule', async () => {
    mockAvailabilityApi({ version: 3, rules: [mondayMorning] }, () =>
      problem(400, 'Common.ValidationFailed', { 'rules[0].startTime': ['Availability.Overlap'] }),
    );
    mockTimeOffApi();
    const { user } = await openAvailability();

    await user.click(screen.getByRole('button', { name: 'Zeiten speichern' }));

    expect(await rule(1).findByText(/überschneidet sich/)).toBeInTheDocument();
  });

  it('explains a conflict and reloads the stored rules', async () => {
    const api = mockAvailabilityApi({ version: 3, rules: [mondayMorning] }, () =>
      problem(409, 'Common.ConcurrencyConflict'),
    );
    mockTimeOffApi();
    const { user } = await openAvailability();

    await user.click(screen.getByRole('button', { name: 'Zeiten speichern' }));
    expect(await screen.findByText(/an anderer Stelle geändert/)).toBeInTheDocument();
    api.replaceStored({ version: 9, rules: [] });
    await user.click(screen.getByRole('button', { name: 'Neu laden' }));

    expect(await screen.findByText(/Noch keine Zeitfenster/)).toBeInTheDocument();
  });

  it('lists upcoming time off in the practice time zone and deletes it', async () => {
    mockAvailabilityApi({ version: 1, rules: [] });
    const api = mockTimeOffApi([
      {
        id: 't-1',
        start: '2027-07-01T06:00:00Z',
        end: '2027-07-01T10:00:00Z',
        reason: 'Arzt',
      },
    ]);
    const { user } = await openAvailability();

    const list = await screen.findByRole('list', { name: 'Bevorstehende Abwesenheiten' });
    expect(
      within(list).getByText(/01\.07\.2027, 08:00 bis 01\.07\.2027, 12:00/),
    ).toBeInTheDocument();
    expect(within(list).getByText('Arzt')).toBeInTheDocument();

    await user.click(within(list).getByRole('button', { name: /Abwesenheit .* löschen/ }));

    expect(await screen.findByText('Abwesenheit gelöscht.')).toBeInTheDocument();
    expect(api.deletes).toEqual(['t-1']);
    expect(await screen.findByText('Keine bevorstehenden Abwesenheiten.')).toBeInTheDocument();
  });

  it('adds whole days of time off from the start of the first to the end of the last day', async () => {
    mockAvailabilityApi({ version: 1, rules: [] });
    const api = mockTimeOffApi();
    const { user } = await openAvailability();

    await user.type(screen.getByLabelText('Erster Tag'), '2027-07-01');
    await user.type(screen.getByLabelText('Letzter Tag'), '2027-07-14');
    await user.type(screen.getByLabelText('Notiz'), 'Ferien');
    await user.click(screen.getByRole('button', { name: 'Abwesenheit speichern' }));

    expect(await screen.findByText('Abwesenheit eingetragen.')).toBeInTheDocument();
    expect(api.posts).toEqual([
      { start: '2027-06-30T22:00:00.000Z', end: '2027-07-14T22:00:00.000Z', reason: 'Ferien' },
    ]);
    expect(screen.getByLabelText('Erster Tag')).toHaveValue('');
  });

  it('adds time off with times in the practice time zone', async () => {
    mockAvailabilityApi({ version: 1, rules: [] });
    const api = mockTimeOffApi();
    const { user } = await openAvailability();

    await user.type(screen.getByLabelText('Erster Tag'), '2027-01-15');
    await user.type(screen.getByLabelText('Ab (optional)'), '13:30');
    await user.type(screen.getByLabelText('Letzter Tag'), '2027-01-15');
    await user.type(screen.getByLabelText('Bis (optional)'), '15:00');
    await user.click(screen.getByRole('button', { name: 'Abwesenheit speichern' }));

    await waitFor(() => {
      expect(api.posts).toEqual([
        { start: '2027-01-15T12:30:00.000Z', end: '2027-01-15T14:00:00.000Z', reason: null },
      ]);
    });
  });

  it('rejects time off that ends before it starts without calling the API', async () => {
    mockAvailabilityApi({ version: 1, rules: [] });
    const api = mockTimeOffApi();
    const { user } = await openAvailability();

    await user.type(screen.getByLabelText('Erster Tag'), '2027-07-14');
    await user.type(screen.getByLabelText('Letzter Tag'), '2027-07-01');
    await user.click(screen.getByRole('button', { name: 'Abwesenheit speichern' }));

    expect(await screen.findByText('Das Ende muss nach dem Beginn liegen.')).toBeInTheDocument();
    expect(api.posts).toHaveLength(0);
  });
});
