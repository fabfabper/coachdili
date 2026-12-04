import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import type { components } from '@/shared/api/schema';
import { signInAs } from '@/test/auth';
import { renderApp } from '@/test/renderWithProviders';
import { server } from '@/test/server';

type Settings = components['schemas']['PracticeSettingsDetailsDto'];
type UpdateRequest = components['schemas']['UpdatePracticeSettingsRequest'];

function settings(overrides: Partial<Settings> = {}): Settings {
  return {
    version: 7,
    currencyLocked: false,
    practice: {
      name: 'Studio Dili',
      contactEmail: 'info@dili.test',
      timeZone: 'Europe/Zurich',
      currency: 'CHF',
      defaultLanguage: 'de',
    },
    scheduling: {
      cancellationDeadlineHours: 24,
      minBookingLeadTimeHours: 12,
      maxBookingHorizonDays: 56,
      bufferMinutes: 15,
      slotGranularityMinutes: 30,
      maxOpenBookingsPerClient: 4,
      clientSelfBookingEnabled: true,
    },
    payments: { onlinePaymentsEnabled: true, checkoutTimeoutMinutes: 30 },
    notifications: { notifyTrainerOnClientBooking: true, reminderHoursBefore: 12 },
    ...overrides,
  };
}

/** GET returns `current`; PUT records the request and answers with `respond`. */
function mockSettingsApi(
  current: Settings,
  respond: (request: UpdateRequest) => Response = (request) =>
    HttpResponse.json({ ...current, ...request, version: request.version + 1 }),
) {
  const puts: UpdateRequest[] = [];
  let stored = current;
  server.use(
    http.get('/api/trainer/settings', () => HttpResponse.json(stored)),
    http.put('/api/trainer/settings', async ({ request }) => {
      const body = (await request.json()) as UpdateRequest;
      puts.push(body);
      const response = respond(body);
      if (response.ok) {
        stored = (await response.clone().json()) as Settings;
      }
      return response;
    }),
  );
  return {
    puts,
    replaceStored: (next: Settings) => {
      stored = next;
    },
  };
}

function problem(status: number, code: string, errors?: Record<string, string[]>) {
  return HttpResponse.json({ status, code, errors }, { status });
}

async function openSettings() {
  signInAs('Trainer');
  const view = renderApp('/trainer/settings');
  await screen.findByLabelText('Name der Praxis');
  return view;
}

describe('SettingsPage', () => {
  it('is linked in the trainer navigation', async () => {
    mockSettingsApi(settings());
    signInAs('Trainer');
    const { user } = renderApp('/trainer');

    await user.click(await screen.findByRole('link', { name: 'Einstellungen' }));

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Einstellungen' }),
    ).toBeInTheDocument();
  });

  it('shows the stored values grouped in sections with help texts', async () => {
    mockSettingsApi(settings());
    await openSettings();

    for (const legend of ['Praxis', 'Termine', 'Zahlungen', 'Benachrichtigungen']) {
      expect(screen.getByRole('group', { name: legend })).toBeInTheDocument();
    }
    expect(screen.getByLabelText('Name der Praxis')).toHaveValue('Studio Dili');
    expect(screen.getByLabelText('Zeitzone')).toHaveValue('Europe/Zurich');
    expect(screen.getByLabelText('Raster für Startzeiten')).toHaveValue('30');
    expect(screen.getByLabelText('Stornierungsfrist (Stunden)')).toHaveValue(24);
    expect(screen.getByLabelText('Stornierungsfrist (Stunden)')).toHaveAccessibleDescription(
      /Erlaubt: 0–168\./,
    );
    expect(screen.getByLabelText('Online-Zahlung aktiv')).toBeChecked();
  });

  it('saves all settings with the loaded version and keeps editing with the new one', async () => {
    const api = mockSettingsApi(settings());
    const { user } = await openSettings();

    await user.clear(screen.getByLabelText('Pufferzeit zwischen Terminen (Minuten)'));
    await user.type(screen.getByLabelText('Pufferzeit zwischen Terminen (Minuten)'), '20');
    await user.selectOptions(screen.getByLabelText('Raster für Startzeiten'), 'Alle 60 Minuten');
    await user.clear(screen.getByLabelText('Kontakt-E-Mail'));
    await user.click(screen.getByLabelText('Online-Zahlung aktiv'));
    await user.click(screen.getByRole('button', { name: 'Einstellungen speichern' }));

    expect(await screen.findByRole('status')).toHaveTextContent('nur für künftige Buchungen');
    expect(api.puts[0]).toEqual({
      version: 7,
      practice: {
        name: 'Studio Dili',
        contactEmail: null,
        timeZone: 'Europe/Zurich',
        currency: 'CHF',
        defaultLanguage: 'de',
      },
      scheduling: {
        cancellationDeadlineHours: 24,
        minBookingLeadTimeHours: 12,
        maxBookingHorizonDays: 56,
        bufferMinutes: 20,
        slotGranularityMinutes: 60,
        maxOpenBookingsPerClient: 4,
        clientSelfBookingEnabled: true,
      },
      payments: { onlinePaymentsEnabled: false, checkoutTimeoutMinutes: 30 },
      notifications: { notifyTrainerOnClientBooking: true, reminderHoursBefore: 12 },
    });

    await user.click(screen.getByRole('button', { name: 'Einstellungen speichern' }));
    await waitFor(() => {
      expect(api.puts).toHaveLength(2);
    });
    expect(api.puts[1]?.version).toBe(8);
    expect(screen.getByLabelText('Pufferzeit zwischen Terminen (Minuten)')).toHaveValue(20);
  });

  it('validates ranges before saving', async () => {
    const api = mockSettingsApi(settings());
    const { user } = await openSettings();

    await user.clear(screen.getByLabelText('Pufferzeit zwischen Terminen (Minuten)'));
    await user.type(screen.getByLabelText('Pufferzeit zwischen Terminen (Minuten)'), '7');
    await user.clear(screen.getByLabelText('Buchungshorizont (Tage)'));
    await user.clear(screen.getByLabelText('Name der Praxis'));
    await user.click(screen.getByRole('button', { name: 'Einstellungen speichern' }));

    expect(
      await screen.findByText('Die Pufferzeit muss ein Vielfaches von 5 Minuten sein.'),
    ).toBeInTheDocument();
    expect(screen.getByText('Dieses Feld ist erforderlich.')).toBeInTheDocument();
    expect(screen.getByText('Bitte gib einen Namen ein.')).toBeInTheDocument();
    expect(api.puts).toHaveLength(0);
  });

  it('shows server validation errors at the fields', async () => {
    mockSettingsApi(settings(), () =>
      problem(400, 'Common.ValidationFailed', {
        'practice.timeZone': ['Settings.TimeZoneInvalid'],
      }),
    );
    const { user } = await openSettings();

    await user.click(screen.getByRole('button', { name: 'Einstellungen speichern' }));

    expect(await screen.findByText('Diese Zeitzone ist unbekannt.')).toBeInTheDocument();
    expect(screen.getByLabelText('Zeitzone')).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByLabelText('Zeitzone')).toHaveFocus();
  });

  it('explains a conflict and reloads the current settings', async () => {
    const api = mockSettingsApi(settings(), () => problem(409, 'Common.ConcurrencyConflict'));
    const { user } = await openSettings();
    await user.clear(screen.getByLabelText('Name der Praxis'));
    await user.type(screen.getByLabelText('Name der Praxis'), 'My edit');
    api.replaceStored(
      settings({ version: 9, practice: { ...settings().practice, name: 'Changed elsewhere' } }),
    );

    await user.click(screen.getByRole('button', { name: 'Einstellungen speichern' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('an anderer Stelle geändert');
    await user.click(screen.getByRole('button', { name: 'Neu laden' }));

    await waitFor(() => {
      expect(screen.getByLabelText('Name der Praxis')).toHaveValue('Changed elsewhere');
    });
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('locks the currency once it is in use', async () => {
    mockSettingsApi(settings({ currencyLocked: true }));
    await openSettings();

    const currency = screen.getByLabelText('Währung');
    expect(currency).toBeDisabled();
    expect(currency).toHaveAccessibleDescription(/kann nicht mehr geändert werden/);
  });

  it('shows the practice name from the public settings in the header', async () => {
    mockSettingsApi(settings());
    server.use(
      http.get('/api/public/settings', () =>
        HttpResponse.json({
          practiceName: 'Studio Dili',
          defaultLanguage: 'de',
          timeZone: 'Europe/Zurich',
          currency: 'CHF',
          onlinePaymentsEnabled: true,
          clientSelfBookingEnabled: true,
        }),
      ),
    );
    await openSettings();

    expect(
      await within(screen.getByRole('banner')).findByRole('link', { name: 'Studio Dili' }),
    ).toBeInTheDocument();
  });
});
